using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>A form of the app sent with an invalid field in a view.</summary>
[TestClass, TestCategory("UITest")]
public class InvalidFormUITests : AppViewPageTest
{
    [TestMethod]
    public async Task AnEmptyForm_Should_TakeTheUserToItsFirstInvalidField()
    {
        await OpenWorkbench("sign-in");

        await Press(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText }));

        await Expect(View().Locator(".validation-message")).ToBeVisibleAsync();
        await Expect(View().GetByPlaceholder(AppStrings.EmailPlaceholder)).ToBeFocusedAsync();
        await Expect(View().GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }
}
