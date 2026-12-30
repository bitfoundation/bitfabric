//+:cnd:noEmit
using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The app's not-authorized page in a view: a page that needs no sign-in opens without it, and its Sign in leads into the page.</summary>
[TestClass, TestCategory("UITest")]
public class NotAuthorizedUITests : AppViewPageTest
{
    private ILocator Title => View().GetByRole(AriaRole.Heading, new() { Name = AppStrings.NotAuthorizedSignedOutTitle, Exact = true });

    private ILocator SignIn => View().Locator(".body").GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true });

    [TestMethod]
    public async Task APageThatNeedsNoSignIn_Should_OpenForASignedOutVisitor()
    {
        await OpenWorkbench("theme", "?auth=signedout");

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.ThemePageTitle);
        await Expect(Title).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task SignIn_Should_OpenTheAppsSignInDialogAndThePageShouldOpenOnceSignedIn()
    {
        await OpenWorkbench("settings", "?auth=signedout");

        await Press(SignIn);

        await Expect(View().GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText, Exact = true })).ToBeVisibleAsync();

        await OpenTools();
        await Press(SignInTools.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.SignedIn, Exact = true }));
        await CloseTools();

        await Expect(View().GetByRole(AriaRole.Textbox, new() { Name = AppStrings.FullName, Exact = true })).ToHaveValueAsync(WorkbenchStrings.DemoUserYas);
        await Expect(Title).ToHaveCountAsync(0);
    }
}
