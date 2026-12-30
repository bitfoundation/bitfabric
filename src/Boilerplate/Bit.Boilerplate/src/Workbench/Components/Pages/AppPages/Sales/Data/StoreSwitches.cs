//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.AppPages.Sales.Data;

/// <summary>What a view of the store's home page and of its product page can pick, beyond the data states every page has.</summary>
public static class StoreSwitches
{
    /// <summary>How many of the sample products the store holds; all of them unless it's a number.</summary>
    public const string Amount = "amount";

    public const string Texts = "texts";
    public const string LongTexts = "long";
    //#if (signalR == true)

    /// <summary>Whether the store's owner left the AI chat on (See PreviewPage, which turns it off for the whole view).</summary>
    public const string Assistant = "assistant";
    public const string NoAssistant = "off";
    //#endif

    public static WorkbenchPageSwitch[] Home =>
    [
        // The page reads its search from its address, as a link to it does.
        new("search", nameof(WorkbenchStrings.StoreSwitchSearch),
        [
            new("none", nameof(WorkbenchStrings.StoreSearchNone)),
            new("found", nameof(WorkbenchStrings.StoreSearchFound)) { Query = Search("lamp") },
            new("nothing", nameof(WorkbenchStrings.StoreSearchNothing)) { Query = Search("zebra") }
        ]),
        new(Amount, nameof(WorkbenchStrings.SampleRowsSwitchAmount),
        [
            new("all", nameof(WorkbenchStrings.StoreAmountAll)),
            new("1", nameof(WorkbenchStrings.StoreAmountOne)),
            new("2", nameof(WorkbenchStrings.StoreAmountTwo)),
            new("3", nameof(WorkbenchStrings.StoreAmountThree)),
            new("4", nameof(WorkbenchStrings.StoreAmountFour))
        ]),
        .. Both
    ];

    public static WorkbenchPageSwitch[] Product =>
    [
        new("product", nameof(WorkbenchStrings.AppProductTitle),
        [
            new("usual", nameof(WorkbenchStrings.StoreUsual)),
            new("few-left", nameof(WorkbenchStrings.StoreProductFewLeft)) { RouteValues = Number(3) },
            new("sold-out", nameof(WorkbenchStrings.StoreProductSoldOut)) { RouteValues = Number(12) },
            new("plain", nameof(WorkbenchStrings.StoreProductPlain)) { RouteValues = Number(11) }
        ]) { ReadValue = value => int.TryParse(value, CultureInfo.InvariantCulture, out var number) ? Number(number) : null },
        .. Both
    ];

    private static WorkbenchPageSwitch[] Both =>
    [
        new(Texts, nameof(WorkbenchStrings.StoreSwitchTexts),
        [
            new("usual", nameof(WorkbenchStrings.StoreUsual)),
            new(LongTexts, nameof(WorkbenchStrings.StoreTextsLong))
        ]),
        //#if (signalR == true)
        new(Assistant, nameof(WorkbenchStrings.AssistantTitle),
        [
            new("on", nameof(WorkbenchStrings.StoreAssistantOn)),
            new(NoAssistant, nameof(WorkbenchStrings.StoreAssistantOff))
        ])
        //#endif
    ];

    private static Dictionary<string, string?> Search(string text) => new() { [Boilerplate.Client.Core.Components.Pages.Home.HomePage.SearchQueryKey] = text };

    /// <summary>A product of SampleCatalog, by its number there.</summary>
    /// <summary>The product a link to its page names, by its number.</summary>
    public static WorkbenchScenario ReadProductAddress(WorkbenchScenario scenario, Uri address)
        => scenario.WithSwitch("product", address.Segments.Select(segment => segment.Trim('/')).FirstOrDefault(segment => int.TryParse(segment, CultureInfo.InvariantCulture, out _)));

    private static Dictionary<string, object?> Number(int number) => new() { [nameof(Boilerplate.Client.Core.Components.Pages.ProductPage.Id)] = number };
}
