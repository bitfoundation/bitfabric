namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.Sections;

/// <summary>
/// The Surfaces category: accordions, cards, collapses, panes, splitters and tooltips in their states, and the dialog,
/// modals and panels that open from their buttons, from markup and from the services.
/// </summary>
public partial class SurfacesSection
{
    private bool isCollapseOpen;
    private bool isDialogOpen;
    private bool isModalOpen;
    private bool isPanelOpen;
    private (string Day, string Hours)[] openingHours = [];

    [AutoInject] private BitModalService modalService = default!;

    [AutoInject] private BitPanelService panelService = default!;

    private string SampleText => Localizer[nameof(WorkbenchStrings.ThemeSampleText)];

    private string ProfileTitle => AppLocalizer[nameof(AppStrings.ProfileTitle)];

    protected override void OnInitialized()
    {
        // The week from Monday, in the view's language.
        var culture = CultureInfo.CurrentUICulture;
        var monday = new DateTime(2026, 5, 18);

        openingHours = [.. Enumerable.Range(0, 7).Select(day => (culture.DateTimeFormat.GetDayName(monday.AddDays(day).DayOfWeek), day < 5 ? "07:00 – 18:00" : day == 5 ? "08:00 – 16:00" : (string)Localizer[nameof(WorkbenchStrings.ThemeAiClosed)]))];
    }

    /// <summary>Opens a modal from code, the way the app's services do.</summary>
    private async Task ShowModalFromService()
    {
        BitModalReference? modalReference = null;

        Dictionary<string, object> parameters = new()
        {
            { nameof(ThemeModalContent.OnClose), (Action)(() => modalReference?.Close()) }
        };

        modalReference = await modalService.Show<ThemeModalContent>(parameters);
    }

    /// <summary>Opens a side panel from code, with the same content as the modal's.</summary>
    private async Task ShowPanelFromService()
    {
        string heading = Localizer[nameof(WorkbenchStrings.ThemeOpenedByBitPanelService)];

        await panelService.Show<ThemeModalContent>(panel => new()
        {
            { nameof(ThemeModalContent.Heading), heading },
            { nameof(ThemeModalContent.Text), (string)Localizer[nameof(WorkbenchStrings.ThemeAnyComponentCanBeShownInAPanel)] },
            { nameof(ThemeModalContent.OnClose), (Action)(() => _ = panel.Close()) }
        }, new BitPanelParameters { AriaLabel = heading });
    }
}
