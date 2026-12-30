using System.Text;
using Boilerplate.Server.Api.Infrastructure.Services;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Boilerplate.Tests.Features.ErrorHandling;

[TestClass]
public class ApiErrorsReachTheUserReadableTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Whatever goes wrong on the server, the page gets an error it can read and act on: a body every client can parse, with
    /// the details of a validation failure, the right exception on the client with a key that reads the same in every
    /// language, and a request id the user quotes to support. A malformed header or an unusual detail never turns the error
    /// into a dropped connection, the client's own error handling never throws, and a page written by a proxy in front of the
    /// server is never shown as the app's message.
    /// </summary>
    [TestMethod]
    public async Task ApiErrorsReachTheUserReadable()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        // The raw wire, which every client of the api reads - generated ones included - and which the app's own client hides.
        using (var httpClient = server.CreateRawHttpClient())
        {
            using (var notFound = await httpClient.GetAsync($"api/v1/Attachment/GetAttachment/{Guid.NewGuid()}/UserProfileImageSmall", TestContext.CancellationToken))
            {
                var body = await notFound.Content.ReadAsStringAsync(TestContext.CancellationToken);

                Assert.AreEqual(HttpStatusCode.NotFound, notFound.StatusCode, body);
                AssertNoDuplicateMembers(body);
                Assert.AreEqual(nameof(ResourceNotFoundException), JsonDocument.Parse(body).RootElement.GetProperty("key").GetString(), $"The client can't tell which error it got. Body: {body}");
                Assert.IsTrue(notFound.Headers.TryGetValues("Request-Id", out var requestId) && string.IsNullOrWhiteSpace(requestId.Single()) is false, "The user has no id to quote to support.");
            }

            using (var withASecret = await httpClient.GetAsync($"api/v1/Attachment/GetAttachment/{Guid.NewGuid()}/UserProfileImageSmall?access_token=secret", TestContext.CancellationToken))
            {
                var instance = JsonDocument.Parse(await withASecret.Content.ReadAsStringAsync(TestContext.CancellationToken)).RootElement.GetProperty("instance").GetString()!;

                // The error's log record carries the same address.
                Assert.EndsWith("/UserProfileImageSmall?access_token=***", instance, "The address keeps the values of its parameters.");
            }

            using (var validationFailure = await httpClient.PostAsync("api/v1/Identity/SignIn", new StringContent("{}", Encoding.UTF8, "application/json"), TestContext.CancellationToken))
            {
                var body = await validationFailure.Content.ReadAsStringAsync(TestContext.CancellationToken);

                Assert.AreEqual(HttpStatusCode.BadRequest, validationFailure.StatusCode, body);
                AssertNoDuplicateMembers(body);
                Assert.IsTrue(JsonDocument.Parse(body).RootElement.TryGetProperty("payload", out var payload) && payload.GetProperty("details").GetArrayLength() > 0,
                    $"The form can't say which fields are wrong. Body: {body}");
            }

            using (var tooLarge = await httpClient.PostAsync("api/v1/Identity/SignIn", new StringContent($$"""{"userName":"{{new string('a', 17 * 1024)}}"}""", Encoding.UTF8, "application/json"), TestContext.CancellationToken))
            {
                Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode, "A too-large upload gets a dropped connection rather than \"too large\".");
                Assert.AreEqual(413, JsonDocument.Parse(await tooLarge.Content.ReadAsStringAsync(TestContext.CancellationToken)).RootElement.GetProperty("status").GetInt32());
            }

            using (var success = await httpClient.GetAsync(".well-known/openid-configuration", TestContext.CancellationToken))
            {
                // A plain text error carries nothing but this to say the app wrote it.
                Assert.IsTrue(success.Headers.TryGetValues("Request-Id", out var requestId) && string.IsNullOrWhiteSpace(requestId.Single()) is false,
                    "A response without a Request-Id reads to the client as one written by a proxy in front of the api.");
            }
        }

        // A plain text message the server wrote for the user reaches her whatever its status; a proxy's page never does.
        await using (var client = server.CreateAppClient())
        {
            const string message = "A message the server wrote for the user.";

            foreach (var statusCode in new[] { HttpStatusCode.BadRequest, HttpStatusCode.NotFound, HttpStatusCode.InternalServerError })
            {
                using var httpClient = CreateAppHttpClient(client, statusCode, message, requestId: Guid.NewGuid().ToString());

                var exception = await Assert.ThrowsExactlyAsync<BadRequestException>(() => httpClient.GetAsync("api/v1/Test", TestContext.CancellationToken));
                Assert.AreEqual(message, exception.Message, $"The user reads something else than the server's message for a {(int)statusCode}.");
            }

            const string proxyPage = "The service is unavailable. IIS is in maintenance mode.";

            using (var httpClient = CreateAppHttpClient(client, HttpStatusCode.BadRequest, proxyPage, requestId: null))
            {
                var exception = await Assert.ThrowsAsync<Exception>(() => httpClient.GetAsync("api/v1/Test", TestContext.CancellationToken));
                Assert.DoesNotContain(proxyPage, exception.Message, "A page written by a proxy in front of the server is shown as the app's message.");
            }
        }

        // A proxy that repeats a header, and a detail of a type the app's json context doesn't declare, both used to turn the
        // error into an empty 500. Written straight through the handler: HttpClient can't send a repeated header.
        var duplicatedHeaders = NewHttpContext(server);
        duplicatedHeaders.Request.Headers["X-App-Version"] = new(["1.0.0", "1.0.0"]);
        duplicatedHeaders.Request.Headers["X-App-Platform"] = new(["Web", "Android"]);

        var duplicatedHeadersBody = await WriteError(server, duplicatedHeaders, new ResourceNotFoundException());
        Assert.AreEqual(404, duplicatedHeaders.Response.StatusCode, duplicatedHeadersBody);
        Assert.AreEqual(nameof(ResourceNotFoundException), JsonDocument.Parse(duplicatedHeadersBody).RootElement.GetProperty("key").GetString(), $"A repeated header costs the caller the error. Body: {duplicatedHeadersBody}");

        var withDetail = NewHttpContext(server);
        var withDetailBody = await WriteError(server, withDetail, new ConflictException().WithExtensionData("NextRestockDate", new DateTime(2026, 8, 3, 10, 20, 30, DateTimeKind.Utc)));
        Assert.AreEqual(409, withDetail.Response.StatusCode, withDetailBody);
        var withDetailJson = JsonDocument.Parse(withDetailBody).RootElement;
        Assert.IsTrue(withDetailJson.TryGetProperty("NextRestockDate", out _), $"The error's detail doesn't reach the page. Body: {withDetailBody}");
        using (var trace = new Activity("A request").Start())
        {
            var inATrace = JsonDocument.Parse(await WriteError(server, NewHttpContext(server), new ConflictException())).RootElement;
            Assert.AreEqual(trace.TraceId.ToHexString(), inATrace.GetProperty("traceId").GetString(), "An operator can't find the trace of the error.");
        }

        // Any error body at all becomes an exception on the client, with the server's message, rather than an exception
        // thrown by the client's own error handling: no type, an RFC url, no key, a type that isn't one the app can make.
        foreach (var (type, key) in new (string?, string?)[]
        {
            (null, "SomeKey"),
            ("https://tools.ietf.org/html/rfc7231#section-6.5.4", "SomeKey"),
            (typeof(BadRequestException).FullName, null),
            (typeof(KnownException).FullName, "SomeKey"),
            (typeof(ErrorResourcePayload).FullName, "SomeKey"),
            (typeof(TransientException).FullName, "SomeKey"),
            ("", ""),
        })
        {
            Exception converted = new AppProblemDetails { Type = type, Key = key, Title = "Something went wrong", Status = 400 };

            Assert.AreEqual("Something went wrong", converted.Message, $"With type '{type}' and key '{key}' the user loses the server's message.");
        }

        Exception notFoundOnTheClient = new AppProblemDetails
        {
            Type = typeof(ResourceNotFoundException).FullName,
            Key = nameof(ResourceNotFoundException),
            Title = "User not found",
            Status = 404,
            Extensions = { { "traceId", "0HN7ABCDEF:00000001" } }
        };

        Assert.IsInstanceOfType<ResourceNotFoundException>(notFoundOnTheClient, "A page can't react to a \"not found\" as such.");
        Assert.AreEqual("0HN7ABCDEF:00000001", notFoundOnTheClient.Data["traceId"], "The client's report can't be matched with the server's log.");

        Exception validationOnTheClient = new AppProblemDetails
        {
            Type = typeof(ResourceValidationException).FullName,
            Key = nameof(ResourceValidationException),
            Title = "One or more validation errors occurred.",
            Status = 400
        };

        Assert.AreEqual(nameof(ResourceValidationException), ((ResourceValidationException)validationOnTheClient).Key,
            "The key reads like the localized title, so code that checks it works in English only.");

        validationOnTheClient = new AppProblemDetails
        {
            Type = typeof(ResourceValidationException).FullName,
            Key = nameof(ResourceValidationException),
            Title = "Request data is not valid",
            Status = 400,
            Payload = new()
            {
                Details = [new() { Errors = [new() { Message = "Passwords must be at least 12 characters." }, new() { Message = "Passwords must have a digit." }] }]
            }
        };

        Assert.AreEqual("Passwords must be at least 12 characters. Passwords must have a digit.", validationOnTheClient.Message,
            "The user reads the general title, not what to correct.");
        Assert.AreEqual(nameof(ResourceValidationException), ((ResourceValidationException)validationOnTheClient).Key);

        // The handler reports the error with the caller's own data; a key it also sets must not make the handler itself throw
        // and replace the user's error with an unrelated one.
        ITelemetryContext telemetryContext = new AppTelemetryContext { PageUrl = "https://localhost/products", UserId = Guid.CreateVersion7() };
        var data = telemetryContext.ToDictionary(new() { ["PageUrl"] = "supplied by the caller", ["Reason"] = "upload failed" });

        Assert.AreEqual("https://localhost/products", data["PageUrl"]);
        Assert.AreEqual("upload failed", data["Reason"]);
    }

    private static HttpClient CreateAppHttpClient(AppClient client, HttpStatusCode statusCode, string body, string? requestId)
    {
        // A stand-in transport under the app's real handler chain: these statuses and headers can't be had from the api on demand.
        var transportHandler = new StubHandler(() =>
        {
            var response = new HttpResponseMessage(statusCode) { Content = new StringContent(body, Encoding.UTF8, "text/plain") };
            if (requestId is not null)
            {
                response.Headers.Add("Request-Id", requestId);
            }
            return response;
        });

        return new HttpClient(client.Services.GetRequiredService<HttpMessageHandlersChainFactory>().Invoke(transportHandler)) { BaseAddress = client.HttpClient.BaseAddress };
    }

    private static DefaultHttpContext NewHttpContext(AppTestServer server) => new()
    {
        RequestServices = server.WebApp.Services,
        Request = { Method = HttpMethod.Get.Method, Scheme = Uri.UriSchemeHttps, Host = new HostString("localhost"), Path = "/api/v1/Test" },
        Response = { Body = new MemoryStream() }
    };

    private async Task<string> WriteError(AppTestServer server, DefaultHttpContext httpContext, Exception exception)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

        await scope.ServiceProvider.GetRequiredService<ApiServerExceptionHandler>().WriteAsync(new ProblemDetailsContext { HttpContext = httpContext, Exception = exception });

        httpContext.Response.Body.Seek(0, SeekOrigin.Begin);

        return await new StreamReader(httpContext.Response.Body).ReadToEndAsync(TestContext.CancellationToken);
    }

    /// <summary>
    /// <see cref="JsonDocument"/> keeps the last of two same-named members, as this client's deserializer does, while
    /// <c>JsonNode</c> throws and a first-wins parser reads the other copy, so a raw reader looks for them.
    /// </summary>
    private static void AssertNoDuplicateMembers(string json)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        List<string> memberNames = [];
        var depth = 0;

        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject or JsonTokenType.StartArray:
                    depth++;
                    break;
                case JsonTokenType.EndObject or JsonTokenType.EndArray:
                    depth--;
                    break;
                case JsonTokenType.PropertyName when depth is 1:
                    memberNames.Add(reader.GetString()!);
                    break;
            }
        }

        var duplicates = memberNames.GroupBy(name => name, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key).ToArray();

        Assert.IsEmpty(duplicates, $"The error body repeats {string.Join(", ", duplicates)}, which strict and generated clients reject. Body: {json}");
    }

    private sealed class StubHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(respond());
    }
}
