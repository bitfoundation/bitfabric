using OtpNet;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// Two-factor sign-in as a user meets it in a real browser: she sets up an authenticator app once the code mailed to her
/// confirms it is her, is asked for its code at her next sign-in, can step back from that question, and once signed in
/// with both factors can turn two-factor off without being asked for another code; then the mailed code alone signs her
/// in again, and deleting her account asks for none either.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class TwoFactorSignInInTheBrowserTests : AppPageTest
{
    [TestMethod]
    public async Task TwoFactorSignInInTheBrowser()
    {
        var cancellationToken = TestContext.CancellationToken;

        // The app runs in this process and this test's browser opens it; the e-mails it sends are captured.
        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        // A new account with a password, signed in on the sign-in page.
        var user = await TestUser.CreateAndSignIn(Page, server, cancellationToken);

        // She sets up an authenticator app, whose key shows once the code mailed to her confirms it is her. The test plays
        // the app: it reads the shared key from the QR code's link.
        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Tfa}");
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.TfaConfigureAutAppShowKeyButtonText }).ClickAsync();
        var stepUpCode = await server.WaitForCapturedEmail(user.Email, e => e.Kind is CapturedEmailKind.ElevatedAccess, cancellationToken);
        await BitOtpInputUtils.FillOtpInputs(Page.Locator(".elevated-access"), stepUpCode.Token!);

        var qrCodeLink = await Page.Locator("a[href^='otpauth']").First.GetAttributeAsync("href") ?? "";
        var sharedKey = Regex.Match(qrCodeLink, "secret=([^&]+)").Groups[1].Value;
        Assert.IsFalse(string.IsNullOrWhiteSpace(sharedKey), $"No shared key in the QR code's link '{qrCodeLink}'.");

        await BitOtpInputUtils.FillOtpInputs(Page, AuthenticatorCode(sharedKey));
        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.TwoFactorAuthenticationEnabled)).ToBeVisibleAsync();

        // That signs her out of all her devices, this one included, within a few minutes, as the app warns her, so she goes
        // on in another browser, whatever time this one has left.
        await using var freshBrowser = await NewBrowserContext(server);
        var freshPage = await freshBrowser.NewPageAsync();
        await freshPage.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await freshPage.WaitForBlazorInteractive();

        // Her password is no longer enough: the app asks for the authenticator's code.
        await SubmitPassword(freshPage, user);
        var secondFactorStep = freshPage.GetByText(AppStrings.TfaPanelTitle, new() { Exact = true });
        await Expect(secondFactorStep).ToBeVisibleAsync();

        // The browser's back button closes that question and leaves her on the sign-in form, not on the page before.
        await freshPage.GoBackAsync(new() { WaitUntil = WaitUntilState.Commit });
        await Expect(secondFactorStep).ToBeHiddenAsync();
        await Expect(freshPage.GetByPlaceholder(AppStrings.PasswordPlaceholder)).ToBeVisibleAsync();
        await Expect(freshPage).ToHaveURLAsync(new Regex(Regex.Escape(PageUrls.SignIn), RegexOptions.IgnoreCase));

        // With the code, she is in.
        await SubmitPassword(freshPage, user);
        await Expect(secondFactorStep).ToBeVisibleAsync();
        await BitOtpInputUtils.FillOtpInputs(freshPage, AuthenticatorCode(sharedKey));
        await Expect(freshPage).ToHaveURLAsync(new Regex($"{PageUrls.Projects}$"));
        await Expect(freshPage.Locator(".bit-prs.persona").First).ToContainTextAsync(user.Email);

        // A two-factor sign-in counts as a recent proof, so turning two-factor off asks for no code.
        await freshPage.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Tfa}");
        await freshPage.GetByRole(AriaRole.Tab, new() { Name = AppStrings.TfaDisable2faHeader, Exact = true }).ClickAsync();
        await freshPage.GetByRole(AriaRole.Button, new() { Name = AppStrings.TfaDisable2faButtonText }).ClickAsync();
        await Expect(BitSnackBarUtils.GetSnackBar(freshPage, AppStrings.TwoFactorAuthenticationDisabled)).ToBeVisibleAsync();

        // That signs her out of every device again, this one included, so she goes on in a third browser: the mailed code
        // alone signs her in now, and that sign-in is a recent proof too, so deleting the account asks for no code.
        await using var thirdBrowser = await NewBrowserContext(server);
        var thirdPage = await thirdBrowser.NewPageAsync();
        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(thirdPage, server, user.Email, cancellationToken);

        await thirdPage.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}");
        await thirdPage.GetByText(AppStrings.Delete, new() { Exact = true }).ClickAsync();
        await thirdPage.GetByRole(AriaRole.Button, new() { Name = AppStrings.DeleteAccount }).ClickAsync();
        await thirdPage.GetByRole(AriaRole.Button, new() { Name = BitBlazorUIStrings.DialogOkText }).ClickAsync();
        await Expect(thirdPage).ToHaveTitleAsync(AppStrings.NotAuthorizedPageTitle);

        var emails = server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured;
        Assert.ContainsSingle(email => email.IsTo(user.Email) && email.Kind is CapturedEmailKind.ElevatedAccess, emails,
            "Another code was sent to confirm it was her, though she had just signed in with both factors.");
    }

    /// <summary>
    /// Types her e-mail and password on the sign-in page, opened inside the app so that the browser's back button stays
    /// inside it too.
    /// </summary>
    private static async Task SubmitPassword(IPage page, TestUser user)
    {
        await page.GoToInApp(PageUrls.SignIn);

        // The panel enables this button once it holds the address, so it says the app, not just the page, has it.
        var emailAccepted = page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText });
        await page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(user.Email, until: () => emailAccepted.IsEnabledAsync());
        await page.GetByPlaceholder(AppStrings.PasswordPlaceholder).FillEnsuringStable(user.Password);

        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();
    }

    /// <summary>The code an authenticator app shows for the shared key: TOTP, as ASP.NET Core Identity's authenticator uses.</summary>
    private static string AuthenticatorCode(string sharedKey) => new Totp(Base32Encoding.ToBytes(sharedKey)).ComputeTotp();
}
