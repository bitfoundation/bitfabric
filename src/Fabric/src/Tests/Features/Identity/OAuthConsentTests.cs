using System.Text;
using System.Text.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Bit.Fabric.Server.Api;
using Bit.Fabric.Shared.Features.Identity.OAuth;
using Bit.Fabric.Shared.Features.Identity.OAuth.Dtos;
using Bit.Fabric.Server.Api.Features.Identity.OAuth.Services;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// What the consent page's answers are held to, now that it sits in the app's layout, whose account menu switches the
/// account and the team while it is open: an approval is for the account the page showed or for none, and only the
/// user's own calls can give one. And bit Fabric's own client, listed under <c>OAuth:Clients</c>, is shown as vouched for.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public partial class OAuthConsentTests
{
    public TestContext TestContext { get; set; } = default!;

    private const string TestClientId = "test-mcp-client";
    private const string TestRedirectUri = "http://127.0.0.1:33418/callback";

    /// <summary>
    /// The page sends back the account Review named (<see cref="OAuthConsentDto.UserId"/>), and an approval for an account
    /// the session no longer is, switched to in another tab for example, is refused rather than issued to whoever the
    /// session is now. Reviewed again, the request is the new account's to approve.
    /// </summary>
    [TestMethod]
    public async Task AnApproval_Should_BeRefused_OnceTheSessionIsAnotherAccountThanTheConsentPageShowed()
    {
        await using var server = await StartServer();
        await using var client = server.CreateAppClient();

        var shownEmail = await SignUpAndSignIn(server, client);

        var (verifier, request) = BuildRequest(server);
        var oauthController = client.GetController<IOAuthController>();

        var shown = await oauthController.Review(request, TestContext.CancellationToken);
        Assert.AreEqual(shownEmail, shown.UserName, "The page names the account an approval is for.");

        // Another account signs in on the device, the way the account menu's "add another account" does.
        var otherEmail = await SignUpAndSignIn(server, client);

        request.UserId = shown.UserId;

        var refusal = await Assert.ThrowsExactlyAsync<BadRequestException>(
            () => oauthController.Approve(request, TestContext.CancellationToken),
            "The page showed one account and the session is another's: an approval now would grant the account nobody saw.");

        // The consent page reads this key to review the request again for the account the session is now (See ConsentPage).
        Assert.AreEqual(nameof(AppStrings.OAuthErrorAccountChanged), refusal.Key);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            Assert.AreEqual(0, await dbContext.OAuthAuthorizationCodes.CountAsync(code => code.UserId == shown.UserId, TestContext.CancellationToken),
                "Reviewing and a refused approval issue nothing, so a request left unanswered leaves nothing behind.");
        }

        request.UserId = null;
        var reviewedAgain = await oauthController.Review(request, TestContext.CancellationToken);
        Assert.AreEqual(otherEmail, reviewedAgain.UserName);

        request.UserId = reviewedAgain.UserId;
        var approval = await oauthController.Approve(request, TestContext.CancellationToken);
        var granted = await ExchangeCode(server, approval.RedirectUrl, verifier);

        Assert.AreEqual(reviewedAgain.UserId, granted.GetUserId(),
            "Reviewed again, the approval is for the account the session is in now, which the page then names.");
    }

    /// <summary>
    /// With no token the api answers 401, and the access token cookie alone, which a cross-site form post would carry were
    /// it not SameSite=Strict, gets a form body refused before anything is approved (See AutoCsrfProtectionFilter).
    /// </summary>
    [TestMethod]
    public async Task ApproveAndDeny_Should_RefuseACallerWithoutTheUsersOwnToken()
    {
        await using var server = await StartServer();
        await using var client = server.CreateAppClient();
        await SignUpAndSignIn(server, client);

        var accessToken = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");
        var userId = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetUserId();
        var (_, request) = BuildRequest(server);

        using var httpClient = server.CreateRawHttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false });

        foreach (var answer in (string[])[nameof(IOAuthController.Approve), nameof(IOAuthController.Deny)])
        {
            using (var anonymous = await httpClient.PostAsJsonAsync($"api/v1/OAuth/{answer}", request, TestContext.CancellationToken))
            {
                Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode, $"{answer} answered a caller with no token.");
            }

            using var formPost = new HttpRequestMessage(HttpMethod.Post, $"api/v1/OAuth/{answer}")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["ClientId"] = request.ClientId!,
                    ["RedirectUri"] = request.RedirectUri!,
                    ["ResponseType"] = request.ResponseType!,
                    ["Scope"] = request.Scope!,
                    ["CodeChallenge"] = request.CodeChallenge!,
                    ["CodeChallengeMethod"] = request.CodeChallengeMethod!,
                    ["Resource"] = request.Resource!
                })
            };
            formPost.Headers.Add("Cookie", $"access_token={accessToken}");

            using var cookieOnly = await httpClient.SendAsync(formPost, TestContext.CancellationToken);

            Assert.IsFalse(cookieOnly.IsSuccessStatusCode, $"{answer} answered a form post that only the cookie authenticated: {cookieOnly.StatusCode}.");
        }

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.AreEqual(0, await dbContext.OAuthAuthorizationCodes.CountAsync(code => code.UserId == userId, TestContext.CancellationToken));
    }

    /// <summary>
    /// bit Fabric's Production is listed under <c>OAuth:Clients</c> in appsettings.json, as in the template, so a consent
    /// for it no longer says nobody here vouched for it. Development lists its own client in its place, so the entry is
    /// read from appsettings.json and configured the same way. Its client id is the https address of its metadata
    /// document, which the configuration answers without fetching it, and it is held to the one redirect uri configured
    /// for it and to PKCE like any client.
    /// </summary>
    [TestMethod]
    public async Task BitFabricsOwnClient_Should_BeVouchedFor_AndHeldToItsConfiguredRedirectUri()
    {
        var bitFabric = ReadConfiguredClient("https://api.bitfabric.co/api/v1/MonitoringClient/Metadata");

        Assert.AreEqual("bit Fabric", bitFabric.ClientName);
        Assert.AreSequenceEqual(["https://api.bitfabric.co/api/v1/MonitoringClient/Callback"], bitFabric.RedirectUris,
            "The callback bit Fabric's Production sends, which its metadata document lists (See MonitoringOAuthClient.CallbackPath).");

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services =>
        {
            // Configured, it is never fetched; a fetch fails here, which would leave the client unidentified.
            services.AddHttpClient(OAuthClientResolver.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => new NoFetchHandler());
        }, configureTestConfiguration: configuration =>
        {
            configuration["OAuth:Clients:1:ClientId"] = bitFabric.ClientId;
            configuration["OAuth:Clients:1:ClientName"] = bitFabric.ClientName;
            configuration["OAuth:Clients:1:RedirectUris:0"] = bitFabric.RedirectUris.Single();
        }).Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        await SignUpAndSignIn(server, client);

        var (_, request) = BuildRequest(server);
        request.ClientId = bitFabric.ClientId;
        request.RedirectUri = bitFabric.RedirectUris.Single();
        var oauthController = client.GetController<IOAuthController>();

        var consent = await oauthController.Review(request, TestContext.CancellationToken);

        Assert.IsTrue(consent.IsPreRegistered, "The consent page says a self-described application was vouched for by nobody here.");
        Assert.AreEqual("bit Fabric", consent.ClientName);
        Assert.AreEqual("api.bitfabric.co", consent.ClientOrigin);

        request.RedirectUri = "https://attacker.example/api/v1/MonitoringClient/Callback";

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => oauthController.Approve(request, TestContext.CancellationToken),
            "A redirect uri other than the configured one would take the code elsewhere.");

        request.RedirectUri = bitFabric.RedirectUris.Single();
        request.CodeChallengeMethod = "plain";

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => oauthController.Approve(request, TestContext.CancellationToken),
            "A configured client still takes PKCE with S256.");
    }

    private async Task<AppTestServer> StartServer()
    {
        var server = new AppTestServer();

        // Index 1: Development's own monitoring client is at 0.
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["OAuth:Clients:1:ClientId"] = TestClientId;
            configuration["OAuth:Clients:1:ClientName"] = "Test MCP Client";
            configuration["OAuth:Clients:1:RedirectUris:0"] = TestRedirectUri;
        }).Start(TestContext.CancellationToken);

        return server;
    }

    /// <summary>A new user, signed in on <paramref name="client"/>; a user already signed in there stays on the device.</summary>
    private async Task<string> SignUpAndSignIn(AppTestServer server, AppClient client)
    {
        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);

        await client.AuthManager.SignIn(new() { Email = email, Password = TestUsers.Password }, TestContext.CancellationToken);

        return email;
    }

    /// <summary>A request for the chatbot's <c>chat</c> scope, which any signed-in user can grant, and its PKCE verifier.</summary>
    private static (string Verifier, OAuthAuthorizeRequestDto Request) BuildRequest(AppTestServer server)
    {
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        return (verifier, new()
        {
            ClientId = TestClientId,
            RedirectUri = TestRedirectUri,
            ResponseType = "code",
            Scope = OAuthScopes.Chat,
            State = "test-state",
            CodeChallenge = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            CodeChallengeMethod = "S256",
            Resource = $"{server.ApiAppAddress.ToString().TrimEnd('/')}/mcp"
        });
    }

    private async Task<ClaimsPrincipal> ExchangeCode(AppTestServer server, string redirectUrl, string verifier)
    {
        using var httpClient = server.CreateRawHttpClient();
        using var response = await httpClient.PostAsync("oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = QueryHelpers.ParseQuery(new Uri(redirectUrl).Query)["code"].ToString(),
            ["client_id"] = TestClientId,
            ["redirect_uri"] = TestRedirectUri,
            ["code_verifier"] = verifier
        }), TestContext.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"The code exchange failed: {body}");

        using var token = JsonDocument.Parse(body);

        return IAuthTokenProvider.ParseAccessToken(token.RootElement.GetProperty("access_token").GetString(), validateExpiry: false);
    }

    /// <summary>The client Server.Api's appsettings.json lists, as every environment but Development reads it.</summary>
    private static OAuthClientOptions ReadConfiguredClient(string clientId)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && File.Exists(Path.Combine(directory.FullName, "Server", "Bit.Fabric.Server.Api", "appsettings.json")) is false)
        {
            directory = directory.Parent;
        }

        Assert.IsNotNull(directory, "No Server.Api appsettings.json above the test binaries.");

        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(directory.FullName, "Server", "Bit.Fabric.Server.Api", "appsettings.json"))
            .Build();

        var clients = configuration.GetSection("OAuth:Clients").Get<OAuthClientOptions[]>() ?? [];

        return clients.SingleOrDefault(client => client.ClientId == clientId)
            ?? throw new AssertFailedException($"appsettings.json lists no OAuth client {clientId}.");
    }

    private sealed class NoFetchHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new InvalidOperationException($"A configured client's metadata document was fetched from {request.RequestUri}.");
    }
}
