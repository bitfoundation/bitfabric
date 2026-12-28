using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.OData.Query;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Tests.Features.Identity;

namespace Boilerplate.Tests.Features.OpenApi;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class OpenApiDocumentTests : AppPageTest
{
    /// <summary>
    /// The api reference the customer hands to integrators is served and describes every endpoint well enough to generate
    /// a client from it, the ones a customer adds included: every path parameter its address uses, the OData query options an
    /// action applies rather than a framework type nobody can fill, the token as a security scheme, the response schemas, a
    /// tag of its own on every operation, and the actions' XML comments. Scalar, the reference's own client, sends requests
    /// that the api answers, anonymously and with the global admin's token.
    /// </summary>
    [TestMethod]
    public async Task OpenApiDocument()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        using var httpClient = server.CreateRawHttpClient();

        using var documentResponse = await httpClient.GetAsync("openapi/v1.json", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, documentResponse.StatusCode, "The api reference isn't served.");
        Assert.IsNotNull(documentResponse.Content.Headers.ContentType);
        Assert.AreEqual("application/json", documentResponse.Content.Headers.ContentType.MediaType);

        var documentText = await documentResponse.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.DoesNotContain(TestData.DefaultTestEmail, documentText, "An example names a sample account.");
        Assert.DoesNotContain(TestData.DefaultTestPassword, documentText, "An example names the sample accounts' password.");

        using var document = JsonDocument.Parse(documentText);
        var root = document.RootElement;

        Assert.StartsWith("3.", root.GetProperty("openapi").GetString() ?? "", "The document isn't OpenAPI 3.");
        var paths = root.GetProperty("paths");

        List<string> problems = [];
        var templatedPaths = 0;

        foreach (var path in paths.EnumerateObject())
        {
            string[] placeholders = [.. PathPlaceholder().Matches(path.Name).Select(match => match.Groups["name"].Value)];

            if (placeholders.Length > 0)
                templatedPaths++;

            foreach (var operation in path.Value.EnumerateObject().Where(item => item.Value.ValueKind is JsonValueKind.Object && item.Value.TryGetProperty("responses", out _)))
            {
                var name = $"{operation.Name.ToUpperInvariant()} {path.Name}";

                // A client generated without them requests the literal {id}, and Scalar has no field to fill in.
                string?[] declared = operation.Value.TryGetProperty("parameters", out var parameters)
                    ? [.. parameters.EnumerateArray()
                        .Where(parameter => parameter.TryGetProperty("in", out var location) && location.GetString() is "path")
                        .Select(parameter => parameter.TryGetProperty("name", out var parameterName) ? parameterName.GetString() : null)]
                    : [];

                foreach (var missing in placeholders.Except(declared))
                {
                    problems.Add($"{name} declares no path parameter {{{missing}}}");
                }

                // Scalar groups operations by tag; one without a tag of its own gets the assembly's or the class's name.
                string[] tags = operation.Value.TryGetProperty("tags", out var tagsElement) ? [.. tagsElement.EnumerateArray().Select(tag => tag.GetString()!)] : [];

                if (tags.Length is 0 || tags.Any(tag => tag.EndsWith(".Server.Api", StringComparison.Ordinal) || tag.EndsWith(".Server.Web", StringComparison.Ordinal) || tag.EndsWith("Endpoints", StringComparison.Ordinal)))
                {
                    problems.Add($"{name} has no tag of its own: [{string.Join(", ", tags)}]");
                }
            }
        }

        Assert.IsGreaterThan(0, templatedPaths, "The document has no templated path, so the path parameter check proves nothing.");

        // An action that takes ODataQueryOptions applies the query options from the query string, so a client sends those.
        string[] odataActions = [.. server.ApiApp.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>().ApiDescriptionGroups.Items
            .SelectMany(group => group.Items)
            .Where(description => description.ActionDescriptor.Parameters.Any(parameter => parameter.ParameterType.IsAssignableTo(typeof(ODataQueryOptions))))
            .Select(description => $"/{description.RelativePath}")
            .Distinct()];

        foreach (var action in odataActions)
        {
            if (paths.TryGetProperty(action, out var path) is false)
            {
                problems.Add($"{action} is not in the document");
                continue;
            }

            foreach (var operation in path.EnumerateObject())
            {
                var types = (operation.Value.TryGetProperty("parameters", out var parameters) ? parameters.EnumerateArray().ToArray() : [])
                    .Where(parameter => parameter.TryGetProperty("name", out var name) && name.GetString()?.StartsWith('$') is true)
                    .ToDictionary(
                        parameter => parameter.GetProperty("name").GetString()!,
                        parameter => parameter.TryGetProperty("schema", out var schema) && schema.TryGetProperty("type", out var type) ? type.ToString() : null);

                foreach (var (name, type) in new[] { ("$filter", "string"), ("$orderby", "string"), ("$top", "integer"), ("$skip", "integer") })
                {
                    if (types.GetValueOrDefault(name) != type)
                    {
                        problems.Add($"{operation.Name.ToUpperInvariant()} {action} doesn't publish {name} as a {type}");
                    }
                }
            }
        }

        string[] frameworkSchemas = [.. root.GetProperty("components").GetProperty("schemas").EnumerateObject()
            .Select(schema => schema.Name)
            .Where(name => name.StartsWith("ODataQueryOptions", StringComparison.Ordinal) || name is "HttpContext" or "IEdmModel")];

        if (frameworkSchemas.Length > 0)
        {
            problems.Add($"The document describes framework types nobody can fill: {string.Join(", ", frameworkSchemas)}");
        }

        // The token is a security scheme a generator understands, not an Authorization parameter the spec says to ignore.
        var bearer = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.AreEqual("http", bearer.GetProperty("type").GetString(), "The token isn't described as an http security scheme.");
        Assert.AreEqual("bearer", bearer.GetProperty("scheme").GetString());

        var getCurrentUser = paths.GetProperty("/api/v1/User/GetCurrentUser").GetProperty("get");
        Assert.IsTrue(getCurrentUser.TryGetProperty("security", out var security) && security.EnumerateArray().Any(requirement => requirement.TryGetProperty("Bearer", out _)),
            "An operation that needs a token doesn't say so.");
        Assert.IsFalse(getCurrentUser.TryGetProperty("parameters", out var getCurrentUserParameters)
            && getCurrentUserParameters.EnumerateArray().Any(parameter => parameter.GetProperty("name").GetString()?.Equals("Authorization", StringComparison.OrdinalIgnoreCase) is true),
            "The token is an Authorization header parameter, which the spec tells clients to ignore.");

        var responseSchemas = getCurrentUser.GetProperty("responses").GetProperty("200").GetProperty("content").EnumerateObject()
            .Select(content => content.Value.TryGetProperty("schema", out var schema) && schema.TryGetProperty("$ref", out var reference) ? reference.GetString() : null)
            .ToArray();
        Assert.Contains($"#/components/schemas/{nameof(UserDto)}", responseSchemas, "A generated client doesn't know what GetCurrentUser answers.");

        // The XML comments on the actions reach the document, rather than every operation going undescribed.
        var sendOtp = paths.GetProperty("/api/v1/Identity/SendOtp").GetProperty("post");
        Assert.IsTrue((sendOtp.TryGetProperty("summary", out var summary) && string.IsNullOrWhiteSpace(summary.GetString()) is false)
            || (sendOtp.TryGetProperty("description", out var description) && string.IsNullOrWhiteSpace(description.GetString()) is false),
            "The actions' XML comments don't reach the document.");

        Assert.IsEmpty(problems, string.Join(Environment.NewLine, problems));

        using (var scalar = await httpClient.GetAsync("scalar", TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.OK, scalar.StatusCode, "Scalar, the api reference's client, isn't served.");
            Assert.IsNotNull(scalar.Content.Headers.ContentType);
            Assert.AreEqual("text/html", scalar.Content.Headers.ContentType.MediaType);
        }

        // From Scalar itself: an anonymous operation, then one that needs the global admin, signed in by the access_token
        // cookie the api also reads.
        var anonymous = await SendFromScalar(server, tag: "identity", operation: "/api/v1/Identity/GetSupportedExternalAuthSchemes");
        Assert.AreEqual(200, anonymous.Status, "Scalar's request isn't answered.");

        await Context.AddCookiesAsync([new() { Name = "access_token", Value = await SignInTheGlobalAdmin(server, httpClient), Url = server.ApiAppAddress.ToString(), HttpOnly = true }]);

        var currentUser = await SendFromScalar(server, tag: "user", operation: "/api/v1/User/GetCurrentUser");
        Assert.AreEqual(200, currentUser.Status, "GetCurrentUser, sent from Scalar with the global admin's access_token cookie, isn't answered.");
        Assert.Contains(TestData.DefaultTestEmail, await currentUser.TextAsync(), StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string> SignInTheGlobalAdmin(AppTestServer server, HttpClient httpClient)
    {
        var jsonOptions = server.WebApp.Services.GetRequiredService<JsonSerializerOptions>();

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/Identity/SignIn")
        {
            Content = JsonContent.Create(new SignInRequestDto { Email = TestData.DefaultTestEmail, Password = TestData.DefaultTestPassword }, jsonOptions.GetTypeInfo<SignInRequestDto>())
        };
        request.Headers.Add("X-Origin", server.WebAppAddress.ToString());

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();

        var tokens = await response.Content.ReadFromJsonAsync(jsonOptions.GetTypeInfo<TokenResponseDto>(), TestContext.CancellationToken);

        return tokens?.AccessToken ?? throw new InvalidOperationException("Signing the global admin in answered no access token.");
    }

    /// <summary>Opens the operation, its API client, sends, and returns what the browser got; the client must show the same status.</summary>
    private async Task<IResponse> SendFromScalar(AppTestServer server, string tag, string operation)
    {
        await Page.GotoAsync(new Uri(server.ApiAppAddress, $"scalar/v1#tag/{tag}/GET{operation}").ToString());

        var testRequest = Page.GetByRole(AriaRole.Button, new() { Name = $"Test Request (get {operation})" });
        await testRequest.ScrollIntoViewIfNeededAsync();
        await testRequest.ClickAsync();

        var client = Page.GetByRole(AriaRole.Dialog, new() { Name = "API Client" });
        await Expect(client).ToBeVisibleAsync();

        // The client's own shortcut: its address bar Send button is hidden below a container width.
        var response = await Page.RunAndWaitForResponseAsync(async () =>
        {
            await client.ClickAsync(new() { Position = new() { X = 20, Y = 20 } });
            await Page.Keyboard.PressAsync("ControlOrMeta+Enter");
        }, r => new Uri(r.Url).AbsolutePath.EndsWith(operation, StringComparison.OrdinalIgnoreCase));

        await Expect(client).ToContainTextAsync(new Regex($@"Status:\s*{response.Status}"));

        // Going to the next operation only changes the address's fragment, so the page stays and the client would cover it.
        await Page.Keyboard.PressAsync("Escape");
        await Expect(client).ToBeHiddenAsync();

        return response;
    }

    [GeneratedRegex(@"\{(?<name>[^}]+)\}")]
    private static partial Regex PathPlaceholder();
}
