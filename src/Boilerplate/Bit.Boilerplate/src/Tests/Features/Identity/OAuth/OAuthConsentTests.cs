//+:cnd:noEmit
using OtpNet;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;
using Boilerplate.Tests.Features.DevMcp;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif
using static Boilerplate.Tests.Features.Identity.OAuth.OAuthTestClient;

namespace Boilerplate.Tests.Features.Identity.OAuth;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class OAuthConsentTests : AppPageTest
{
    /// <summary>
    /// The consent page an MCP client sends the browser to, answered only by the user it names, for what she holds. A
    /// signed-out admin signs in and comes back to the same request, turns on the two-factor it needs from the page, and
    /// Authorize hands the client a token for /dev-mcp alone. Another site can't answer for her, an account without the
    /// feature is refused, and after a switch of workspace or of account the page names what Authorize then grants.
    /// </summary>
    [TestMethod]
    public async Task OAuthConsent()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => Register(configuration)).Start(cancellationToken);

        // ---- A signed-out global admin, without two-factor yet, follows an MCP client's request for /dev-mcp ----
        var admin = await TestUser.Create(server, cancellationToken);
        await using var globalAdminGrant = await GrantGlobalAdmin(server, admin.Id);

        var (devMcpConsentUrl, devMcpVerifier) = ConsentUrl(server, OAuthScopes.DevMcp, "/dev-mcp");

        await Page.GotoAsync(devMcpConsentUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(Page).ToHaveTitleAsync(AppStrings.SignInPageTitle);
        Assert.Contains("return-url=", Page.Url, "The sign-in page has to bring her back to the request.");

        await MagicLinkSignInUtils.RequestMagicLinkAndOtpOnCurrentPanel(Page, admin.Email);
        await BitOtpInputUtils.FillOtpInputs(Page, (await server.WaitForCapturedEmail(admin.Email, captured => captured.Kind is CapturedEmailKind.Otp, cancellationToken)).Token!);

        // ---- Back on the same request, which says what is missing and leads to it ----
        await Expect(Page.GetByText(AppStrings.OAuthConsentTwoFactorRequiredTitle)).ToBeVisibleAsync();
        Assert.Contains(PageUrls.OAuthConsent, Page.Url);

        await Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.OAuthConsentTurnOnTwoFactor }).ClickAsync();

        // The settings' two-factor section, which shows the key once the code mailed to her confirms it is her, and where
        // the test plays the authenticator app.
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.TfaConfigureAutAppShowKeyButtonText }).ClickAsync();
        var stepUpCode = await server.WaitForCapturedEmail(admin.Email, captured => captured.Kind is CapturedEmailKind.ElevatedAccess, cancellationToken);
        await BitOtpInputUtils.FillOtpInputs(Page.Locator(".elevated-access"), stepUpCode.Token!);
        var qrLink = Page.Locator("a[href^='otpauth']").First;
        await qrLink.WaitForAsync();
        var authenticatorUri = await qrLink.GetAttributeAsync("href") ?? throw new InvalidOperationException("The otpauth link has no href.");
        var secret = Regex.Match(authenticatorUri, "secret=([^&]+)").Groups[1].Value;

        // Filling the last digit enables it, so no click on Verify.
        await BitOtpInputUtils.FillOtpInputs(Page, ComputeTotp(secret));

        // Turning it on doesn't put the second factor into this session, so the way back is a new sign-in.
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.TfaReturnSignInAgain }).ClickAsync();

        await Expect(Page).ToHaveTitleAsync(AppStrings.SignInPageTitle);
        await MagicLinkSignInUtils.RequestMagicLinkAndOtpOnCurrentPanel(Page, admin.Email);
        await BitOtpInputUtils.FillOtpInputs(Page, (await server.WaitForCapturedEmail(admin.Email, captured => captured.Kind is CapturedEmailKind.Otp, cancellationToken)).Token!);

        await Expect(Page.GetByText(AppStrings.TfaPanelTitle)).ToBeVisibleAsync();
        await BitOtpInputUtils.FillOtpInputs(Page, ComputeTotp(secret));

        // ---- The same request again, which this session can now authorize, naming her ----
        await Expect(AuthorizeButton()).ToBeVisibleAsync();
        Assert.Contains(PageUrls.OAuthConsent, Page.Url);
        await Expect(Page.GetByText(AppStrings.OAuthConsentTwoFactorRequiredTitle)).ToHaveCountAsync(0);
        await Expect(ConsentFacts()).ToContainTextAsync(admin.Email);

        // Read now: once authorized, the page is on the client's loopback origin, whose storage holds no token.
        var adminSessionToken = await ReadAccessToken();

        var devMcpGrant = await AuthorizeAndExchange(server, devMcpVerifier);
        var devMcpAccessToken = devMcpGrant.GetProperty("access_token").GetString()!;

        Assert.AreEqual(admin.Id, IAuthTokenProvider.ParseAccessToken(devMcpAccessToken, validateExpiry: false).GetUserId());

        // ---- The token opens /dev-mcp, and nothing else of her account, which her own session token is let into ----
        await using (var mcp = await DevMcpTestUtils.Connect(server, devMcpAccessToken, "dev-mcp", cancellationToken))
        {
            Assert.IsNotEmpty(await mcp.ListToolsAsync(cancellationToken: cancellationToken), "/dev-mcp answered the token but lists no tool.");
        }

        Assert.AreEqual(HttpStatusCode.OK, await StatusWith(server, "api/v1/User/GetCurrentUser", adminSessionToken, cancellationToken),
            "The control: her session token is let into the api, or the refusal below proves nothing.");
        Assert.AreEqual(HttpStatusCode.Unauthorized, await StatusWith(server, "api/v1/User/GetCurrentUser", devMcpAccessToken, cancellationToken));

        // ---- Another site can't answer the consent page for her: without her token, or with her cookie alone ----
        var codesBefore = await CountCodes(server, admin.Id);
        var (_, challenge) = NewPkcePair();
        var request = Request(server, challenge);

        using (var httpClient = server.CreateRawHttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }))
        {
            foreach (var answer in (string[])[nameof(IOAuthController.Approve), nameof(IOAuthController.Deny)])
            {
                using (var anonymous = await httpClient.PostAsJsonAsync($"api/v1/OAuth/{answer}", request, JsonOptions(server).GetTypeInfo<OAuthAuthorizeRequestDto>(), cancellationToken))
                {
                    Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode, $"{answer} answered a caller with no token.");
                }

                // What a cross-site form post would carry, were the cookie not SameSite=Strict.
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
                formPost.Headers.Add("Cookie", $"access_token={adminSessionToken}");

                using var cookieOnly = await httpClient.SendAsync(formPost, cancellationToken);

                Assert.IsFalse(cookieOnly.IsSuccessStatusCode, $"{answer} answered a form post that only the cookie authenticated: {cookieOnly.StatusCode}.");
            }
        }

        Assert.AreEqual(codesBefore, await CountCodes(server, admin.Id), "Nothing may be approved for her by another site.");

        //#if (signalR == true)
        // ---- A second account on the device, an ordinary member: she has no /dev-mcp to delegate ----
        var member = await TestUser.Create(server, cancellationToken);
        //#if (multitenant == true)
        var firstWorkspace = await AddWorkspace(server, member.Id);
        var secondWorkspace = await AddWorkspace(server, member.Id);
        //#endif

        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, member.Email, cancellationToken);

        await Page.GotoAsync(ConsentUrl(server, OAuthScopes.DevMcp, "/dev-mcp").Url, new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(Page.GetByText(AppStrings.OAuthConsentRequestCannotBeAuthorized)).ToBeVisibleAsync();
        await Expect(AuthorizeButton()).ToHaveCountAsync(0);

        //#if (multitenant == true)
        // ---- The chatbot's `chat` scope: Authorize grants the workspace the page names after a switch, and a refresh keeps it ----
        var (workspaceConsentUrl, workspaceVerifier) = ConsentUrl(server, OAuthScopes.Chat, "/mcp");
        await Page.GotoAsync(workspaceConsentUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(AuthorizeButton()).ToBeVisibleAsync();

        // Into the one the page doesn't name: sign-in may have put the session in either.
        var target = (await ConsentFacts().InnerTextAsync()).Contains(secondWorkspace.Name!) ? firstWorkspace : secondWorkspace;
        var previous = target == firstWorkspace ? secondWorkspace : firstWorkspace;

        await SwitchWorkspace(target);
        await Expect(ConsentFacts()).ToContainTextAsync(target.Name!);
        await Expect(ConsentFacts()).Not.ToContainTextAsync(previous.Name!);

        var memberSessionToken = await ReadAccessToken();
        var workspaceGrant = await AuthorizeAndExchange(server, workspaceVerifier);

        Assert.AreEqual(target.Id.ToString(), TenantIdOf(workspaceGrant.GetProperty("access_token").GetString()!),
            "Authorize granted another workspace than the one the page named after the switch.");

        var (refreshStatus, refreshBody) = await Refresh(server, workspaceGrant.GetProperty("refresh_token").GetString()!, cancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, refreshStatus, $"The refresh grant should work at all: {refreshBody}");
        Assert.AreEqual(target.Id.ToString(), TenantIdOf(JsonDocument.Parse(refreshBody).RootElement.GetProperty("access_token").GetString()!),
            "The client refreshes on its own and never names a workspace, so the refresh has to keep it.");

        // A workspace she never joined is refused, even when the request names it.
        var (_, otherTenantChallenge) = NewPkcePair();
        var namingAnotherTenant = Request(server, otherTenantChallenge, OAuthScopes.Chat, "/mcp");
        namingAnotherTenant.TenantId = TenantConfiguration.FallbackTenantId.ToString();

        using (var httpClient = server.CreateRawHttpClient())
        using (var approve = new HttpRequestMessage(HttpMethod.Post, "api/v1/OAuth/Approve") { Content = JsonContent.Create(namingAnotherTenant, JsonOptions(server).GetTypeInfo<OAuthAuthorizeRequestDto>()) })
        {
            approve.Headers.Authorization = new AuthenticationHeaderValue("Bearer", memberSessionToken);

            using var response = await httpClient.SendAsync(approve, cancellationToken);

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, "A workspace is granted only to an accepted member of it.");
        }
        //#endif

        // ---- Authorize grants the account the page shows, after the account menu switched to the other one ----
        var (accountConsentUrl, accountVerifier) = ConsentUrl(server, OAuthScopes.Chat, "/mcp");
        await Page.GotoAsync(accountConsentUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(ConsentFacts()).ToContainTextAsync(member.Email);

        await AppMenuUtils.ClickItem(Page, callout => callout.Locator(".account-button", new() { HasText = admin.Email }));

        await Expect(ConsentFacts()).ToContainTextAsync(admin.Email);
        await Expect(ConsentFacts()).Not.ToContainTextAsync(member.Email);

        var accountGrant = await AuthorizeAndExchange(server, accountVerifier);

        Assert.AreEqual(admin.Id, IAuthTokenProvider.ParseAccessToken(accountGrant.GetProperty("access_token").GetString(), validateExpiry: false).GetUserId(),
            "Authorize granted another account than the one the page showed after the switch.");
        //#endif
    }

    private ILocator AuthorizeButton() => Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Authorize, Exact = true });

    /// <summary>What the request is for: the application, the resource, the account and the workspace (See ConsentPage.razor).</summary>
    private ILocator ConsentFacts() => Page.Locator(".consent-facts");

    private Task<string> ReadAccessToken() =>
        Page.EvaluateAsync<string>("() => localStorage.getItem('access_token') ?? sessionStorage.getItem('access_token')");

    /// <summary>
    /// Presses Authorize, catches the browser on its way back to the client with the code - nothing listens on the
    /// client's loopback port - and exchanges the code the way the client would.
    /// </summary>
    private async Task<JsonElement> AuthorizeAndExchange(AppTestServer server, string verifier)
    {
        var returned = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pattern = $"{RedirectUri}**";

        await Page.RouteAsync(pattern, async route =>
        {
            returned.TrySetResult(route.Request.Url);
            await route.FulfillAsync(new() { Status = 200, ContentType = "text/plain", Body = "The client got its code." });
        });

        try
        {
            await AuthorizeButton().ClickAsync();

            var redirect = await returned.Task.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken);

            return await ExchangeCode(server, redirect, verifier, TestContext.CancellationToken);
        }
        finally
        {
            await Page.UnrouteAsync(pattern);
        }
    }

    /// <summary>The consent page the authorize endpoint sends an MCP client's browser to, and the PKCE verifier its client keeps.</summary>
    private static (string Url, string Verifier) ConsentUrl(AppTestServer server, string scope, string resourcePath)
    {
        var (verifier, challenge) = NewPkcePair();

        var url = QueryHelpers.AddQueryString(new Uri(server.WebAppAddress, PageUrls.OAuthConsent).ToString(), new Dictionary<string, string?>
        {
            ["client_id"] = ClientId,
            ["redirect_uri"] = RedirectUri,
            ["response_type"] = "code",
            ["scope"] = scope,
            ["state"] = "test-state",
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
            // The issuer is the api the page calls.
            ["resource"] = $"{Issuer(server)}{resourcePath}"
        });

        return (url, verifier);
    }

    /// <summary>The seeded g-admin role, which holds System.DevMcp, written directly; disposing the handle revokes it.</summary>
    private async Task<TestAccountUtils.GlobalAdminGrant> GrantGlobalAdmin(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var globalAdminRoleId = await dbContext.Roles.Where(role => role.Name == AppRoles.GlobalAdmin).Select(role => role.Id).SingleAsync(TestContext.CancellationToken);

        await dbContext.UserRoles.AddAsync(new UserRole { UserId = userId, RoleId = globalAdminRoleId }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return new TestAccountUtils.GlobalAdminGrant(server, userId);
    }

    private async Task<int> CountCodes(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OAuthAuthorizationCodes.CountAsync(code => code.UserId == userId, TestContext.CancellationToken);
    }

    private static JsonSerializerOptions JsonOptions(AppTestServer server) => server.WebApp.Services.GetRequiredService<JsonSerializerOptions>();

    private static string ComputeTotp(string base32Secret) => new Totp(Base32Encoding.ToBytes(base32Secret)).ComputeTotp();

    //#if (multitenant == true)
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
}
