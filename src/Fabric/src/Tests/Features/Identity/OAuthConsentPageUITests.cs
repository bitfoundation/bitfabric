using System.Text;
using System.Text.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Shared.Features.Identity.OAuth;
using Bit.Fabric.Tests.Features.Layout;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// The consent page an AI app sends the browser to. Signed in, it is shown in the app's own layout, whose account menu
/// switches the team or the account before the user answers, and what the page then names is what Authorize grants.
/// Signed out, it goes to the sign-in page and comes back to the same request. The request asks for the chatbot's
/// <c>chat</c> scope, which any signed-in user can grant.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class OAuthConsentPageUITests : AppPageTest
{
    private const string TestClientId = "test-mcp-client";
    private const string TestRedirectUri = "http://127.0.0.1:33418/callback";

    [TestMethod]
    public async Task ASignedOutVisitor_Should_SignInFirst_AndComeBackToTheConsentPage_InTheAppsLayout()
    {
        await using var server = await StartServer();
        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);
        var (consentUrl, _) = ConsentUrl(server);

        await Page.GotoAsync(consentUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

        // The sign-in page, in the identity layout, carrying the request as its return url.
        await Expect(Page).ToHaveTitleAsync(AppStrings.SignInPageTitle);
        Assert.Contains("return-url=", Page.Url);
        await Expect(AppShellPage.NavPanel(Page)).ToHaveCountAsync(0);

        await SignInPanelUtils.FillCredentials(Page, email, TestUsers.Password);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();

        // Back on the same request, now in the app's own layout, with the account menu that switches team and account.
        await Expect(AuthorizeButton()).ToBeVisibleAsync();
        Assert.Contains(PageUrls.OAuthConsent, Page.Url);
        await Expect(AppShellPage.NavPanel(Page)).ToBeVisibleAsync();
        await Expect(AppShellPage.AccountMenuButton(Page, email)).ToBeVisibleAsync();
        await Expect(ConsentFacts()).ToContainTextAsync(email);
    }

    [TestMethod]
    public async Task SwitchingTheAccount_Should_ChangeWhoTheConsentPageShows_AndWhoAuthorizeGrantsTo()
    {
        await using var server = await StartServer();
        var shownEmail = await TestUsers.SignUp(server, TestContext.CancellationToken);
        var otherEmail = await TestUsers.SignUp(server, TestContext.CancellationToken);

        // Both signed in on this device, the second one active.
        await SignInPanelUtils.SignIn(Page, server, shownEmail, TestUsers.Password, shownEmail);
        await SignInPanelUtils.SignIn(Page, server, otherEmail, TestUsers.Password, otherEmail);

        var (consentUrl, verifier) = ConsentUrl(server);
        await Page.GotoAsync(consentUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(ConsentFacts()).ToContainTextAsync(otherEmail);

        await AppShellPage.OpenAccountMenu(Page, otherEmail);
        await AppShellPage.AccountMenu(Page).Locator(".account-button", new() { HasText = shownEmail }).ClickAsync();

        await Expect(AppShellPage.AccountMenuButton(Page, shownEmail)).ToBeVisibleAsync();
        await Expect(ConsentFacts()).ToContainTextAsync(shownEmail);
        await Expect(ConsentFacts()).Not.ToContainTextAsync(otherEmail);

        var grant = await AuthorizeAndReadTheGrant(server, verifier);

        Assert.AreEqual(await UserIdOf(server, shownEmail), grant.GetUserId(),
            "Authorize granted another account than the one the page showed after the switch.");
    }

    [TestMethod]
    public async Task SwitchingTheTeam_Should_ChangeWhatTheConsentPageNames_AndWhatAuthorizeGrants()
    {
        await using var server = await StartServer();
        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);
        var userId = await UserIdOf(server, email);
        var first = await AddTeam(server, userId);
        var second = await AddTeam(server, userId);

        await SignInPanelUtils.SignIn(Page, server, email, TestUsers.Password, email);

        var (consentUrl, verifier) = ConsentUrl(server);
        await Page.GotoAsync(consentUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(AuthorizeButton()).ToBeVisibleAsync();

        // Into the one the page doesn't name: sign-in may have put the session in either.
        var target = (await ConsentFacts().InnerTextAsync()).Contains(second.Name!) ? first : second;
        var previous = target == first ? second : first;

        await SwitchTeam(email, target);
        await Expect(ConsentFacts()).ToContainTextAsync(target.Name!);
        await Expect(ConsentFacts()).Not.ToContainTextAsync(previous.Name!);

        var grant = await AuthorizeAndReadTheGrant(server, verifier);

        Assert.AreEqual(target.Id, grant.GetTenantId(), "Authorize granted another team than the one the page named after the switch.");
        Assert.AreEqual(userId, grant.GetUserId());
    }

    private async Task SwitchTeam(string accountMenuButtonName, Tenant team)
    {
        await AppShellPage.OpenAccountMenu(Page, accountMenuButtonName);
        // By its text: the entry's accessible name takes in its chevron too.
        await AppShellPage.AccountMenu(Page).GetByRole(AriaRole.Button).Filter(new() { HasTextRegex = new Regex($@"^\s*{Regex.Escape(AppStrings.Tenant)}\s*$") }).ClickAsync();
        await AppShellPage.AccountMenu(Page).GetByText(team.Title!, new() { Exact = true }).ClickAsync();
    }

    /// <summary>A team of the user's own, written directly, as a member who accepted.</summary>
    private async Task<Tenant> AddTeam(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var team = new Tenant { Id = Guid.NewGuid(), Name = $"t{Guid.NewGuid():N}", Title = $"Team {Guid.NewGuid():N}" };

        await dbContext.Tenants.AddAsync(team, TestContext.CancellationToken);
        await dbContext.TenantMemberships.AddAsync(new() { Id = Guid.NewGuid(), TenantId = team.Id, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return team;
    }

    private async Task<Guid> UserIdOf(AppTestServer server, string email)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await dbContext.Users.Where(user => user.Email == email).Select(user => user.Id).SingleAsync(TestContext.CancellationToken);
    }

    private ILocator AuthorizeButton() => Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Authorize, Exact = true });

    /// <summary>What the request is for: the application, the resource, the account and the team (See ConsentPage.razor).</summary>
    private ILocator ConsentFacts() => Page.Locator(".consent-facts");

    /// <summary>
    /// Presses Authorize, catches the browser on its way back to the client with the code, and exchanges the code the way
    /// the client would. Returns the claims of the token the client got.
    /// </summary>
    private async Task<ClaimsPrincipal> AuthorizeAndReadTheGrant(AppTestServer server, string verifier)
    {
        var returned = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        await Page.RouteAsync($"{TestRedirectUri}**", async route =>
        {
            returned.TrySetResult(route.Request.Url);
            await route.FulfillAsync(new() { Status = 200, ContentType = "text/plain", Body = "The client got its code." });
        });

        await AuthorizeButton().ClickAsync();

        var code = QueryHelpers.ParseQuery(new Uri(await returned.Task.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken)).Query)["code"].ToString();

        using var httpClient = server.CreateRawHttpClient();
        using var response = await httpClient.PostAsync("oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["client_id"] = TestClientId,
            ["redirect_uri"] = TestRedirectUri,
            ["code_verifier"] = verifier
        }), TestContext.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"The code exchange failed: {body}");

        using var token = JsonDocument.Parse(body);

        return IAuthTokenProvider.ParseAccessToken(token.RootElement.GetProperty("access_token").GetString(), validateExpiry: false);
    }

    private async Task<AppTestServer> StartServer()
    {
        var server = new AppTestServer(Context);

        // Index 1: Development's own monitoring client is at 0.
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["OAuth:Clients:1:ClientId"] = TestClientId;
            configuration["OAuth:Clients:1:ClientName"] = "Test MCP Client";
            configuration["OAuth:Clients:1:RedirectUris:0"] = TestRedirectUri;
        }).Start(TestContext.CancellationToken);

        return server;
    }

    /// <summary>The consent page the authorize endpoint sends an AI app's browser to, and the PKCE verifier its client keeps.</summary>
    private static (string Url, string Verifier) ConsentUrl(AppTestServer server)
    {
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        var url = QueryHelpers.AddQueryString(new Uri(server.WebAppAddress, PageUrls.OAuthConsent).ToString(), new Dictionary<string, string?>
        {
            ["client_id"] = TestClientId,
            ["redirect_uri"] = TestRedirectUri,
            ["response_type"] = "code",
            ["scope"] = OAuthScopes.Chat,
            ["state"] = "test-state",
            ["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["code_challenge_method"] = "S256",
            // The issuer is the api the page calls (See GetIssuer).
            ["resource"] = $"{server.ApiAppAddress.ToString().TrimEnd('/')}/mcp"
        });

        return (url, verifier);
    }
}
