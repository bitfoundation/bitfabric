using Boilerplate.WorkbenchTests.Features.Showcases;

namespace Boilerplate.WorkbenchTests.Features.Chrome;

/// <summary>The app's header in a view and the device's status bar over it.</summary>
[TestClass, TestCategory("UITest")]
public class HeaderUITests : AppViewPageTest
{
    [TestMethod]
    public async Task TheHeader_Should_NameThePageAndTheUserBesideThePictureInAWideView()
    {
        await OpenWorkbench("shifts", "?user=2");

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.ShiftsTitle);
        await Expect(AccountButton(WorkbenchStrings.DemoUserZahra)).ToBeVisibleAsync();

        await OpenWorkbench("theme", "?device=desktop-1536&user=1");

        await Expect(Header.Locator(".menu-displayname")).ToHaveTextAsync(WorkbenchStrings.DemoUserSaleh);
        await Expect(View().Locator(".status-bar")).ToHaveCountAsync(0);
    }

    // A phone's own screen has a status bar of its own, which a phone's frame on a desktop draws instead.
    [TestMethod, OnADesktopAndAPhone]
    public async Task TheStatusBar_Should_ShowInAPhonesFrameAndNotOnARealPhone(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme");

        if (IsPhone)
        {
            await Expect(View().Locator(".status-bar")).ToHaveCountAsync(0);
        }
        else
        {
            await Expect(View().Locator(".status-bar")).ToBeVisibleAsync();
        }
    }
}
