using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>A list that couldn't be loaded says so: "no users" would read as if they were gone.</summary>
[TestClass, TestCategory("UITest")]
public class LoadFailedUITests : AppViewPageTest
{
    [TestMethod]
    [DataRow("users", nameof(AppStrings.NoUserMessage))]
    [DataRow("roles", nameof(AppStrings.NoRoleMessage))]
    public async Task AListThatFailedToLoad_Should_SaySoAndOfferToTryAgain(string page, string emptyText)
    {
        await OpenWorkbench(page, "?data=error");

        await Expect(View().GetByText(AppStrings.LoadFailed, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.TryAgain, Exact = true })).ToBeVisibleAsync();
        await Expect(View().GetByText(AppStrings.ResourceManager.GetString(emptyText)!, new() { Exact = true })).ToHaveCountAsync(0);
    }
}
