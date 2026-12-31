using Bit.Fabric.Client.Core.Infrastructure.Services.HttpMessageHandlers;
using Bit.Fabric.LandingPage.Client.Infrastructure.Api;
using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using Bit.Fabric.Shared.Infrastructure.Services;
using Microsoft.Net.Http.Headers;

namespace Bit.Fabric.Tests.Features.ServerWeb;

[TestClass]
public class ServerSideCallsCarryOnlyWhatTheyShouldTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Server.Web calls the api on a visitor's behalf while it pre-renders and in Blazor Server, and passes the visitor's
    /// <c>X-</c> headers on. It sends the client ip the server resolved, never the one the caller typed, since that ip is
    /// what the sign-in rate limiter counts and what a user's session list shows; one <c>X-Origin</c>, since a second one
    /// made every anonymous page fail; its own version and platform, since it is the app that calls; no value HttpClient
    /// doesn't send; and one user's cookie never goes out with another's call, since all of them share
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
            httpContext.Request.Headers["X-App-Version"] = "0.0";
            httpContext.Request.Headers["X-App-Platform"] = "Android";
            httpContext.Request.Headers["X-Visit"] = "42";
            httpContext.Request.Headers["X-City"] = "Zürich";
            httpContext.Request.Headers.Referer = "https://example.com:zürich/";
            httpContext.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.9");
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

            var headers = scope.ServiceProvider.GetRequiredService<HttpClient>().DefaultRequestHeaders;

            Assert.AreEqual("198.51.100.9", string.Join(',', headers.GetValues("X-Forwarded-For")), "The caller picks the ip the rate limiter counts and the one written to the user's sessions.");
            Assert.IsFalse(headers.Contains("X-Forwarded-Proto"), "The caller picks the scheme of the links the api e-mails.");
            Assert.AreSequenceEqual(new[] { "https://app.example.com/" }, headers.GetValues("X-Origin").ToArray(), "The caller adds an X-Origin of its own, and anonymous pages fail.");
            Assert.AreEqual("42", string.Join(',', headers.GetValues("X-Visit")), "The visitor's own headers no longer reach the api.");
            Assert.IsFalse(headers.Contains("X-App-Version") || headers.Contains("X-App-Platform"), "The calls don't name the app that makes them.");
            Assert.IsFalse(headers.Contains("X-City") || headers.Contains(HeaderNames.Referer), "A value HttpClient doesn't send fails every call of the page.");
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
        await StartWithAPrivateApiAddress(server, serverAddress);
        await using var scope = CreateVisitorScope(server);

        var publicAddress = new Uri(server.WebAppAddress, serverAddress);

        var report = string.Join(Environment.NewLine, await scope.ServiceProvider.GetRequiredService<IDiagnosticController>()
            .PerformDiagnostic(signalRConnectionId: null, pushNotificationSubscriptionDeviceId: null, TestContext.CancellationToken)
            .ToArrayAsync(TestContext.CancellationToken));

        Assert.Contains("Client IP: 198.51.100.9", report, $"The api counts the call against another ip than the visitor's.{Environment.NewLine}{report}");
        Assert.Contains($"Endpoint: GET {publicAddress}api/v1/Diagnostic/PerformDiagnostic", report, $"The api takes the private address for the one it was reached at.{Environment.NewLine}{report}");

        var externalSignInUri = await scope.ServiceProvider.GetRequiredService<IIdentityController>().GetExternalSignInUri("Google", cancellationToken: TestContext.CancellationToken);

        Assert.StartsWith(publicAddress.ToString(), externalSignInUri, "The browser is sent to the api's private address to sign in.");

        // The browser's own calls to this host's /api take the same way in, from the visitor's ip: the one this host
        // resolved from its proxy's X-Forwarded-For, as behind a CDN, and not this host's own.
        using var browser = new HttpClient { BaseAddress = server.WebAppAddress };
        browser.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.7");
        var forwardedReport = await browser.GetStringAsync("api/v1/Diagnostic/PerformDiagnostic", TestContext.CancellationToken);

        Assert.Contains($"Endpoint: GET {publicAddress}api/v1/Diagnostic/PerformDiagnostic", forwardedReport, $"The api takes the private address for the one a forwarded call reached it at.{Environment.NewLine}{forwardedReport}");
        Assert.Contains("Client IP: 203.0.113.7", forwardedReport, $"The api counts a forwarded call against another ip than the visitor's.{Environment.NewLine}{forwardedReport}");
    }

    /// <summary>
    /// A sign-in or a token refresh made while pre-rendering or in a Blazor Server session reaches the api from this server,
    /// so the session it writes is the visitor's only as far as this server passes the visitor on: the ip, and where the
    /// CDN placed the visitor, in <c>cf-ipcountry</c> and <c>cf-ipcity</c>, which carry no <c>X-</c> prefix. A city
    /// whose name isn't ascii can't leave this server in a header, so its sessions keep only the country.
    /// </summary>
    [TestMethod]
    [DataRow("198.51.100.21", "FR", "Lyon", "FR, Lyon", DisplayName = "An ascii city")]
    [DataRow("198.51.100.22", "CH", "Zürich", "CH", DisplayName = "A city whose name isn't ascii")]
    public async Task AServerSideSignInAndRefreshRecordTheVisitorsIpAndLocation(string ip, string country, string city, string expectedAddress)
    {
        await using var server = new AppTestServer();
        await StartWithAPrivateApiAddress(server, "https://api.example.com/");
        await using var scope = CreateVisitorScope(server);

        // An ip of each row's own, which tells its session from the ones the other rows write at the same time.
        var visitor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext!;
        visitor.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        visitor.Request.Headers["cf-ipcountry"] = country;
        visitor.Request.Headers["cf-ipcity"] = city;

        var identityController = scope.ServiceProvider.GetRequiredService<IIdentityController>();

        var signedIn = await identityController.SignIn(new() { Email = TestData.DefaultTestEmail, Password = TestData.DefaultTestPassword }, TestContext.CancellationToken);

        Assert.AreEqual((ip, expectedAddress), await ReadVisitorSession(server, ip), "A session signed in on the server is stored with another ip or location than the visitor's.");

        await identityController.Refresh(new() { RefreshToken = signedIn.RefreshToken }, TestContext.CancellationToken);

        Assert.AreEqual((ip, expectedAddress), await ReadVisitorSession(server, ip), "A refresh on the server rewrites the session with another ip or location than the visitor's.");
    }

    /// <summary>The newest session signed in from <paramref name="ip"/>.</summary>
    private async Task<(string? IP, string? Address)> ReadVisitorSession(AppTestServer server, string ip)
    {
        await using var apiScope = server.ApiApp.Services.CreateAsyncScope();

        var session = await apiScope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.AsNoTracking()
            .Where(us => us.IP == ip)
            .OrderByDescending(us => us.StartedOn)
            .FirstAsync(TestContext.CancellationToken);

        return (session.IP, session.Address);
    }

    /// <summary>
    /// In a Blazor Server session the app's SignalR connection runs here too, and the api resolves its caller from the
    /// WebSocket's upgrade: it has to come in the HttpClient's way, at <c>ServerSideHttpClientBaseAddress</c> with the
    /// visitor's ip, user agent and the api's public address, or every hub call counts against this server.
    /// </summary>
    [TestMethod]
    [DataRow("https://api.example.com/", DisplayName = "Absolute ServerAddress")]
    [DataRow("/", DisplayName = "Relative ServerAddress")]
    public async Task TheServerSideHubConnectionReachesTheApiTheWayTheHttpClientDoes(string serverAddress)
    {
        await using var server = new AppTestServer();
        await StartWithAPrivateApiAddress(server, serverAddress);
        await using var scope = CreateVisitorScope(server);

        var report = string.Join(Environment.NewLine, await scope.ServiceProvider.GetRequiredService<AppHubConnection>()
            .InvokeAsync<string[]>(SharedAppMessages.GetDiagnosticReport, TestContext.CancellationToken));

        Assert.Contains("Client IP: 198.51.100.9", report, $"The api counts the hub's calls against another ip than the visitor's.{Environment.NewLine}{report}");
        Assert.Contains($"User-Agent: {VisitorUserAgent}", report, $"The hub tells the api another user agent than the visitor's.{Environment.NewLine}{report}");
        Assert.Contains($"Endpoint: GET {new Uri(server.WebAppAddress, serverAddress)}app-hub", report, $"The api takes the private address for the one the hub reached it at.{Environment.NewLine}{report}");
    }

    /// <summary>
    /// The pages Server.Web renders hand the browser addresses of the api, such as the profile image's or its upload's.
    /// The browser reaches the api only at its public address, never at <c>ServerSideHttpClientBaseAddress</c>.
    /// </summary>
    [TestMethod]
    [DataRow("https://api.example.com/", DisplayName = "Absolute ServerAddress")]
    [DataRow("/", DisplayName = "Relative ServerAddress")]
    public async Task TheAddressesThePagesHandTheBrowserAreTheApisPublicOne(string serverAddress)
    {
        await using var server = new AppTestServer();
        await StartWithAPrivateApiAddress(server, serverAddress, privateApiAddress: "http://10.0.0.5:8080/");
        await using var scope = CreateVisitorScope(server);

        Uri absoluteServerAddress = scope.ServiceProvider.GetRequiredService<AbsoluteServerAddressProvider>();

        Assert.AreEqual(new Uri(server.WebAppAddress, serverAddress), absoluteServerAddress, "The pages send the browser to the api's private address.");
    }

    /// <summary>
    /// <c>aspire publish</c> sets <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> on every project, which runs ASP.NET Core's own
    /// forwarded headers ahead of the app's: from any peer, it took <c>X-Forwarded-For</c> off the call, and the app's pass,
    /// seeing the visitor as the peer, left the api at its private host.
    /// </summary>
    [TestMethod]
    public async Task ServerSideCalls_Should_ReachTheApiAtItsPublicAddress_WhenTheHostTurnsOnForwardedHeaders()
    {
        await using var server = new AppTestServer();
        await StartWithAPrivateApiAddress(server, "https://api.example.com/", hostTurnsOnForwardedHeaders: true);
        await using var scope = CreateVisitorScope(server);

        var report = string.Join(Environment.NewLine, await scope.ServiceProvider.GetRequiredService<IDiagnosticController>()
            .PerformDiagnostic(signalRConnectionId: null, pushNotificationSubscriptionDeviceId: null, TestContext.CancellationToken)
            .ToArrayAsync(TestContext.CancellationToken));

        Assert.Contains("Client IP: 198.51.100.9", report, $"The api counts the call against another ip than the visitor's.{Environment.NewLine}{report}");
        Assert.Contains("Endpoint: GET https://api.example.com/api/v1/Diagnostic/PerformDiagnostic", report, $"The api takes the private address for the one it was reached at.{Environment.NewLine}{report}");
    }

    /// <summary>
    /// The landing page's server calls the api for its visitors while it pre-renders and on Blazor Server, and the api
    /// counts an anonymous caller by address: told who each visitor is, one who runs out of a limit leaves the next their
    /// own, rather than every visitor sharing the landing server's.
    /// </summary>
    [TestMethod]
    public async Task TheSitesServerSideCallsCountEachVisitorOnTheirOwn()
    {
        await using var server = new LandingTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var first = CreateLandingVisitorScope(server, "198.51.100.31");
        await using var second = CreateLandingVisitorScope(server, "198.51.100.32");

        var firstVisitorsCalls = 0;
        while (await TranscribeSpeech(first) is not HttpStatusCode.TooManyRequests)
        {
            Assert.IsLessThan(50, ++firstVisitorsCalls, "The api never refuses a visitor who keeps transcribing speech, so the check below proves nothing.");
        }

        Assert.AreNotEqual(HttpStatusCode.TooManyRequests, await TranscribeSpeech(second), "A visitor is refused for what another visitor of the site did.");
    }

    /// <summary>
    /// Published, the landing page's server calls the api at its address inside the deployment, where the api has to see
    /// each call as if it had come in at its public address, from the visitor, as Server.Web's do.
    /// </summary>
    [TestMethod]
    public async Task TheSitesServerSideCallsOverAPrivateAddressReachTheApiAtItsPublicAddress()
    {
        await using var server = new LandingTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["ServerAddress"] = "https://api.example.com/";
            configuration["ServerSideHttpClientBaseAddress"] = server.AppServer.ApiAppAddress.ToString();
        }).Start(TestContext.CancellationToken);

        await using var visitor = CreateLandingVisitorScope(server, "198.51.100.33");

        var report = await visitor.ServiceProvider.GetRequiredKeyedService<HttpClient>(LandingApi.HttpClientKey)
            .GetStringAsync("api/v1/Diagnostic/PerformDiagnostic", TestContext.CancellationToken);

        Assert.Contains("Client IP: 198.51.100.33", report, $"The api counts the call against another ip than the visitor's.{Environment.NewLine}{report}");
        Assert.Contains("Endpoint: GET https://api.example.com/api/v1/Diagnostic/PerformDiagnostic", report, $"The api takes the private address for the one it was reached at.{Environment.NewLine}{report}");
    }

    /// <summary>A call the api counts against the speech limit, whatever it answers to its empty recording.</summary>
    private async Task<HttpStatusCode> TranscribeSpeech(AsyncServiceScope visitor)
    {
        using var response = await visitor.ServiceProvider.GetRequiredKeyedService<HttpClient>(LandingApi.HttpClientKey)
            .PostAsync("api/v1/Chatbot/TranscribeSpeech", new MultipartFormDataContent(), TestContext.CancellationToken);

        return response.StatusCode;
    }

    /// <summary>A scope of the landing page's server serving a visitor at <paramref name="ip"/>, as a pre-render or a Blazor Server session does.</summary>
    private static AsyncServiceScope CreateLandingVisitorScope(LandingTestServer server, string ip)
    {
        var scope = server.App.Services.CreateAsyncScope();

        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        httpContext.Request.Headers.UserAgent = VisitorUserAgent;
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

        // Made now, while the accessor holds this visitor rather than the next one's
        scope.ServiceProvider.GetRequiredKeyedService<HttpClient>(LandingApi.HttpClientKey);

        return scope;
    }

    /// <summary>Starts a server whose Server.Web calls the api at <paramref name="privateApiAddress"/>, the api's own address unless given, with <paramref name="serverAddress"/> as the public one.</summary>
    private async Task StartWithAPrivateApiAddress(AppTestServer server, string serverAddress, string? privateApiAddress = null, bool hostTurnsOnForwardedHeaders = false)
    {
        // The harness registers an HttpClient of its own after Server.Web's; dropped, so Server.Web's real one is resolved.
        await server.Build(configureTestWebAppServices: services => services.Remove(services.Last(descriptor => descriptor.ServiceType == typeof(HttpClient))),
                           configureTestConfiguration: configuration =>
                           {
                               configuration["ServerAddress"] = serverAddress;
                               configuration["ServerSideHttpClientBaseAddress"] = privateApiAddress ?? server.ApiAppAddress.ToString();
                               if (hostTurnsOnForwardedHeaders)
                               {
                                   // What ASPNETCORE_FORWARDEDHEADERS_ENABLED=true sets.
                                   configuration["ForwardedHeaders_Enabled"] = "true";
                               }
                           })
            .Start(TestContext.CancellationToken);
    }

    private const string VisitorUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Visitor/1.0";

    /// <summary>
    /// A scope of Server.Web serving a visitor at 198.51.100.9, as a pre-render or a Blazor Server session does.
    /// </summary>
    private static AsyncServiceScope CreateVisitorScope(AppTestServer server)
    {
        var scope = server.WebApp.Services.CreateAsyncScope();

        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        httpContext.Request.Scheme = server.WebAppAddress.Scheme;
        httpContext.Request.Host = new HostString(server.WebAppAddress.Authority);
        httpContext.Request.Headers.UserAgent = VisitorUserAgent;
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.9");
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

        return scope;
    }

    /// <summary>What Server.Web's own HttpClient is: the app's handler chain on the shared transport, which the server owns.</summary>
    private static HttpClient CreateServerSideClient(AppClient client, SocketsHttpHandler sharedHandler)
    {
        var handlerFactory = client.Services.GetRequiredService<HttpMessageHandlersChainFactory>();

        return new HttpClient(handlerFactory.Invoke(sharedHandler), disposeHandler: false) { BaseAddress = client.Server.ApiAppAddress };
    }
}
