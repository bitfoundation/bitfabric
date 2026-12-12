namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.Sections;

/// <summary>The Utilities category: code blocks, elements, embeds, icons, images, labels, links, long presses, media queries, overlays, pull to refresh, separators, sticky parts, swipes and text.</summary>
public partial class UtilitiesSection
{
    /// <summary>The demo people whose avatars the circular images show, by their name's resource key.</summary>
    private static readonly string[] imagePeople = [nameof(WorkbenchStrings.DemoUserSaleh), nameof(WorkbenchStrings.DemoUserZahra), nameof(WorkbenchStrings.DemoUserYas)];

    /// <summary>OpenStreetMap's embeddable map around the Amsterdam store, with a marker on it.</summary>
    private static readonly string storeMapUrl = string.Create(CultureInfo.InvariantCulture,
        $"https://www.openstreetmap.org/export/embed.html?bbox={ExtrasSamples.Stores[0].Longitude - 0.01}%2C{ExtrasSamples.Stores[0].Latitude - 0.005}%2C{ExtrasSamples.Stores[0].Longitude + 0.01}%2C{ExtrasSamples.Stores[0].Latitude + 0.005}&layer=mapnik&marker={ExtrasSamples.Stores[0].Latitude}%2C{ExtrasSamples.Stores[0].Longitude}");

    private static readonly string orderJson = """
        {
          "order": "PO-1042",
          "items": [
            { "product": "Butter croissant", "quantity": 2 },
            { "product": "Flat white", "quantity": 1 }
          ],
          "total": 10.00
        }
        """;

    private string[] orders = [];

    /// <summary>The resource key that says which way the last swipe in the swipe box went; the hint to swipe before the first.</summary>
    private string swipeKey = nameof(WorkbenchStrings.ThemeUtilitiesSwipeOrDragHere);

    private string pressKey = nameof(WorkbenchStrings.ThemeUtilitiesPressAndHoldHere);

    private string PressLabel => Localizer[nameof(WorkbenchStrings.ThemeUtilitiesPressAndHoldTheBox)];

    private string NameLabel => Localizer[nameof(WorkbenchStrings.ThemeName)];

    private string StoreMapTitle => Localizer[nameof(WorkbenchStrings.ThemeUtilitiesMapOf), Localizer[ExtrasSamples.Stores[0].NameKey]];

    protected override void OnInitialized()
    {
        orders = [.. Enumerable.Range(1, 8).Select(index => $"PO-{1040 + index} · {Localizer[nameof(WorkbenchStrings.ThemeListsBreakfastBox)]} × {index % 3 + 1}")];
    }

    /// <summary>Stands in for a reload, which the pull waits for.</summary>
    private Task Refresh() => Task.Delay(800, CurrentCancellationToken);

    // The swipe trap reports one of the four physical directions.
    private void OnSwiped(BitSwipeTrapTriggerArgs args) => swipeKey = args.Direction switch
    {
        BitPlacement.Top => nameof(WorkbenchStrings.ThemeUtilitiesSwipedUp),
        BitPlacement.Bottom => nameof(WorkbenchStrings.ThemeUtilitiesSwipedDown),
        BitPlacement.Left => nameof(WorkbenchStrings.ThemeUtilitiesSwipedLeft),
        _ => nameof(WorkbenchStrings.ThemeUtilitiesSwipedRight)
    };

    private void OnHeld() => pressKey = nameof(WorkbenchStrings.ThemeUtilitiesPressedAndHeld);
}
