//+:cnd:noEmit
using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The app's not-authorized page, as a signed-out visitor gets it on a page that needs signing in.</summary>
[TestClass, TestCategory("UITest")]
public class NotAuthorizedUITests : AppViewPageTest
{
    private ILocator Title => View().GetByRole(AriaRole.Heading, new() { Name = AppStrings.YouAreNotAuthorized, Exact = true });

    private ILocator SignIn => View().Locator(".body").GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true });

    [TestMethod, EverySurface]
    public async Task ASignedOutVisitor_Should_SeeItOnEveryPageThatNeedsSigningIn(WorkbenchSurface surface)
    {
        foreach (var page in new[]
        {
            //#if (module == "Admin")
            "dashboard",
            //#endif
            "settings", "buildings", "assistant", "shifts"
        })
        {
            await OpenWorkbench(page, "?auth=signedout");

            await Expect(Title).ToBeVisibleAsync();
            await Expect(View().GetByText(AppStrings.YouAreNotAuthorizedMessage)).ToBeVisibleAsync();
            await Expect(SignIn).ToBeVisibleAsync();
        }
    }

    [TestMethod, EverySurface]
    public async Task APageThatNeedsNoSignIn_Should_OpenForASignedOutVisitor(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme", "?auth=signedout");

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.ThemePageTitle);
        await Expect(Title).ToHaveCountAsync(0);
    }

    [TestMethod, EverySurface]
    public async Task SignIn_Should_OpenTheAppsSignInDialogAndThePageShouldOpenOnceSignedIn(WorkbenchSurface surface)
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
