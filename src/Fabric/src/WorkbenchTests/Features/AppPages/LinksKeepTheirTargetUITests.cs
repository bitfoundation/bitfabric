using Bit.Fabric.Workbench.Components.Pages.AppPages;

namespace Bit.Fabric.WorkbenchTests.Features.AppPages;

/// <summary>A link of the app that opens another page of the Workbench opens it on what the link names, such as a section.</summary>
[TestClass, TestCategory("UITest")]
public class LinksKeepTheirTargetUITests : SettingsPageTest
{
    [TestMethod]
    public async Task ALinkToASectionOfTheSettings_Should_OpenThatSection()
    {
        await OpenWorkbench(NotAuthorizedHost.PageKey, $"?{WorkbenchScenario.SwitchQueryPrefix}{NotAuthorizedHost.CaseSwitch}={NotAuthorizedHost.PrivilegeCase}");

        await Press(View().GetByRole(AriaRole.Link, new() { Name = AppStrings.SeeAllMySessions, Exact = true }));

        await ExpectTheViewOn("settings");
        await Expect(Page).ToHaveURLAsync(new Regex($"sw-section={PageUrls.SettingsSections.Sessions}"));
        await Expect(Section(AppStrings.SessionsTitle)).ToBeVisibleAsync();
    }
}
