using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The header of the app's sign-in and sign-up pages in a view: its way home and its language picker move the view as they move the app.</summary>
[TestClass, TestCategory("UITest")]
public class IdentityHeaderUITests : AppViewPageTest
{
    [TestMethod, EverySurface]
    public async Task BackToHome_Should_OpenTheHomePageInTheView(WorkbenchSurface surface)
    {
        await OpenWorkbench("sign-in");

        await Press(View().GetByRole(AriaRole.Link, new() { Name = AppStrings.BackToHome }));

        await ExpectTheViewOn("home");
    }

    [TestMethod, EverySurface]
    [TestCategory("Localization")]
    public async Task TheLanguagePicker_Should_TranslateTheView(WorkbenchSurface surface)
    {
        await OpenWorkbench("sign-in");

        await Press(View().GetByRole(AriaRole.Combobox, new() { Name = AppStrings.SelectLanguage, Exact = true }));
        await Press(View().GetByRole(AriaRole.Option).Filter(new() { HasText = "فارسی" }));

        await Expect(Page).ToHaveURLAsync(new Regex("culture=fa-IR"));
        await WaitForViews();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("lang", "fa-IR");
        await Expect(View().Locator("html")).ToHaveAttributeAsync("dir", "rtl");
    }
}
