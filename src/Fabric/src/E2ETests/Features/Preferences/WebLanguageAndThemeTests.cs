namespace Bit.Fabric.E2ETests.Features.Preferences;

[TestClass, TestCategory(TestCategories.Web), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class WebLanguageAndThemeTests : LanguageAndThemeTestsBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();

    /// <summary>A new visit from the site's address, which names no language: the one picked outranks the browser's.</summary>
    protected override async Task<IPage> Reopen(IPage page)
    {
        await page.GotoAsync(TestSite.WebApp.ToString());

        return page;
    }
}
