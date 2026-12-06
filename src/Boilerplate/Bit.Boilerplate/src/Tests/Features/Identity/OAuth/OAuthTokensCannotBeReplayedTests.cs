//+:cnd:noEmit
using System.Text.Json;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Tests.Features.DevMcp;
using static Boilerplate.Tests.Features.Identity.OAuth.OAuthTestClient;

namespace Boilerplate.Tests.Features.Identity.OAuth;

[TestClass]
public class OAuthTokensCannotBeReplayedTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Whatever an attacker intercepts of an OAuth flow gets them no token: a link to their own redirect uri, a code
    /// without its verifier, a code or a refresh token used a second time, the app's own refresh token, or a token taken to
    /// another resource of this server.
    /// </summary>
    [TestMethod]
    public async Task OAuthTokensCannotBeReplayed()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => Register(configuration)).Start(cancellationToken);

        // ---- A crafted authorize link never sends the browser, or a code, to an unregistered redirect uri ----
        var (_, attackerChallenge) = NewPkcePair();
        var toTheAttacker = Request(server, attackerChallenge);
        toTheAttacker.RedirectUri = "https://attacker.example/steal";

        using (var httpClient = server.CreateRawHttpClient(new HttpClientHandler { AllowAutoRedirect = false }))
        using (var authorize = await httpClient.GetAsync(AuthorizeUrl(toTheAttacker), cancellationToken))
        {
            var location = authorize.Headers.Location?.ToString() ?? "";

            Assert.DoesNotContain("attacker.example", location, "Reporting the error there would be an open redirect that looks legitimate.");
            Assert.Contains(PageUrls.OAuthConsent, location, "The user lands on the app's own consent page, which says the request couldn't be identified.");
        }

        await using var adminClient = server.CreateAppClient();
        await using var globalAdminGrant = (await DevMcpTestUtils.SignInAsGlobalAdmin(adminClient, cancellationToken)).Grant;
        var oauthController = adminClient.GetController<IOAuthController>();

        // ---- A code presented with another verifier is a code somebody else intercepted ----
        var (_, challenge) = NewPkcePair();
        var (wrongVerifier, _) = NewPkcePair();
        var approvalForTheWrongVerifier = await oauthController.Approve(Request(server, challenge), cancellationToken);

        var (wrongVerifierStatus, wrongVerifierBody) = await PostToken(server, new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = QueryValueOf(approvalForTheWrongVerifier.RedirectUrl, "code")!,
            ["client_id"] = ClientId,
            ["redirect_uri"] = RedirectUri,
            ["code_verifier"] = wrongVerifier
        }, cancellationToken);

        Assert.AreEqual(HttpStatusCode.BadRequest, wrongVerifierStatus, "Accepting it makes PKCE decorative.");
        Assert.AreEqual("invalid_grant", ErrorOf(wrongVerifierBody));

        // ---- A code used twice is refused, and what its first use issued is revoked ----
        var (verifier, replayedChallenge) = NewPkcePair();
        var approval = await oauthController.Approve(Request(server, replayedChallenge), cancellationToken);
        var granted = await ExchangeCode(server, approval.RedirectUrl, verifier, cancellationToken);

        var (replayStatus, replayBody) = await PostToken(server, new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = QueryValueOf(approval.RedirectUrl, "code")!,
            ["client_id"] = ClientId,
            ["redirect_uri"] = RedirectUri,
            ["code_verifier"] = verifier
        }, cancellationToken);

        Assert.AreEqual(HttpStatusCode.BadRequest, replayStatus);
        Assert.AreEqual("invalid_grant", ErrorOf(replayBody));
        Assert.IsFalse(await SessionExists(server, SessionIdOf(granted.GetProperty("access_token").GetString()!)),
            "Whoever replayed the code proves the first token pair is compromised, so the session it opened has to go.");

        // ---- A refresh token used after its replacement ends the grant at once, however quickly it comes ----
        var (refreshVerifier, refreshChallenge) = NewPkcePair();
        var refreshApproval = await oauthController.Approve(Request(server, refreshChallenge), cancellationToken);
        var refreshGranted = await ExchangeCode(server, refreshApproval.RedirectUrl, refreshVerifier, cancellationToken);
        var refreshToken = refreshGranted.GetProperty("refresh_token").GetString()!;

        var (refreshStatus, refreshBody) = await Refresh(server, refreshToken, cancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, refreshStatus, $"The refresh grant should work at all: {refreshBody}");

        var (reusedStatus, reusedBody) = await Refresh(server, refreshToken, cancellationToken);

        Assert.AreEqual(HttpStatusCode.BadRequest, reusedStatus, "Two parties hold that token, and the server can't tell which one is the client.");
        Assert.AreEqual("invalid_grant", ErrorOf(reusedBody));
        Assert.IsFalse(await SessionExists(server, SessionIdOf(refreshGranted.GetProperty("access_token").GetString()!)), "The grant itself has to go.");

        // ---- The app's own refresh token, if stolen, can't be traded for an OAuth token ----
        await using (var userClient = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(userClient, cancellationToken);

            var firstPartyRefreshToken = await userClient.Services.GetRequiredService<IStorageService>().GetItem("refresh_token");
            Assert.IsNotNull(firstPartyRefreshToken, "Sign-in should have stored a refresh token.");

            foreach (var clientId in new[] { "", ClientId })
            {
                var (status, body) = await Refresh(server, firstPartyRefreshToken, cancellationToken, clientId);

                Assert.AreEqual(HttpStatusCode.BadRequest, status, $"The app's own refresh token was accepted by the OAuth token endpoint: {body}");
                Assert.AreEqual("invalid_grant", ErrorOf(body));
            }
        }

        //#if (signalR == true)
        // ---- Each token opens only the resource it was granted for: anybody may grant `chat`, `dev-mcp` takes a two-factor admin ----
        var (devMcpVerifier, devMcpChallenge) = NewPkcePair();
        var devMcpApproval = await oauthController.Approve(Request(server, devMcpChallenge), cancellationToken);
        var devMcpAccessToken = (await ExchangeCode(server, devMcpApproval.RedirectUrl, devMcpVerifier, cancellationToken)).GetProperty("access_token").GetString()!;

        Assert.AreEqual(HttpStatusCode.Unauthorized, await DevMcpTestUtils.ProbeInitialize(server, "mcp", devMcpAccessToken, cancellationToken),
            "/mcp asks for nothing more than a signed-in user, so it has to refuse a token of another audience itself.");

        var (chatVerifier, chatChallenge) = NewPkcePair();
        var chatApproval = await oauthController.Approve(Request(server, chatChallenge, OAuthScopes.Chat, "/mcp"), cancellationToken);
        var chatAccessToken = (await ExchangeCode(server, chatApproval.RedirectUrl, chatVerifier, cancellationToken)).GetProperty("access_token").GetString()!;

        Assert.AreEqual(HttpStatusCode.Unauthorized, await DevMcpTestUtils.ProbeInitialize(server, "dev-mcp", chatAccessToken, cancellationToken),
            "Even held by a two-factor global admin, a token for /mcp must not open the admin's diagnostics.");
        //#endif
    }

    private static string? ErrorOf(string body) => JsonDocument.Parse(body).RootElement.GetProperty("error").GetString();

    private async Task<bool> SessionExists(AppTestServer server, Guid sessionId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.AnyAsync(session => session.Id == sessionId, TestContext.CancellationToken);
    }
}
