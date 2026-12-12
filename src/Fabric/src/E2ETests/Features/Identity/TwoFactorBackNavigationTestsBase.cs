namespace Bit.Fabric.E2ETests.Features.Identity;

/// <summary>
/// The second factor's step stands in for a dialog over the sign in form (See SignInPanel.HideTfaAndOtpPanels): going
/// back from it closes it and leaves the user on the form - not on the previous page, and not out of a native app. The
/// global admin's second factor is an authenticator app, so the password step mails nothing and, left unanswered, signs
/// nothing in. The browser's back button is Bit.Fabric.Tests' TwoFactorSignInInTheBrowserTests.
/// </summary>
public abstract class TwoFactorBackNavigationTestsBase : AppTestBase
{
    /// <summary>The platform's own way back.</summary>
    protected abstract Task GoBack(IPage page);

    [TestMethod]
    public virtual async Task GoingBackFromTheSecondFactor_Should_ReturnToTheSignInForm()
    {
        var globalAdmin = await TestSiteAccounts.GlobalAdminPassword();

        var page = await OpenApp();
        await WaitUntilInteractive(page);

        await GoToWhenInteractive(page, PageUrls.SignIn);

        await SignInPanelUtils.FillCredentials(page, globalAdmin.Email, globalAdmin.Password);
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();

        var secondFactorStep = page.GetByText(AppStrings.TfaPanelTitle, new() { Exact = true });
        await Expect(secondFactorStep).ToBeVisibleAsync();

        await GoBack(page);

        await Expect(secondFactorStep).ToBeHiddenAsync();
        await Expect(page.GetByPlaceholder(AppStrings.PasswordPlaceholder)).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(SignInPageUrl);
    }
}
