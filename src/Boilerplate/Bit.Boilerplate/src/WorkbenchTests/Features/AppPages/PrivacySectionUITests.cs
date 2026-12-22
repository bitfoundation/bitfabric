//+:cnd:noEmit
using System.IO.Compression;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The Settings page's Privacy section: the consents, downloading the data, and the way to the account's deletion.</summary>
[TestClass, TestCategory("UITest")]
public class PrivacySectionUITests : SettingsPageTest
{
    private ILocator Privacy => Section(AppStrings.PrivacyTitle);

    //#if (appInsights == true)
    [TestMethod]
    public async Task TheAnalyticsConsent_Should_TurnOnAndStayAfterAReload()
    {
        await OpenSection(AppStrings.PrivacyTitle);

        var consent = Privacy.GetByRole(AriaRole.Switch, new() { Name = AppStrings.ConsentAnalytics, Exact = true });

        await Expect(consent).Not.ToBeCheckedAsync();

        await Press(consent);

        await Expect(consent).ToBeCheckedAsync();

        await ReloadTheViewOnceSaved("Analytics=1");

        await Expect(consent).ToBeCheckedAsync();

        await Press(consent);

        await Expect(consent).Not.ToBeCheckedAsync();
    }
    //#endif

    // On the second user, whose picture no test uploads: an upload is the Workbench's, and the first user's (See
    // ProfileSectionUITests) would bring the picture back into this view after its removal.
    [TestMethod]
    public async Task TheDownload_Should_HoldTheAccountAsThePageLeftIt()
    {
        await OpenSection(AppStrings.PrivacyTitle, "?user=1");

        // As the server's zip: the data, with the profile image beside it.
        using (var archive = await Download())
        using (var data = new StreamReader(archive.GetEntry("data.json")!.Open()))
        {
            Assert.Contains(WorkbenchDemoUsers.All[1].Email, await data.ReadToEndAsync());
            Assert.IsNotNull(archive.Entries.FirstOrDefault(entry => entry.FullName.StartsWith("files/attachments/profile-image", StringComparison.Ordinal)));
        }

        await Press(SectionHeader(AppStrings.ProfileTitle));

        var profile = Section(AppStrings.ProfileTitle);
        var name = $"Name {Guid.NewGuid():N}";

        await profile.GetByRole(AriaRole.Textbox, new() { Name = AppStrings.FullName, Exact = true }).FillAsync(name);
        await Press(profile.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }));

        await Expect(Snack(AppStrings.ProfileUpdatedSuccessfullyMessage)).ToBeVisibleAsync();

        var removePicture = profile.GetByRole(AriaRole.Button, new() { Name = AppStrings.Remove, Exact = true });

        await Press(removePicture);

        await Expect(removePicture).ToHaveCountAsync(0);

        await Press(SectionHeader(AppStrings.PrivacyTitle));

        using (var archive = await Download())
        using (var data = new StreamReader(archive.GetEntry("data.json")!.Open()))
        {
            Assert.Contains(name, await data.ReadToEndAsync());
            Assert.IsNull(archive.Entries.FirstOrDefault(entry => entry.FullName.StartsWith("files/attachments/", StringComparison.Ordinal)));
        }
    }

    private async Task<ZipArchive> Download()
    {
        var download = await Page.RunAndWaitForDownloadAsync(() => Press(Privacy.GetByRole(AriaRole.Button, new() { Name = AppStrings.ExportPersonalDataButton, Exact = true })));

        return ZipFile.OpenRead(await download.PathAsync());
    }

    [TestMethod]
    public async Task TheAccountSettingsLink_Should_OpenTheAccountSection()
    {
        await OpenSection(AppStrings.PrivacyTitle);

        await Press(Privacy.GetByRole(AriaRole.Link, new() { Name = AppStrings.AccountSettingsLink, Exact = true }));

        await Expect(Section(AppStrings.AccountTitle)).ToBeVisibleAsync();
    }
}
