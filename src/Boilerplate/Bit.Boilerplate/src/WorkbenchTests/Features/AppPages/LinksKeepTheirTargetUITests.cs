//+:cnd:noEmit
using Boilerplate.Workbench.Components.Pages.AppPages;
//#if (module == "Admin")
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;
//#endif

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>A link of the app that opens another page of the Workbench opens it on what the link names, such as a section or a product.</summary>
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
    //#if (module == "Admin")

    [TestMethod]
    public async Task AddProduct_Should_OpenAnEmptyForm()
    {
        await OpenWorkbench("product-history");

        await Press(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.AddProduct, Exact = true }));

        await ExpectTheViewOn("add-product");
        await Expect(View().GetByPlaceholder(AppStrings.EnterProductName)).ToHaveValueAsync(string.Empty);
    }

    [TestMethod]
    public async Task ShowInActivityLog_Should_ShowOnlyTheProductsRows()
    {
        await OpenWorkbench("product-history");

        // Not the first product, which the page's own switch names.
        var history = View().GetByTitle(AppStrings.AuditHistory, new() { Exact = true }).Nth(1);
        var label = await history.GetAttributeAsync("aria-label");
        var product = SampleCatalog.Products().Single(product => label == string.Format(AppStrings.AuditHistoryOf, product.Name));
        Assert.AreNotEqual(1, product.ShortId);

        await Press(history);
        await Press(View().GetByRole(AriaRole.Link, new() { Name = AppStrings.AuditShowInActivityLog, Exact = true }));

        await ExpectTheViewOn("activity-log");
        await Expect(View().GetByText(string.Format(AppStrings.AuditOnlyItem, product.Name), new() { Exact = true })).ToBeVisibleAsync();
    }
    //#endif
}
