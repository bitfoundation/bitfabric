using Bit.Fabric.Tests.Features.Identity;

namespace Bit.Fabric.Tests.Features.Layout;

[TestClass, TestCategory("UITest"), Retry(2)]
public class ASettingsSectionOpensFromItsAddressTests : AppPageTest
{
    [TestMethod]
    public async Task GoingToTheSectionTheAddressNames_Should_OpenIt_AndThePhonesMenuShouldNot()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await SignInPanelUtils.SignIn(Page, server, TestData.DefaultTestEmail, TestData.DefaultTestPassword, TestData.DefaultTestFullName);
        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}");
        await Page.WaitForBlazorInteractive();

        var profile = Section(AppStrings.ProfileTitle);
        var privacy = Section(AppStrings.PrivacyTitle);
        await Expect(profile).ToHaveAttributeAsync("aria-expanded", "true");

        await OpenPrivacy();
        await AppShellPage.OpenAccountMenu(Page, TestData.DefaultTestFullName);
        await AppShellPage.AccountMenu(Page).Locator(".persona .bit-prs-imc").First.ClickAsync();
        await Expect(profile).ToHaveAttributeAsync("aria-expanded", "true");

        // The assistant's NavigateToPage and a notification come as this message
        await OpenPrivacy();
        await Page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}");
        await Expect(profile).ToHaveAttributeAsync("aria-expanded", "true");

        // The phone's menu adds its steps to the history on the page's own address, and leaves the section open
        await OpenPrivacy();
        await Page.SetViewportSizeAsync(412, 915);
        await AppShellPage.OpenSheet(Page);
        await AppShellPage.SheetCard(Page, AppStrings.AppMenuCompany).ClickAsync();
        await Expect(AppShellPage.Tile(AppShellPage.Sheet(Page), AppStrings.About)).ToBeVisibleAsync();
        await Page.GoBackAsync();
        await Expect(AppShellPage.SheetCard(Page, AppStrings.AppMenuCompanyGives)).ToBeVisibleAsync();
        // The panel gives the browser its step for the next Back a moment after it has answered this one
        await Page.WaitForTimeoutAsync(1_000);
        await Page.GoBackAsync();
        await Expect(AppShellPage.Sheet(Page)).ToHaveCountAsync(0);
        await Page.WaitForTimeoutAsync(1_000);
        await Expect(privacy).ToHaveAttributeAsync("aria-expanded", "true");

        ILocator Section(string title) => Page.Locator("[aria-expanded]").Filter(new() { Has = Page.GetByText(title, new() { Exact = true }) }).First;

        async Task OpenPrivacy()
        {
            await privacy.ClickAsync();
            await Expect(privacy).ToHaveAttributeAsync("aria-expanded", "true");
            await Expect(profile).ToHaveAttributeAsync("aria-expanded", "false");
        }
    }
}
