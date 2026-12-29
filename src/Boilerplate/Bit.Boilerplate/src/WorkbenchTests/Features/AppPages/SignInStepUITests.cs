using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The sign-in page's code box opens by a link, so it can be compared and captured in every view the first form can.</summary>
[TestClass, TestCategory("UITest")]
public class SignInStepUITests : AppViewPageTest
{
    [TestMethod]
    [DataRow("code-email", "page", "Gmail")]
    [DataRow("code-email", "dialog", "Gmail")]
    [DataRow("code-phone", "page", "WhatsApp")]
    public async Task ACodesStep_Should_OpenAtItsBox(string step, string surface, string onlyInThisBox)
    {
        await OpenWorkbench("sign-in", $"?sw-step={step}&sw-surface={surface}");

        await Expect(View().Locator(".bit-otp-inp")).ToHaveCountAsync(6);
        await Expect(View().GetByText(onlyInThisBox).First).ToBeVisibleAsync();
        await Expect(View().GetByPlaceholder(AppStrings.EmailPlaceholder)).ToHaveCountAsync(0);

        await View().Locator(".bit-otp-inp").First.PressSequentiallyAsync("123456");
        await Expect(Snack(WorkbenchStrings.SignInNote)).ToBeVisibleAsync();
    }
}
