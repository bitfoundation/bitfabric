//+:cnd:noEmit
using System.Text.Json;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Server.Api.Features.Identity.OAuth.Services;
using Boilerplate.Tests.Features.DevMcp;
using static Boilerplate.Tests.Features.Identity.OAuth.OAuthTestClient;

namespace Boilerplate.Tests.Features.Identity.OAuth;

[TestClass]
public class OAuthClientGetsANarrowTokenTests
{
    public TestContext TestContext { get; set; } = default!;

    private const string BitFabricClientId = "https://api.bitfabric.co/api/v1/MonitoringClient/Metadata";
    private const string BitFabricRedirectUri = "https://api.bitfabric.co/api/v1/MonitoringClient/Callback";

    /// <summary>
    /// An MCP client connects the way Visual Studio does - it starts from a 401, discovers this server, listens on a port
    /// of its own and sends no scope - and the token it gets is good for the one resource it asked for and nothing else of
    /// the account that approved it. bit Fabric connects the same way with its own configured client, reads the health
    /// report without any error text and the settings, renews its token, and a phishing copy of its request gets no code.
    /// </summary>
    [TestMethod]
    public async Task OAuthClientGetsANarrowToken()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(
            configureTestServices: services =>
            {
                // A configured client is never fetched; a fetch fails here, which would leave the client unidentified.
                services.AddHttpClient(OAuthClientResolver.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => new NoFetchHandler());
            },
            configureTestApiAppServices: services => services.AddHealthChecks()
                .AddCheck("failing", () => HealthCheckResult.Unhealthy("Down on purpose", new InvalidOperationException("The test broke it")))
                .AddCheck("throwing", () => throw new InvalidOperationException("Cannot reach db.internal:5432")),
            configureTestConfiguration: configuration =>
            {
                // Set here rather than read from appsettings.json, which a project that doesn't use bit Fabric leaves without it.
                configuration["OAuth:Clients:0:ClientId"] = BitFabricClientId;
                configuration["OAuth:Clients:0:ClientName"] = "bit Fabric";
                configuration["OAuth:Clients:0:RedirectUris:0"] = BitFabricRedirectUri;
                Register(configuration);
            }).Start(cancellationToken);

        var issuer = Issuer(server);
        using var httpClient = server.CreateRawHttpClient(new HttpClientHandler { AllowAutoRedirect = false });

        // ---- A client with no token is told where to get one, and what to ask for ----
        using (var initialize = new HttpRequestMessage(HttpMethod.Post, "dev-mcp") { Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}""", System.Text.Encoding.UTF8, "application/json") })
        {
            initialize.Headers.Accept.ParseAdd("application/json");
            initialize.Headers.Accept.ParseAdd("text/event-stream");

            using var anonymous = await httpClient.SendAsync(initialize, cancellationToken);

            Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.Contains($"{issuer}/.well-known/oauth-protected-resource/dev-mcp", ChallengeOf(anonymous));
            Assert.Contains(OAuthScopes.DevMcp, ChallengeOf(anonymous));
        }

        using (var resourceMetadata = JsonDocument.Parse(await httpClient.GetStringAsync(".well-known/oauth-protected-resource/dev-mcp", cancellationToken)))
        {
            Assert.AreEqual($"{issuer}/dev-mcp", resourceMetadata.RootElement.GetProperty("resource").GetString());
            Assert.AreSequenceEqual([issuer], resourceMetadata.RootElement.GetProperty("authorization_servers").EnumerateArray().Select(item => item.GetString()).ToArray(),
                "A client that discovers another host than the one it reached gets a token this server doesn't accept.");
        }

        using (var serverMetadata = JsonDocument.Parse(await httpClient.GetStringAsync(".well-known/oauth-authorization-server", cancellationToken)))
        {
            Assert.AreEqual(issuer, serverMetadata.RootElement.GetProperty("issuer").GetString(),
                "A client checks the issuer the authorization response names against this one (RFC 9207).");
            Assert.AreSequenceEqual(["S256"], serverMetadata.RootElement.GetProperty("code_challenge_methods_supported").EnumerateArray().Select(item => item.GetString()).ToArray(),
                "A client that sees `plain` may use it, and then PKCE protects nothing.");
            Assert.IsTrue(serverMetadata.RootElement.GetProperty("client_id_metadata_document_supported").GetBoolean(),
                "How a client with no prior relationship registers; this server implements no dynamic registration to fall back to.");
        }

        // ---- The authorize link lands on the consent page, with the state a client sent kept as it sent it ----
        var (_, stateChallenge) = NewPkcePair();
        var withNonAsciiState = Request(server, stateChallenge);
        withNonAsciiState.State = "✓ a+b";

        using (var authorize = await httpClient.GetAsync(AuthorizeUrl(withNonAsciiState), cancellationToken))
        {
            // A non-ascii state once turned consent into a 500.
            Assert.AreEqual(HttpStatusCode.Redirect, authorize.StatusCode);
            Assert.Contains(PageUrls.OAuthConsent, authorize.Headers.Location?.OriginalString ?? "");
            Assert.Contains("state=%E2%9C%93%20a%2Bb", authorize.Headers.Location?.OriginalString ?? "",
                "The client gets back something other than the state it sent, and drops the answer.");
        }

        // ---- A two-factor global admin approves what Visual Studio sends: its own loopback port, and no scope ----
        await using var adminClient = server.CreateAppClient();
        await using var globalAdminGrant = (await DevMcpTestUtils.SignInAsGlobalAdmin(adminClient, cancellationToken)).Grant;

        var oauthController = adminClient.GetController<IOAuthController>();
        var (verifier, challenge) = NewPkcePair();

        var request = Request(server, challenge, scope: null);
        request.RedirectUri = "http://127.0.0.1:62435/callback"; // Registered on :33418.

        Assert.AreEqual(request.RedirectUri, (await oauthController.Review(request, cancellationToken)).RedirectUri,
            "A desktop client listens on whatever port it got, so a loopback redirect uri is matched on everything but its port.");

        var otherPath = Request(server, challenge, scope: null);
        otherPath.RedirectUri = "http://127.0.0.1:62435/somewhere-else";

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => oauthController.Review(otherPath, cancellationToken),
            "Only the port may differ, or any loopback listener collects this user's codes.");

        var approval = await oauthController.Approve(request, cancellationToken);

        Assert.StartsWith(request.RedirectUri, approval.RedirectUrl, "The code goes back to the port the client listens on.");
        Assert.AreEqual(issuer, QueryValueOf(approval.RedirectUrl, "iss"));

        // Spelled with another case and a trailing slash, which the authorize request already accepted.
        var granted = await ExchangeCode(server, approval.RedirectUrl, verifier, cancellationToken,
            redirectUri: request.RedirectUri, resource: $"{issuer.ToUpperInvariant()}/dev-mcp/");

        Assert.AreEqual(OAuthScopes.DevMcp, granted.GetProperty("scope").GetString(),
            "A request with no scope gets the one its resource is for, and the response says so.");

        var oauthAccessToken = granted.GetProperty("access_token").GetString()!;
        var token = new JwtSecurityToken(oauthAccessToken);

        Assert.AreEqual($"{issuer}/dev-mcp", token.Audiences.Single(), "The audience keeps a token handed to a third party out of the rest of the api.");
        Assert.AreEqual(issuer, token.Issuer);
        Assert.AreSequenceEqual([AppFeatures.System.DevTools_Use], token.Claims.Where(claim => claim.Type is AppClaimTypes.FEATURES).Select(claim => claim.Value).ToArray(), SequenceOrder.InAnyOrder,
            "The scope is the ceiling: a global admin's consent must not hand out a token that manages users.");
        Assert.IsEmpty(token.Claims.Where(claim => claim.Type is ClaimTypes.Role).ToArray(),
            "A role claim would expand into every feature the role has.");
        Assert.Contains("mfa", token.Claims.Where(claim => claim.Type is AppClaimTypes.AMR).Select(claim => claim.Value).ToArray(),
            "/dev-mcp needs two-factor as well as the feature, so a token without it would never be let in.");

        // ---- It opens /dev-mcp and nothing else, where the same account's own session token is let in ----
        Assert.AreNotEqual(HttpStatusCode.Unauthorized, await DevMcpTestUtils.ProbeInitialize(server, "dev-mcp", oauthAccessToken, cancellationToken));

        Assert.AreEqual(HttpStatusCode.OK, await StatusWith(server, "api/v1/User/GetCurrentUser", await DevMcpTestUtils.AccessToken(adminClient), cancellationToken),
            "The control: the admin's own session token is let into the api, or the refusal below proves nothing.");
        Assert.AreEqual(HttpStatusCode.Unauthorized, await StatusWith(server, "api/v1/User/GetCurrentUser", oauthAccessToken, cancellationToken),
            "A token handed to an MCP client must not be a token for the user's whole account.");

        //#if (signalR == true)
        // ---- Any signed-in user connects an AI client to the chatbot, with no two-factor ----
        await using (var userClient = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(userClient, cancellationToken);

            var (chatVerifier, chatChallenge) = NewPkcePair();
            var chatApproval = await userClient.GetController<IOAuthController>().Approve(Request(server, chatChallenge, OAuthScopes.Chat, "/mcp"), cancellationToken);
            var chatAccessToken = (await ExchangeCode(server, chatApproval.RedirectUrl, chatVerifier, cancellationToken)).GetProperty("access_token").GetString()!;

            Assert.AreEqual($"{issuer}/mcp", new JwtSecurityToken(chatAccessToken).Audiences.Single());

            var chatStatus = await DevMcpTestUtils.ProbeInitialize(server, "mcp", chatAccessToken, cancellationToken);
            Assert.IsFalse(chatStatus is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, $"/mcp must accept a token granted for it, but answered {chatStatus}.");
        }
        //#endif

        // ---- bit Fabric is sent to its resource, and is vouched for there ----
        using (var anonymous = await httpClient.GetAsync(BitFabricPaths.HealthV1.TrimStart('/'), cancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.Contains($"{issuer}/.well-known/oauth-protected-resource/bitfabric", ChallengeOf(anonymous));
            Assert.Contains(OAuthScopes.BitFabric, ChallengeOf(anonymous));
        }

        using (var bitFabricMetadata = JsonDocument.Parse(await httpClient.GetStringAsync(".well-known/oauth-protected-resource/bitfabric", cancellationToken)))
        {
            Assert.AreEqual($"{issuer}/bitfabric", bitFabricMetadata.RootElement.GetProperty("resource").GetString());
            Assert.AreSequenceEqual([issuer], bitFabricMetadata.RootElement.GetProperty("authorization_servers").EnumerateArray().Select(item => item.GetString()).ToArray());
            Assert.AreEqual(BitJsonVersion(), bitFabricMetadata.RootElement.GetProperty("bit_template_version").GetString(),
                "bit Fabric tells an app made from bit-bp, and its age, by this version.");
            Assert.AreEqual(AppEnvironment.Current, bitFabricMetadata.RootElement.GetProperty("bit_environment").GetString(),
                "bit Fabric adds the deployment to its project under this name.");
        }

        var (bitFabricVerifier, bitFabricChallenge) = NewPkcePair();
        var bitFabricRequest = Request(server, bitFabricChallenge, OAuthScopes.BitFabric, "/bitfabric", BitFabricClientId);
        bitFabricRequest.RedirectUri = BitFabricRedirectUri;

        var consent = await oauthController.Review(bitFabricRequest, cancellationToken);

        Assert.IsTrue(consent.IsPreRegistered, "The consent page says a self-described application was vouched for by nobody here.");
        Assert.AreEqual("api.bitfabric.co", consent.ClientOrigin);
        Assert.AreSequenceEqual([OAuthScopes.BitFabric], consent.Scopes);

        // ---- A phishing copy of its request, sending the code elsewhere or without S256, gets none ----
        bitFabricRequest.RedirectUri = "https://attacker.example/api/v1/MonitoringClient/Callback";

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => oauthController.Approve(bitFabricRequest, cancellationToken));

        using (var authorize = await httpClient.GetAsync(AuthorizeUrl(bitFabricRequest), cancellationToken))
        {
            var location = authorize.Headers.Location?.ToString() ?? "";

            Assert.DoesNotContain("attacker.example", location, "The error goes to the consent page, never to an unregistered redirect uri.");
            Assert.Contains(PageUrls.OAuthConsent, location);
        }

        bitFabricRequest.RedirectUri = BitFabricRedirectUri;
        bitFabricRequest.CodeChallengeMethod = "plain";

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => oauthController.Approve(bitFabricRequest, cancellationToken));

        bitFabricRequest.CodeChallengeMethod = "S256";

        // ---- bit Fabric gets its token, reads the report and the settings, and renews it ----
        var bitFabricApproval = await oauthController.Approve(bitFabricRequest, cancellationToken);

        Assert.AreEqual(bitFabricRequest.State, QueryValueOf(bitFabricApproval.RedirectUrl, "state"));

        var bitFabricGrant = await ExchangeCode(server, bitFabricApproval.RedirectUrl, bitFabricVerifier, cancellationToken,
            clientId: BitFabricClientId, redirectUri: BitFabricRedirectUri);

        Assert.AreEqual(OAuthScopes.BitFabric, bitFabricGrant.GetProperty("scope").GetString());

        await AssertReadsTheHealthReportWithoutErrorTexts(server, adminClient, bitFabricGrant.GetProperty("access_token").GetString()!);
        await AssertReadsTheSettings(server, bitFabricGrant.GetProperty("access_token").GetString()!);

        var refreshToken = bitFabricGrant.GetProperty("refresh_token").GetString()!;
        var (refreshStatus, refreshBody) = await Refresh(server, refreshToken, cancellationToken, BitFabricClientId);

        Assert.AreEqual(HttpStatusCode.OK, refreshStatus, $"The refresh failed: {refreshBody}");

        using var refreshed = JsonDocument.Parse(refreshBody);
        var newRefreshToken = refreshed.RootElement.GetProperty("refresh_token").GetString()!;

        Assert.AreNotEqual(refreshToken, newRefreshToken, "Refresh tokens rotate.");

        await AssertReadsTheHealthReportWithoutErrorTexts(server, adminClient, refreshed.RootElement.GetProperty("access_token").GetString()!);

        // A refresh that can't succeed answers 400 invalid_grant, never 500: bit Fabric reconnects on the one and retries
        // later on the other, so telling them apart keeps it from retrying a dead approval forever.
        await AssertInvalidGrant(server, refreshToken, "The rotated-out refresh token, whose replay revokes the approval.");
        await AssertInvalidGrant(server, newRefreshToken, "The latest refresh token of an approval that was revoked.");
        await AssertInvalidGrant(server, "not-a-token", "A refresh token this server never issued.");
    }

    /// <summary>
    /// The report bit Fabric reads, with every check's status but no exception text: an exception can carry a host name or
    /// a connection string, which a token never takes out of the customer's server.
    /// </summary>
    private async Task AssertReadsTheHealthReportWithoutErrorTexts(AppTestServer server, AppClient client, string accessToken)
    {
        using var httpClient = server.CreateRawHttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, BitFabricPaths.HealthV1.TrimStart('/'));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, response.StatusCode, "The failing check makes the report Unhealthy, and the token reads it.");

        var report = await response.Content.ReadFromJsonAsync(client.Services.GetRequiredService<JsonSerializerOptions>().GetTypeInfo<HealthReportDto>(), TestContext.CancellationToken);

        Assert.IsNotNull(report);

        var failing = report.Entries["failing"];
        Assert.AreEqual("Down on purpose", failing.Description, "The check's own description is what the report is for.");
        Assert.IsNull(failing.Exception, "A token must never read a failure's exception.");

        var throwing = report.Entries["throwing"];
        Assert.AreEqual(HealthCheckStatus.Unhealthy, throwing.Status);
        Assert.IsNull(throwing.Exception);
        Assert.IsNull(throwing.Description, "A check that throws is described by its exception's message, which is the error text again.");
    }

    /// <summary>The settings lie beneath the same resource, so the token bit Fabric holds reads them with no second approval.</summary>
    private async Task AssertReadsTheSettings(AppTestServer server, string accessToken)
    {
        using var httpClient = server.CreateRawHttpClient();

        using (var anonymous = await httpClient.GetAsync(BitFabricPaths.SettingsV1.TrimStart('/'), TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.Contains($"{Issuer(server)}/.well-known/oauth-protected-resource/bitfabric", ChallengeOf(anonymous),
                "A reader that meets the settings first is sent to the resource whose token reads them.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, BitFabricPaths.SettingsV1.TrimStart('/'));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"The token should read {BitFabricPaths.SettingsV1}: {body}");

        // Field names stay pinned on purpose: bit Fabric reads them.
        using var settings = JsonDocument.Parse(body);
        Assert.IsTrue(settings.RootElement.GetProperty("caching").TryGetProperty("outputCachingEnabled", out _), body);
        Assert.AreEqual(BitJsonVersion(), settings.RootElement.GetProperty("template").GetProperty("version").GetString(), body);
    }

    private async Task AssertInvalidGrant(AppTestServer server, string refreshToken, string what)
    {
        var (status, body) = await Refresh(server, refreshToken, TestContext.CancellationToken, BitFabricClientId);

        Assert.AreEqual(HttpStatusCode.BadRequest, status, $"{what} Body: {body}");
        Assert.AreEqual("invalid_grant", JsonDocument.Parse(body).RootElement.GetProperty("error").GetString(), what);
    }

    private static string? BitJsonVersion()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && File.Exists(Path.Combine(directory.FullName, "bit.json")) is false)
        {
            directory = directory.Parent;
        }

        Assert.IsNotNull(directory, "No bit.json above the test binaries.");

        using var bitJson = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory.FullName, "bit.json")));

        return bitJson.RootElement.GetProperty("version").GetString();
    }

    private sealed class NoFetchHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new InvalidOperationException($"A configured client's metadata document was fetched from {request.RequestUri}.");
    }
}
