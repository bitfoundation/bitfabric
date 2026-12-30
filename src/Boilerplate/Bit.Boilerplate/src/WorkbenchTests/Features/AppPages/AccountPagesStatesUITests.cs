using Boilerplate.Workbench.Components.Pages.AppPages;
using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;
using Boilerplate.Workbench.Infrastructure.Models;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>What a person meets of their account once things don't go the usual way: a wrong PIN, sign-up closed and every privileged place taken.</summary>
[TestClass, TestCategory("UITest")]
public class AccountPagesStatesUITests : SettingsPageTest
{
    [TestMethod]
    public async Task AWrongPin_Should_SayWhatIsLeft()
    {
        await OpenWorkbench("account-lock", Switch(AccountLockHost.DialogSwitch, AccountLockHost.Unlock));
        await TypeAWrongPin();
        await Expect(View().GetByText(string.Format(AppStrings.WrongPinAttemptsLeft, AccountPinCipher.MaxFailedAttempts - 1)).First).ToBeVisibleAsync();

        await OpenWorkbench("account-lock", Switch(AccountLockHost.DialogSwitch, AccountLockHost.UnlockLast));
        await TypeAWrongPin();
        await Expect(View().GetByText(AppStrings.TooManyWrongPins)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ClosedSignUp_Should_ShowOnBothPages()
    {
        await OpenWorkbench("sign-up", Switch(SignInHost.SignUpSwitch, SignInHost.SignUpClosed));
        await Expect(View().GetByText(AppStrings.SignUpClosed)).ToBeVisibleAsync();
        await Expect(View().GetByPlaceholder(AppStrings.EmailPlaceholder)).ToHaveCountAsync(0);

        await OpenWorkbench("sign-in", Switch(SignInHost.SignUpSwitch, SignInHost.SignUpClosed));
        await Expect(View().GetByPlaceholder(AppStrings.EmailPlaceholder)).ToBeVisibleAsync();
        await Expect(View().GetByRole(AriaRole.Link, new() { Name = AppStrings.SignUp, Exact = true })).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ADeviceOverTheLimit_Should_FindEveryPlaceTaken()
    {
        await OpenSection(AppStrings.SessionsTitle, Switch(SettingsSampleAccount.PrivilegedSwitch, SettingsSampleAccount.NotPrivileged));

        var message = string.Format(AppStrings.PrivilegedDeviceLimitMessage, 3, 3).Split('\n')[0].Trim();
        await Expect(Section(AppStrings.SessionsTitle).GetByText(message).First).ToBeVisibleAsync();
    }

    private async Task TypeAWrongPin()
    {
        await View().Locator(".bit-otp-inp").First.PressSequentiallyAsync("00000000");
    }

    private static string Switch(string key, string value) => $"?{WorkbenchScenario.SwitchQueryPrefix}{key}={value}";
}
