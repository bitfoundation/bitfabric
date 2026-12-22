//+:cnd:noEmit
namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The app's Settings page in the Workbench as a whole: each section opens in the view, and the Section switch opens it again after a reload.</summary>
[TestClass, TestCategory("UITest")]
public class SettingsUITests : SettingsPageTest
{
    private static IEnumerable<string> SectionTitles =>
    [
        AppStrings.ProfileTitle,
        AppStrings.AccountTitle,
        AppStrings.TfaTitle,
        AppStrings.SessionsTitle,
        AppStrings.AuditActivityTitle,
        AppStrings.PrivacyTitle,
        //#if (ads == true)
        AppStrings.UpgradeTitle,
        //#endif
    ];

    [TestMethod]
    public async Task EverySection_Should_OpenInTheView()
    {
        await OpenWorkbench("settings");

        await Expect(Section(AppStrings.ProfileTitle)).ToBeVisibleAsync();

        foreach (var title in SectionTitles.Skip(1))
        {
            await Press(SectionHeader(title));

            await Expect(Section(title)).ToBeVisibleAsync();
        }
    }

    [TestMethod]
    public async Task TheSectionSwitch_Should_OpenThePageOnItsSectionAgainAfterAReload()
    {
        await OpenSection(AppStrings.SessionsTitle);

        await ReloadTheView();

        await Expect(Section(AppStrings.SessionsTitle)).ToBeVisibleAsync();
        await Expect(Section(AppStrings.ProfileTitle)).Not.ToBeVisibleAsync();
    }
}
