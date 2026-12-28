//+:cnd:noEmit
using Boilerplate.WorkbenchTests.Features.Chrome;
using Boilerplate.Workbench.Components.Pages.AppPages.Sales.Data;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The store's home page and its product page in the cases their switches pick, which a link opens.</summary>
[TestClass, TestCategory("UITest")]
public class StorePagesUITests : AppViewPageTest
{
    private ILocator Cards => View().Locator("article");

    /// <summary>What the list says in place of its products. The featured products above it have words of their own.</summary>
    private ILocator ListState => View().Locator(".grid .state");

    private Task Open(string page, string pageSwitch, string option, string more = "") => OpenWorkbench(page, $"?{WorkbenchScenario.SwitchQueryPrefix}{pageSwitch}={option}{more}");

    [TestMethod]
    public async Task ASearch_Should_ShowWhatItFindsOrThatItFindsNothing()
    {
        await Open("home", "search", "found");

        await Expect(View().GetByText(string.Format(CultureInfo.CurrentCulture, AppStrings.StoreSearchResults, "lamp"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Cards).ToHaveCountAsync(2);

        await Open("home", "search", "nothing");

        await Expect(ListState).ToContainTextAsync(string.Format(CultureInfo.CurrentCulture, AppStrings.StoreNoSearchResults, "zebra"));
        await Expect(Cards).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AListThatFailedToLoad_Should_OfferToTryAgainUnderTheFeaturedProducts()
    {
        await OpenWorkbench("home", "?data=error");

        await Expect(ListState).ToContainTextAsync(AppStrings.ProductsCouldNotBeLoaded);

        await Press(ListState.GetByRole(AriaRole.Button, new() { Name = AppStrings.TryAgain, Exact = true }));

        await Expect(Cards.First).ToBeVisibleAsync();
    }

    [TestMethod]
    [DataRow("few-left", nameof(AppStrings.ProductOnlyFewLeft))]
    [DataRow("sold-out", nameof(AppStrings.ProductOutOfStock))]
    [DataRow("plain", nameof(AppStrings.ProductInStock))]
    public async Task ThePickedProduct_Should_OpenOnItsPage(string product, string stockText)
    {
        await Open("product", "product", product);

        await Expect(View().GetByText(string.Format(CultureInfo.CurrentCulture, AppStrings.ResourceManager.GetString(stockText)!, 3), new() { Exact = true }).First).ToBeVisibleAsync();
    }
    //#if (signalR == true)

    [TestMethod]
    [DataRow("home")]
    [DataRow("product")]
    public async Task AStoreWithoutTheAssistant_Should_NotOfferIt(string page)
    {
        var chat = View().GetByRole(AriaRole.Button, new() { NameRegex = new Regex("Ava|chat", RegexOptions.IgnoreCase) });

        await OpenWorkbench(page);

        await Expect(chat.First).ToBeVisibleAsync();

        await Open(page, StoreSwitches.Assistant, StoreSwitches.NoAssistant);

        await Expect(View().Locator("h1, h2").First).ToBeVisibleAsync();
        await Expect(chat).ToHaveCountAsync(0);
    }
    //#endif
}
