namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The Settings page's Account section, tab by tab: passwordless, change email, change phone, change password and delete account, each answered by the Workbench's stand-ins.</summary>
[TestClass, TestCategory("UITest")]
public class AccountSectionUITests : SettingsPageTest
{
    private const string NewEmail = "new.address@bitfabric.co";
    private const string NewPhone = "+31687654321";

    private ILocator Account => Section(AppStrings.AccountTitle);

    private ILocator DeleteDialog => View().GetByRole(AriaRole.Dialog, new() { Name = AppStrings.DeleteAccount, Exact = true });

    private ILocator Panel(string tab) => Account.GetByRole(AriaRole.Tabpanel, new() { Name = tab, Exact = true });

    private ILocator ButtonIn(ILocator panel, string name) => panel.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator TextField(ILocator panel, string name) => panel.GetByRole(AriaRole.Textbox, new() { Name = name, Exact = true });

    /// <summary>Opens a tab, which a narrow view may have moved into its More tabs menu.</summary>
    private async Task OpenAccountTab(string name)
    {
        var tab = Account.GetByRole(AriaRole.Tab, new() { Name = name, Exact = true });

        await Expect(Account.GetByRole(AriaRole.Tab).First).ToBeVisibleAsync();

        if (await tab.IsVisibleAsync())
        {
            await Press(tab);
        }
        else
        {
            await Press(Account.GetByRole(AriaRole.Button, new() { Name = AppStrings.MoreTabsTitle, Exact = true }));
            await Press(Account.GetByRole(AriaRole.Menuitemradio, new() { Name = name, Exact = true }));
        }

        await Expect(Panel(name)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Passwordless_Should_TurnOnAndOffAndStayAfterAReload()
    {
        await OpenSection(AppStrings.AccountTitle);

        var panel = Panel(AppStrings.Passwordless);

        await Press(ButtonIn(panel, AppStrings.EnablePasswordless));

        await Expect(ButtonIn(panel, AppStrings.DisablePasswordless)).ToBeVisibleAsync();

        await ReloadTheViewOnceSaved("\"HasPasskey\":true");

        await Expect(ButtonIn(panel, AppStrings.DisablePasswordless)).ToBeVisibleAsync();

        await Press(ButtonIn(panel, AppStrings.DisablePasswordless));

        await Expect(ButtonIn(panel, AppStrings.EnablePasswordless)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ChangingTheEmail_Should_AskForTheCodeAndThenTakeTheNewAddress()
    {
        await OpenSection(AppStrings.AccountTitle);
        await OpenAccountTab(AppStrings.Email);

        var panel = Panel(AppStrings.Email);
        var address = TextField(panel, AppStrings.Email);

        await Expect(address).ToHaveValueAsync(WorkbenchDemoUsers.All[0].Email);

        await TextField(panel, AppStrings.NewEmail).FillAsync(NewEmail);
        await Press(ButtonIn(panel, AppStrings.Submit));

        await Expect(Snack(AppStrings.SuccessfulSendChangeEmailTokenMessage)).ToBeVisibleAsync();
        await Expect(address).ToHaveValueAsync(NewEmail);
        await Expect(address).ToBeDisabledAsync();

        await Press(ButtonIn(panel, AppStrings.ResendEmailTokenButtonText));

        // The first code's message may still show: the resent one is in once the step's buttons stop loading.
        await Expect(ButtonIn(panel, AppStrings.EmailTokenConfirmButtonText)).ToBeEnabledAsync();

        await TypeCode(panel.GetByRole(AriaRole.Group, new() { Name = AppStrings.EmailToken, Exact = true }));

        await Expect(Snack(AppStrings.SignOutOfAllDevicesWarningMessage)).ToBeVisibleAsync();
        await Expect(TextField(panel, AppStrings.Email)).ToHaveValueAsync(NewEmail);
        await Expect(ButtonIn(panel, AppStrings.Submit)).ToBeVisibleAsync();
        await Expect(TextField(panel, AppStrings.NewEmail)).ToHaveValueAsync(string.Empty);
    }

    [TestMethod]
    public async Task ChangingThePhoneNumber_Should_AskForTheCodeAndThenTakeTheNewNumber()
    {
        await OpenSection(AppStrings.AccountTitle);
        await OpenAccountTab(AppStrings.Phone);

        var panel = Panel(AppStrings.Phone);

        await Expect(TextField(panel, AppStrings.PhoneNumber)).ToHaveValueAsync(new Regex(@"^\+31"));

        await panel.GetByRole(AriaRole.Group, new() { Name = AppStrings.NewPhoneNumber, Exact = true }).GetByRole(AriaRole.Textbox).FillAsync(NewPhone);
        await Press(ButtonIn(panel, AppStrings.Submit));

        await Expect(Snack(AppStrings.SuccessfulSendChangePhoneNumberTokenMessage)).ToBeVisibleAsync();

        await Press(ButtonIn(panel, AppStrings.ResendPhoneTokenButtonText));

        await Expect(ButtonIn(panel, AppStrings.PhoneTokenConfirmButtonText)).ToBeEnabledAsync();

        await TypeCode(panel.GetByRole(AriaRole.Group, new() { Name = AppStrings.PhoneToken, Exact = true }));

        await Expect(Snack(AppStrings.SignOutOfAllDevicesWarningMessage)).ToBeVisibleAsync();
        await Expect(ButtonIn(panel, AppStrings.Submit)).ToBeVisibleAsync();
        await Expect(TextField(panel, AppStrings.PhoneNumber)).ToHaveValueAsync(NewPhone);
    }

    // Material floats a field's label inside the field, where a link in the label would sit under the input.
    [TestMethod]
    public async Task ThePasswordTabsForgotPasswordLink_Should_BeWhatAClickOnItReachesInEveryDesignSystem()
    {
        foreach (var design in AppDesignSystems.All.Select(designSystem => designSystem.Key))
        {
            await OpenSection(AppStrings.AccountTitle, $"?design={design}");
            await OpenAccountTab(AppStrings.Password);

            var link = Panel(AppStrings.Password).GetByRole(AriaRole.Link, new() { Name = AppStrings.ForgotPasswordLink, Exact = true });

            await Expect(link).ToBeVisibleAsync();
            Assert.IsTrue(await link.EvaluateAsync<bool>("""
                link => {
                    const box = link.getBoundingClientRect();
                    const hit = document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2);
                    return hit !== null && link.contains(hit);
                }
                """), $"In {design}, a click on Forgot password reaches something else.");
        }
    }

    [TestMethod]
    public async Task AValidPassword_Should_SayItChangedAndEmptyTheForm()
    {
        await OpenSection(AppStrings.AccountTitle);
        await OpenAccountTab(AppStrings.Password);

        var panel = Panel(AppStrings.Password);

        await TextField(panel, AppStrings.OldPassword).FillAsync("old password");
        await TextField(panel, AppStrings.NewPassword).FillAsync("a new password");
        await TextField(panel, AppStrings.ConfirmNewPassword).FillAsync("a new password");
        await Press(ButtonIn(panel, AppStrings.ChangePasswordButtonText));

        await Expect(Snack(AppStrings.PasswordChangedSuccessfullyMessage)).ToBeVisibleAsync();

        foreach (var name in new[] { AppStrings.OldPassword, AppStrings.NewPassword, AppStrings.ConfirmNewPassword })
        {
            await Expect(TextField(panel, name)).ToHaveValueAsync(string.Empty);
        }
    }

    [TestMethod]
    public async Task DeletingTheAccount_Should_SignTheViewOut()
    {
        await OpenSection(AppStrings.AccountTitle, "?auth=signedin");
        await OpenAccountTab(AppStrings.Delete);

        await Press(ButtonIn(Panel(AppStrings.Delete), AppStrings.DeleteAccount));

        await Expect(DeleteDialog).ToBeVisibleAsync();

        await ReloadTheView();

        await Expect(Panel(AppStrings.Passwordless)).ToBeVisibleAsync();
        await Expect(DeleteDialog).ToHaveCountAsync(0);

        await OpenAccountTab(AppStrings.Delete);
        await Press(ButtonIn(Panel(AppStrings.Delete), AppStrings.DeleteAccount));
        await Press(DeleteDialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.Cancel, Exact = true }));

        await Expect(DeleteDialog).ToHaveCountAsync(0);
        await Expect(AccountButton(WorkbenchStrings.DemoUserYas)).ToBeVisibleAsync();

        await Press(ButtonIn(Panel(AppStrings.Delete), AppStrings.DeleteAccount));
        await Press(DeleteDialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.Delete, Exact = true }));

        await Expect(View().GetByText(AppStrings.NotAuthorizedSignedOutTitle)).ToBeVisibleAsync();
        await Expect(AccountButton(AppStrings.AccountMenuTitle)).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"\?auth=signedout(&|$)"));
    }
}
