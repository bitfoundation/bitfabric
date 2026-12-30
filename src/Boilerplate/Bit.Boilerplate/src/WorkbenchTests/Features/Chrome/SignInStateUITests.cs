namespace Boilerplate.WorkbenchTests.Features.Chrome;

/// <summary>The sign-in state in the tools: signed out, signed in, several accounts and the user picker, and what they change in the view.</summary>
[TestClass, TestCategory("UITest")]
public class SignInStateUITests : AppViewPageTest
{
    private ILocator State(string name) => SignInTools.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator NotAuthorized => View().GetByRole(AriaRole.Heading, new() { Name = AppStrings.YouAreNotAuthorized, Exact = true });

    private async Task PressState(string name)
    {
        await OpenTools();
        await Press(State(name));
        await Expect(State(name)).ToHaveAttributeAsync("aria-pressed", "true");
        await CloseTools();
    }

    [TestMethod]
    public async Task EachSignInState_Should_ChangeTheViewsPageMenuAndAccounts()
    {
        await OpenWorkbench("settings");

        var fullName = View().GetByRole(AriaRole.Textbox, new() { Name = AppStrings.FullName, Exact = true });

        await Expect(fullName).ToBeVisibleAsync();

        await PressState(WorkbenchStrings.SignedOut);

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?auth=signedout$"));
        await WaitForTheViewToReloadWith("auth=signedout");
        await Expect(NotAuthorized).ToBeVisibleAsync();
        await Expect(fullName).ToHaveCountAsync(0);
        await Expect(AccountButton(AppStrings.AccountMenuTitle)).ToBeVisibleAsync();
        await Expect(Header.Locator(".menu-displayname")).ToHaveCountAsync(0);

        await OpenAccountMenu();

        await Expect(MenuItem(AppStrings.SignIn)).ToBeVisibleAsync();
        await Expect(MenuItem(AppStrings.SignOut)).ToHaveCountAsync(0);

        await CloseAccountMenu();
        await OpenTools();

        await Expect(UserPicker).ToBeDisabledAsync();

        await CloseTools();
        await PressState(WorkbenchStrings.SignedIn);

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?auth=signedin$"));
        await WaitForTheViewToReloadWith("auth=signedin");
        await Expect(fullName).ToHaveValueAsync(WorkbenchStrings.DemoUserYas);
        await Expect(NotAuthorized).ToHaveCountAsync(0);
        await Expect(AccountButton(WorkbenchStrings.DemoUserYas)).ToBeVisibleAsync();

        await OpenAccountMenu();

        await Expect(AccountMenu.GetByText(WorkbenchDemoUsers.All[0].Email)).ToBeVisibleAsync();
        await Expect(MenuItem(AppStrings.SignOut)).ToBeVisibleAsync();
        await Expect(MenuItem(AppStrings.AddAnotherAccount)).ToBeVisibleAsync();
        await Expect(OtherAccount(WorkbenchStrings.DemoUserSaleh)).ToHaveCountAsync(0);
        await Expect(OtherAccount(WorkbenchStrings.DemoUserZahra)).ToHaveCountAsync(0);

        await CloseAccountMenu();
        await PressState(WorkbenchStrings.MultiAccount);

        await Expect(Page).Not.ToHaveURLAsync(new Regex("auth="));
        await WaitForTheViewToReloadWithout("auth=");

        await OpenAccountMenu();

        await Expect(OtherAccount(WorkbenchStrings.DemoUserSaleh)).ToBeVisibleAsync();
        await Expect(OtherAccount(WorkbenchStrings.DemoUserZahra)).ToBeVisibleAsync();

        await Press(MenuItem(AppStrings.AddAnotherAccount));

        await ExpectTheAccountMenuClosed();
        await Expect(SignInDialog).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheUserPicker_Should_SignTheViewInAsThatUserWithTheirPermissions()
    {
        await OpenWorkbench("theme");

        await OpenSideMenu();

        await Expect(SideMenuGroup(AppStrings.Management)).ToHaveCountAsync(1);

        // The view remembers whether its side menu is open, so the user's reload waits until the menu's closing is saved after its opening.
        await WaitUntilSaved("\"IsNavPanelOpen\":true");
        await CloseSideMenu();
        await WaitUntilSaved("\"IsNavPanelOpen\":false");

        await OpenTools();

        await Expect(UserPicker).ToContainTextAsync(WorkbenchStrings.DemoUserYas);

        await PickUser(WorkbenchStrings.DemoUserZahra);

        await Expect(UserPicker).ToContainTextAsync(WorkbenchStrings.DemoUserZahra);

        await CloseTools();

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?user=2$"));
        await WaitForTheViewToReloadWith("user=2");
        await Expect(AccountButton(WorkbenchStrings.DemoUserZahra)).ToBeVisibleAsync();

        await OpenSideMenu();

        await Expect(SideMenuGroup(AppStrings.Management)).ToHaveCountAsync(0);
    }
}
