using Boilerplate.Tests.Infrastructure.Components;
using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Identity;

/// <summary>
/// A passkey on the live AdminPanel, where its relying party id is the deployment's own domain, derived per request from
/// the origin the app declares (See <c>HttpRequestExtensions.GetWebAppUrl</c>) - which a loopback server has to be talked
/// into being "localhost". The rest of the passkey journey, the password, the identifiers and the second factor run
/// in-process in the template's own tests (<c>PasskeysTests</c>, <c>PasswordResetAndChangeTests</c>,
/// <c>ChangeEmailOrPhoneTests</c>, <c>TwoFactorSignInInTheBrowserTests</c>).
/// <para>
/// Every code is read out of the deployment's own Hangfire jobs through <c>/dev-mcp</c> (See
/// <see cref="AppTestBase.WaitForSixDigit"/>), and the passkey ceremonies run against a CDP virtual authenticator.
/// </para>
/// </summary>
[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebAccountSecurityJourneyTests : AppTestBase
{
    private const string firstPassword = "e2e-first-password";

    protected override IAppOpener AppOpener => new WebAppOpener();

    /// <summary>
    /// <list type="number">
    /// <item>A CDP virtual <b>platform</b> authenticator is attached to the page (auto-approving user presence and user
    /// verification), so <c>navigator.credentials.create()</c> / <c>get()</c> complete headlessly. Chromium only, so any
    /// other browser skips.</item>
    /// <item>On Settings &gt; Account &gt; Passwordless she enrols a passkey, answering the mailed step-up code first.</item>
    /// <item>She signs out, and the fingerprint button on the sign-in page signs her straight back in.</item>
    /// </list>
    /// </summary>
    [TestMethod]
    public async Task User_Should_EnablePasswordless_AndSignInWithThePasskey()
    {
        await SkipWithoutGlobalAdminCredentials();

        if (Browser.BrowserType.Name is not "chromium")
        {
            Assert.Inconclusive("The WebAuthn virtual authenticator is only available through a Chromium CDP session.");
            return;
        }

        var cancellationToken = TestContext.CancellationToken;
        var mcp = (await DeployedApiClientProvider.GetGlobalApiClient(cancellationToken)).McpClient!;
        var email = NewTestEmail();

        RegisterForCleanup(() => DeleteAccounts([email], []));

        var page = await OpenApp(App.AdminPanel);

        // The authenticator lives on the page's target, so it survives every navigation below.
        await AddVirtualAuthenticator(page);

        await SignInNewUser(page, email, firstPassword, mcp);

        // 1. Enrol the passkey. Passwordless is the account section's first (default) tab, so its button is already up.
        await page.GoToInApp(AccountSectionUrl);

        var mailedBefore = await mcp.HangfireJobIds(email, cancellationToken);
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.EnablePasswordless }).ClickAsync();
        var enabled = BitSnackBarUtils.GetSnackBar(page, AppStrings.EnablePasswordlessSuccessMessage);
        await FillElevatedAccessIfPrompted(page, email, mailedBefore, mcp, enabled);

        await Expect(enabled).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = AppStrings.DisablePasswordless })).ToBeVisibleAsync();

        // 2. Sign out and back in with the passkey. The button is icon-only (a Fingerprint), and it shows up once the
        //    panel's first render has found a configured credential (See SignInPanel.OnAfterFirstRenderAsync).
        await SignOut(page);
        await page.GoToInApp(PageUrls.SignIn);
        await page.Locator("button:has(.bit-icon--Fingerprint)").ClickAsync();
        await Expect(page).Not.ToHaveURLAsync(SignInPageUrl);
    }

    /// <summary>
    /// Enables the CDP WebAuthn domain and attaches a virtual <b>platform</b> ("internal") authenticator that
    /// auto-confirms user presence and user verification, so both ceremonies complete without a device or a gesture.
    /// </summary>
    private static async Task AddVirtualAuthenticator(IPage page)
    {
        var cdp = await page.Context.NewCDPSessionAsync(page);

        await cdp.SendAsync("WebAuthn.enable");

        await cdp.SendAsync("WebAuthn.addVirtualAuthenticator", new Dictionary<string, object>
        {
            ["options"] = new Dictionary<string, object>
            {
                ["protocol"] = "ctap2",
                ["transport"] = "internal",             // platform authenticator - matches AuthenticatorAttachment.Platform
                ["hasResidentKey"] = true,
                ["hasUserVerification"] = true,
                ["isUserVerified"] = true,              // user verification always satisfied (the options require it)
                ["automaticPresenceSimulation"] = true, // user presence auto-confirmed - no touch needed
            }
        });
    }

    /// <summary>Signs out through the header's app menu and the dialog that confirms it.</summary>
    private async Task SignOut(IPage page)
    {
        await ClickAppMenuItem(page, AppStrings.SignOut);

        // SignOutConfirmDialog's OK, looked up in the dialog: on Blazor Server the menu's own "Sign out" is still there until
        // the round trip that closes the menu, and the dialog only after the one that opens it.
        await page.GetByRole(AriaRole.Alertdialog, new() { Name = AppStrings.SignOut })
                  .GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }).ClickAsync();

        // Signed out, the account menu's button shows its signed-out icon in place of the user's picture.
        await Expect(page.Locator("header .app-menu .menu-icon")).ToBeVisibleAsync();
    }

    private static string NewTestEmail() => $"e2e-{Guid.NewGuid():N}@bitfabric.co";

    private static string AccountSectionUrl => $"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}";

    private static Regex SignInPageUrl => new(Regex.Escape(PageUrls.SignIn), RegexOptions.IgnoreCase);
}
