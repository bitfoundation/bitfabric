using OtpNet;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Two-factor sign-in as a user meets it in a real browser: she sets up an authenticator app once the code mailed to her
/// confirms it is her, is asked for its code at her next sign-in, can step back from that question, and once signed in
/// with both factors can turn two-factor off and delete her account without being asked for another code.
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

        await SignOut();

        // Her password is no longer enough: the app asks for the authenticator's code.
        await SubmitPassword(user);
        var secondFactorStep = Page.GetByText(AppStrings.TfaPanelTitle, new() { Exact = true });
        await Expect(secondFactorStep).ToBeVisibleAsync();

        // The browser's back button closes that question and leaves her on the sign-in form, not on the page before.
        await Page.GoBackAsync(new() { WaitUntil = WaitUntilState.Commit });
        await Expect(secondFactorStep).ToBeHiddenAsync();
        await Expect(Page.GetByPlaceholder(AppStrings.PasswordPlaceholder)).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(Regex.Escape(PageUrls.SignIn), RegexOptions.IgnoreCase));

        // With the code, she is in.
        await SubmitPassword(user);
        await Expect(secondFactorStep).ToBeVisibleAsync();
        await BitOtpInputUtils.FillOtpInputs(Page, AuthenticatorCode(sharedKey));
        await Expect(Page).ToHaveURLAsync(server.WebAppAddress.ToString());
        await Expect(Page.Locator(".bit-prs.persona").First).ToContainTextAsync(user.Email);

        // A two-factor sign-in counts as a recent proof, so turning two-factor off asks for no code...
        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Tfa}");
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.TfaDisable2faHeader, Exact = true }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.TfaDisable2faButtonText }).ClickAsync();
        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.TwoFactorAuthenticationDisabled)).ToBeVisibleAsync();

        // ...and neither does deleting the account, which signs her out.
        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}");
        await Page.GetByText(AppStrings.Delete, new() { Exact = true }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.DeleteAccount }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = BitBlazorUIStrings.DialogOkText }).ClickAsync();
        await Expect(Page).ToHaveTitleAsync(AppStrings.NotAuthorizedPageTitle);

        var emails = server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured;
        Assert.ContainsSingle(email => email.IsTo(user.Email) && email.Kind is CapturedEmailKind.ElevatedAccess, emails,
            "Another code was sent to confirm it was her, though she had just signed in with both factors.");
    }

    /// <summary>
    /// Types her e-mail and password on the sign-in page, opened inside the app so that the browser's back button stays
    /// inside it too.
    /// </summary>
    private async Task SubmitPassword(TestUser user)
    {
        await Page.GoToInApp(PageUrls.SignIn);

        // The panel enables this button once it holds the address, so it says the app, not just the page, has it.
        var emailAccepted = Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText });
        await Page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(user.Email, until: () => emailAccepted.IsEnabledAsync());
        await Page.GetByPlaceholder(AppStrings.PasswordPlaceholder).FillEnsuringStable(user.Password);

        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();
    }

    private async Task SignOut()
    {
        await AppMenuUtils.ClickItem(Page, AppStrings.SignOut);

        // The confirmation's button has the menu item's name, so it is looked for in the confirmation.
        await Expect(Page.GetByText(AppStrings.SignOutPrompt)).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Alertdialog, new() { Name = AppStrings.SignOut }).GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }).ClickAsync();

        // Signed out, the account menu's button shows its signed-out icon in place of the user's picture.
        await Expect(Page.Locator("header .app-menu .menu-icon")).ToBeVisibleAsync();
    }

    /// <summary>The code an authenticator app shows for the shared key: TOTP, as ASP.NET Core Identity's authenticator uses.</summary>
    private static string AuthenticatorCode(string sharedKey) => new Totp(Base32Encoding.ToBytes(sharedKey)).ComputeTotp();
}
