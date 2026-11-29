//+:cnd:noEmit
using System.Text;
using System.Text.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Shared.Features.Identity.OAuth;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Identity.OAuth;

//#if (signalR == true)
/// <summary>
/// The consent page an MCP client sends the browser to. Signed in, it is shown in the app's own layout, whose account menu
/// switches the workspace or the account before the user answers, and what the page then names is what Authorize grants.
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
        var email = await CreateConfirmedAccount(server);
        var (consentUrl, _) = ConsentUrl(server);

        await Page.GotoAsync(consentUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

        // The sign-in page, in the identity layout, carrying the request as its return url.
        await Expect(Page).ToHaveTitleAsync(AppStrings.SignInPageTitle);
        Assert.Contains("return-url=", Page.Url);
        await Expect(Page.Locator(".nav-panel")).ToHaveCountAsync(0);

        await MagicLinkSignInUtils.RequestMagicLinkAndOtpOnCurrentPanel(Page, email);
        var otp = await server.WaitForCapturedEmail(email, captured => captured.Kind is CapturedEmailKind.Otp, TestContext.CancellationToken);
        await BitOtpInputUtils.FillOtpInputs(Page, otp.Token!);

        // Back on the same request, now in the app's own layout, with the account menu that switches workspace and account.
        await Expect(AuthorizeButton()).ToBeVisibleAsync();
        Assert.Contains(PageUrls.OAuthConsent, Page.Url);
        await Expect(Page.Locator(".nav-panel")).ToBeVisibleAsync();
        await Expect(Page.Locator(".bit-prs.persona").First).ToContainTextAsync(email);
        await Expect(ConsentFacts()).ToContainTextAsync(email);
    }

    [TestMethod]
    public async Task SwitchingTheAccount_Should_ChangeWhoTheConsentPageShows_AndWhoAuthorizeGrantsTo()
    {
        await using var server = await StartServer();
        var shownEmail = await CreateConfirmedAccount(server);
        var otherEmail = await CreateConfirmedAccount(server);

        // Both signed in on this device, the second one active.
        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, shownEmail, TestContext.CancellationToken);
        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, otherEmail, TestContext.CancellationToken);

        var (consentUrl, verifier) = ConsentUrl(server);
        await Page.GotoAsync(consentUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(ConsentFacts()).ToContainTextAsync(otherEmail);

        await AppMenuUtils.ClickItem(Page, callout => callout.Locator(".account-button", new() { HasText = shownEmail }));

        await Expect(Page.Locator(".bit-prs.persona").First).ToContainTextAsync(shownEmail);
        await Expect(ConsentFacts()).ToContainTextAsync(shownEmail);
        await Expect(ConsentFacts()).Not.ToContainTextAsync(otherEmail);

        var grant = await AuthorizeAndReadTheGrant(server, verifier);

        Assert.AreEqual(await TestAccountUtils.ReadUserId(server, shownEmail, TestContext.CancellationToken), grant.GetUserId(),
            "Authorize granted another account than the one the page showed after the switch.");
    }

    //#if (multitenant == true)
    [TestMethod]
    public async Task SwitchingTheWorkspace_Should_ChangeWhatTheConsentPageNames_AndWhatAuthorizeGrants()
    {
        await using var server = await StartServer();
        var email = await CreateConfirmedAccount(server);
        var userId = await TestAccountUtils.ReadUserId(server, email, TestContext.CancellationToken);
        var first = await AddWorkspace(server, userId);
        var second = await AddWorkspace(server, userId);

        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, email, TestContext.CancellationToken);

        var (consentUrl, verifier) = ConsentUrl(server);
        await Page.GotoAsync(consentUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(AuthorizeButton()).ToBeVisibleAsync();

        // Into the one the page doesn't name: sign-in may have put the session in either.
        var target = (await ConsentFacts().InnerTextAsync()).Contains(second.Name!) ? first : second;
        var previous = target == first ? second : first;

        await SwitchWorkspace(target);
        await Expect(ConsentFacts()).ToContainTextAsync(target.Name!);
        await Expect(ConsentFacts()).Not.ToContainTextAsync(previous.Name!);

        var grant = await AuthorizeAndReadTheGrant(server, verifier);

        Assert.AreEqual(target.Id, grant.GetTenantId(), "Authorize granted another workspace than the one the page named after the switch.");
        Assert.AreEqual(userId, grant.GetUserId());
    }

    private async Task SwitchWorkspace(Tenant tenant)
    {
        // By its text: the entry's accessible name takes in its chevron too.
        await AppMenuUtils.ClickItem(Page, callout => callout.GetByRole(AriaRole.Button).Filter(new() { HasTextRegex = new Regex($@"^\s*{Regex.Escape(AppStrings.Tenant)}\s*$") }));
        await Page.Locator(".app-menu-callout").GetByText(tenant.Title!, new() { Exact = true }).ClickAsync();
    }

    /// <summary>A workspace of the account's own, written directly: creating one through the api takes elevated access.</summary>
    private async Task<Tenant> AddWorkspace(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var tenant = new Tenant { Id = Guid.NewGuid(), Name = $"t{Guid.NewGuid():N}", Title = $"Workspace {Guid.NewGuid():N}" };

        await dbContext.Tenants.AddAsync(tenant, TestContext.CancellationToken);
        await dbContext.TenantMemberships.AddAsync(new() { Id = Guid.NewGuid(), TenantId = tenant.Id, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return tenant;
    }
    //#endif

    private ILocator AuthorizeButton() => Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Authorize, Exact = true });

    /// <summary>What the request is for: the application, the resource, the account and the workspace (See ConsentPage.razor).</summary>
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

        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["OAuth:Clients:0:ClientId"] = TestClientId;
            configuration["OAuth:Clients:0:ClientName"] = "Test MCP Client";
            configuration["OAuth:Clients:0:RedirectUris:0"] = TestRedirectUri;
        }).Start(TestContext.CancellationToken);

        return server;
    }

    /// <summary>The consent page the authorize endpoint sends an MCP client's browser to, and the PKCE verifier its client keeps.</summary>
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

    /// <summary>
    /// A new, confirmed account, through the api the sign in and confirm pages call: an AppClient can't share a server a
    /// browser drives. Signing it in afterwards mails a plain one-time code.
    /// </summary>
    private async Task<string> CreateConfirmedAccount(AppTestServer server)
    {
        var email = MagicLinkSignInUtils.NewTestEmail();

        using var api = server.CreateRawHttpClient();
        // The origin the api builds the e-mailed link for.
        api.DefaultRequestHeaders.Add("X-Origin", server.WebAppAddress.ToString());

        // An unknown e-mail auto-provisions the account and mails its confirmation code; the answer says it isn't
        // confirmed yet, which is expected here.
        using (await api.PostAsJsonAsync("api/v1/Identity/SendOtp", new IdentityRequestDto { Email = email }, TestContext.CancellationToken)) { }

        var captured = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.EmailToken, TestContext.CancellationToken);

        using var confirmed = await api.PostAsJsonAsync("api/v1/Identity/ConfirmEmail", new ConfirmEmailRequestDto { Email = email, Token = captured.Token }, TestContext.CancellationToken);
        confirmed.EnsureSuccessStatusCode();

        return email;
    }
}
//#endif
