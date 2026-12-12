//+:cnd:noEmit
using Microsoft.Net.Http.Headers;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Boilerplate.Tests.Features.ServerWeb;

[TestClass]
public class ServerSideCallsCarryOnlyWhatTheyShouldTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Server.Web calls the api on a visitor's behalf while it pre-renders and in Blazor Server, and passes the visitor's
    /// <c>X-</c> headers on. It sends the client ip the server resolved, never the one the caller typed, since that ip is
    /// what the sign-in rate limiter counts and what a user's session list shows; one <c>X-Origin</c>, since a second one
    /// made every anonymous page fail; and one user's cookie never goes out with another's call, since all of them share
    /// one transport.
    /// </summary>
    [TestMethod]
    public async Task ServerSideCallsCarryOnlyWhatTheyShould()
    {
        await using (var server = new AppTestServer())
        {
            // The harness registers an HttpClient of its own after Server.Web's; dropped, so Server.Web's real one is resolved.
            await server.Build(configureTestWebAppServices: services => services.Remove(services.Last(descriptor => descriptor.ServiceType == typeof(HttpClient))))
                .Start(TestContext.CancellationToken);

            await using var scope = server.WebApp.Services.CreateAsyncScope();

            var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            httpContext.Request.Scheme = "https";
            httpContext.Request.Host = new HostString("app.example.com");
            httpContext.Request.Headers["X-Forwarded-For"] = "203.0.113.7";
            httpContext.Request.Headers["X-Forwarded-Proto"] = "http";
            httpContext.Request.Headers["X-Origin"] = "https://evil.example";
            httpContext.Request.Headers["X-App-Platform"] = "web";
            httpContext.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.9");
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

            var headers = scope.ServiceProvider.GetRequiredService<HttpClient>().DefaultRequestHeaders;

            Assert.AreEqual("198.51.100.9", string.Join(',', headers.GetValues("X-Forwarded-For")), "The caller picks the ip the rate limiter counts and the one written to the user's sessions.");
            Assert.IsFalse(headers.Contains("X-Forwarded-Proto"), "The caller picks the scheme of the links the api e-mails.");
            Assert.AreSequenceEqual(new[] { "https://app.example.com/" }, headers.GetValues("X-Origin").ToArray(), "The caller adds an X-Origin of its own, and anonymous pages fail.");
            Assert.AreEqual("web", string.Join(',', headers.GetValues("X-App-Platform")), "The visitor's own headers no longer reach the api.");
        }

        await using (var server = new AppTestServer())
        {
            await server.Build().Start(TestContext.CancellationToken);

            var sharedHandler = server.WebApp.Services.GetRequiredService<SocketsHttpHandler>();

            await using var signedInClient = server.CreateAppClient();
            await signedInClient.AuthManager.SignIn(new() { Email = TestData.DefaultTestEmail, Password = TestData.DefaultTestPassword }, TestContext.CancellationToken);

            using (var signedInHttpClient = CreateServerSideClient(signedInClient, sharedHandler))
            using (var updated = await signedInHttpClient.PostAsJsonAsync($"api/v1/User/{nameof(IUserController.UpdateSession)}", new UpdateUserSessionRequestDto(), TestContext.CancellationToken))
            {
                Assert.IsTrue(updated.Headers.TryGetValues(HeaderNames.SetCookie, out var setCookies), "The signed-in session gets no cookie, so the check below proves nothing.");
                Assert.Contains(cookie => cookie.StartsWith("access_token=", StringComparison.Ordinal), setCookies, "The signed-in session gets no cookie, so the check below proves nothing.");
            }

            await using var anonymousClient = server.CreateAppClient();
            using var anonymousHttpClient = CreateServerSideClient(anonymousClient, sharedHandler);

            await Assert.ThrowsExactlyAsync<UnauthorizedException>(
                () => anonymousHttpClient.GetAsync($"api/v1/User/{nameof(IUserController.GetCurrentUser)}", TestContext.CancellationToken),
                "An anonymous visitor's call goes out as the user signed in before her.");
        }
    }

    /// <summary>
    /// <c>ServerSideHttpClientBaseAddress</c> takes Server.Web's calls to a private address of the api, such as its
    /// container's or a loopback binding, while the visitor and the api's links know only its public address. The api has
    /// to see each call as if it had come in there: from the visitor's ip, over the public scheme, at the public host -
    /// otherwise it redirects the call to https wherever it knows an https port, and hands back links, such as the external
    /// sign-in one, to the private address, which the browser cannot open. A relative <c>ServerAddress</c> puts the public
    /// address on this host, wherever the visitor reached it.
    /// </summary>
    [TestMethod]
    [DataRow("https://api.example.com/", DisplayName = "Absolute ServerAddress")]
    [DataRow("/", DisplayName = "Relative ServerAddress")]
    public async Task ServerSideCallsOverAPrivateAddressReachTheApiAtItsPublicAddress(string serverAddress)
    {
        await using var server = new AppTestServer();

        // The harness registers an HttpClient of its own after Server.Web's; dropped, so Server.Web's real one is resolved.
        await server.Build(configureTestWebAppServices: services => services.Remove(services.Last(descriptor => descriptor.ServiceType == typeof(HttpClient))),
                           configureTestConfiguration: configuration =>
                           {
                               configuration["ServerAddress"] = serverAddress;
                               configuration["ServerSideHttpClientBaseAddress"] = server.ApiAppAddress.ToString();
                           })
            .Start(TestContext.CancellationToken);

        var publicAddress = new Uri(server.WebAppAddress, serverAddress);

        await using var scope = server.WebApp.Services.CreateAsyncScope();

        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        httpContext.Request.Scheme = server.WebAppAddress.Scheme;
        httpContext.Request.Host = new HostString(server.WebAppAddress.Authority);
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.9");
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

        var report = string.Join(Environment.NewLine, await scope.ServiceProvider.GetRequiredService<IDiagnosticController>()
            .PerformDiagnostic(signalRConnectionId: null, pushNotificationSubscriptionDeviceId: null, TestContext.CancellationToken)
            .ToArrayAsync(TestContext.CancellationToken));

        Assert.Contains("Client IP: 198.51.100.9", report, $"The api counts the call against another ip than the visitor's.{Environment.NewLine}{report}");
        Assert.Contains($"Endpoint: GET {publicAddress}api/v1/Diagnostic/PerformDiagnostic", report, $"The api takes the private address for the one it was reached at.{Environment.NewLine}{report}");

        var externalSignInUri = await scope.ServiceProvider.GetRequiredService<IIdentityController>().GetExternalSignInUri("Google", cancellationToken: TestContext.CancellationToken);

        Assert.StartsWith(publicAddress.ToString(), externalSignInUri, "The browser is sent to the api's private address to sign in.");
        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate)
        /*
        //#endif

        // The browser's own calls to this host's /api take the same way in.
        using var browser = new HttpClient { BaseAddress = server.WebAppAddress };
        var forwardedReport = await browser.GetStringAsync("api/v1/Diagnostic/PerformDiagnostic", TestContext.CancellationToken);

        Assert.Contains($"Endpoint: GET {publicAddress}api/v1/Diagnostic/PerformDiagnostic", forwardedReport, $"The api takes the private address for the one a forwarded call reached it at.{Environment.NewLine}{forwardedReport}");
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#endif
    }

    /// <summary>What Server.Web's own HttpClient is: the app's handler chain on the shared transport, which the server owns.</summary>
    private static HttpClient CreateServerSideClient(AppClient client, SocketsHttpHandler sharedHandler)
    {
        var handlerFactory = client.Services.GetRequiredService<HttpMessageHandlersChainFactory>();

        return new HttpClient(handlerFactory.Invoke(sharedHandler), disposeHandler: false) { BaseAddress = client.Server.ApiAppAddress };
    }
}
