using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The Settings page's two-factor section on the stand-in: setting it up, the recovery codes, resetting the key and turning it off.</summary>
[TestClass, TestCategory("UITest")]
public class TwoFactorSectionUITests : SettingsPageTest
{
    private ILocator TwoFactor => Section(AppStrings.TfaTitle);

    private ILocator Verify => TwoFactor.GetByRole(AriaRole.Button, new() { Name = AppStrings.TfaConfigureAutAppVerifyButtonText, Exact = true });

    private ILocator Code => TwoFactor.GetByRole(AriaRole.Group, new() { Name = AppStrings.TfaConfigureAutAppVerificationCodeLabel, Exact = true });

    private ILocator RecoveryCodes => TwoFactor.GetByText(new Regex(@"^\d{5}-\d{5}$"));

    private ILocator Tab(string name) => TwoFactor.GetByRole(AriaRole.Tab, new() { Name = name, Exact = true });

    private async Task TurnOn()
    {
        await OpenSection(AppStrings.TfaTitle);
        await TypeCode(Code);

        await Expect(Snack(AppStrings.TwoFactorAuthenticationEnabled)).ToBeVisibleAsync();
        await Expect(Tab(AppStrings.TfaRecoveryCodesHeader)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheSetup_Should_ShowTheQrCodeAndTheKey()
    {
        await OpenSection(AppStrings.TfaTitle);

        await Expect(TwoFactor.GetByRole(AriaRole.Img, new() { Name = AppStrings.TfaQrCodeAlt, Exact = true })).ToBeVisibleAsync();
        await Expect(TwoFactor.GetByText(SettingsSampleAccount.Format(SettingsSampleAccount.FirstKey), new() { Exact = true })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheVerifyButton_Should_RefuseAnIncompleteCode()
    {
        await OpenSection(AppStrings.TfaTitle);

        await TypeCode(Code, "123");
        await Press(Verify);

        // As the server's: only a code the authenticator app shows, six digits here, turns it on.
        await Expect(TwoFactor.GetByText(AppStrings.InvalidToken, new() { Exact = true }).First).ToBeVisibleAsync();
        await Expect(Code.GetByRole(AriaRole.Textbox).First).ToBeFocusedAsync();
        await Expect(Code.GetByRole(AriaRole.Textbox).First).ToHaveValueAsync("");
        await Expect(Verify).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AFullCode_Should_TurnItOnAndShowTheRecoveryCodesOnlyOnceUntilNewOnesAreMade()
    {
        await TurnOn();

        await Expect(RecoveryCodes.First).ToBeVisibleAsync();

        await ReloadTheViewOnceSaved("\"IsTwoFactorEnabled\":true");

        // As the server keeps them: on, with the codes it can't show again, and a way to make new ones.
        await Expect(Tab(AppStrings.TfaRecoveryCodesHeader)).ToBeVisibleAsync();
        await Expect(RecoveryCodes).ToHaveCountAsync(0);
        await Expect(TwoFactor.GetByText(AppStrings.TfaRecoveryCodesGenerateWraning)).ToBeVisibleAsync();

        await Press(TwoFactor.GetByRole(AriaRole.Button, new() { Name = AppStrings.TfaRecoveryCodesGenerateButtonText, Exact = true }));

        await Expect(RecoveryCodes.First).ToBeVisibleAsync();
        await Expect(TwoFactor.GetByText(AppStrings.TfaRecoveryCodesGenerateWraning)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ResettingTheKey_Should_WarnAboutSigningOut()
    {
        await TurnOn();

        await Press(Tab(AppStrings.TfaAuthAppHeader));
        await Expect(TwoFactor.GetByText(AppStrings.TfaAuthAppWarning)).ToBeVisibleAsync();

        await Press(TwoFactor.GetByRole(AriaRole.Button, new() { Name = AppStrings.TfaAuthAppResetKeyButtonText, Exact = true }));

        await Expect(Snack(AppStrings.SignOutOfAllDevicesWarningMessage)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Disabling_Should_BringTheSetupBackAndStayAfterAReload()
    {
        await TurnOn();

        await Press(Tab(AppStrings.TfaDisable2faHeader));
        await Expect(TwoFactor.GetByText(AppStrings.TfaDisable2faWarning)).ToBeVisibleAsync();

        await Press(TwoFactor.GetByRole(AriaRole.Button, new() { Name = AppStrings.TfaDisable2faButtonText, Exact = true }));

        await Expect(Snack(AppStrings.TwoFactorAuthenticationDisabled)).ToBeVisibleAsync();
        await Expect(Verify).ToBeVisibleAsync();

        await ReloadTheViewOnceSaved("\"IsTwoFactorEnabled\":false");

        await Expect(Verify).ToBeVisibleAsync();
    }
}
