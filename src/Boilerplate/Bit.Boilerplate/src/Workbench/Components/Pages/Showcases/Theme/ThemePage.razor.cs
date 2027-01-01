//+:cnd:noEmit
using Boilerplate.Client.Core.Components.Layout;

namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme;

/// <summary>
/// The Theme and components page: every token family of the theme with the value it has in the view, the overlays, then
/// every bit component in its states, grouped the way the bit BlazorUI demo groups them, one tab at a time.
/// Scripts/states.ts draws hover, focus and pressed; the Section switch picks the tab the page opens on, the Density
/// switch tries the library's density overlays, and the overlay switch opens one overlay. A link's component switch,
/// which no tool shows, brings that component's block into sight.
/// </summary>
public partial class ThemePage
{
    /// <summary>The id of the page's root, inside the density overlay, where the token values are read.</summary>
    private const string ScopeId = "wb-theme";

    /// <summary>The tab the page opens on when the Section switch names none.</summary>
    public const string DefaultSection = "colors";

    public const string SectionSwitch = "section";

    /// <summary>The component whose block the page brings into sight, by its name in lowercase, such as bitbutton.</summary>
    public const string ComponentSwitch = "component";

    public const string OverlaySwitch = "overlay";

    /// <summary>The app's snack bars, which stay on the screen in this view.</summary>
    public const string SnackBarOverlay = "snackbar";

    /// <summary>The app's message to someone on a version it no longer supports.</summary>
    public const string UpdateOverlay = "update";

    /// <summary>The app's card while a Blazor Server page connects again, once the counted tries are over, and after an error ended its circuit.</summary>
    public const string ReconnectingOverlay = "reconnecting", UnreachableOverlay = "unreachable", CircuitErrorOverlay = "circuit-error";

    // Each token's value in the view, read in the browser after the first render and when the view's theme or accent changes.
    private Dictionary<string, string> values = [];
    private BitTheme? densityTheme;
    private string? selectedSection;
    // The component to bring into sight after the next render.
    private string? componentToShow;
    // The theme and accent the token values were read for.
    private (WorkbenchThemeMode Theme, string? Accent) readLook;
    // The overlays that open over any tab; the overlay page switch opens one after the first render.
    private bool isDialogOpen;
    private bool isModalOpen;
    private bool isPanelOpen;
    // The design system's defaults for the AI components, which the app's chat sets on itself (See AppAiChat).
    private IBitComponentParams[] aiChatParameters = [];

    [AutoInject] private PubSubService pubSubService = default!;
    [AutoInject] private BitSnackBarService snackBarService = default!;
    [AutoInject] private BitMessageBoxService messageBoxService = default!;
    [AutoInject] private BitAccentColorService accentColorService = default!;

    private string SampleText => Localizer[nameof(WorkbenchStrings.ThemeSampleText)];

    private string NameLabel => Localizer[nameof(WorkbenchStrings.ThemeName)];

    private string NamePlaceholder => Localizer[nameof(WorkbenchStrings.ThemeNamePlaceholder)];

    /// <summary>Whether the overlay opens in place, on the Overlays tab, rather than over any tab.</summary>
    private bool IsOverlayInPlace => Overlay is "dropdown" or "date" or "menu" or "callout";

    /// <summary>The overlay the overlay switch opens, or null.</summary>
    private string? Overlay => Scenario.GetSwitch(OverlaySwitch) is { } overlay and not "none" ? overlay : null;

    protected override void OnInitialized()
    {
        densityTheme = Scenario.GetSwitch("density") switch
        {
            "compact" => BitThemeDensityPresets.CreateCompactOverlay(),
            "spacious" => BitThemeDensityPresets.CreateSpaciousOverlay(),
            _ => null
        };

        // The overlays that open in place need their tab; the dialog, the modal, the panel and the snack bars open over any tab.
        selectedSection = IsOverlayInPlace ? "overlays" : Scenario.GetSwitch(SectionSwitch) ?? DefaultSection;
        componentToShow = Scenario.GetSwitch(ComponentSwitch);

        readLook = (Scenario.Theme, Scenario.Accent);

        //#if (signalR == true)
        aiChatParameters = [.. CurrentDesignSystem.CreateAiChatParameters()];
        //#endif

        // A theme or accent the view switches to in place changes the token values.
        ScenarioState.Changed += OnScenarioChanged;
        accentColorService.AccentChanged += OnAccentChanged;
    }

    /// <summary>Forces the marked states after each render; the first also reads the tokens and opens the switch's overlay.</summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            await JSRuntime.InvokeVoidAsync("workbench.forceStates");

            if (componentToShow is { } component)
            {
                componentToShow = null;
                await JSRuntime.InvokeVoidAsync("workbench.scrollToComponent", component);
            }

            if (firstRender is false)
                return;

            values = await ReadTokens();

            switch (Overlay)
            {
                case "dialog":
                    isDialogOpen = true;
                    break;
                case "modal":
                    isModalOpen = true;
                    break;
                case "panel":
                    isPanelOpen = true;
                    break;
                case SnackBarOverlay:
                    await ShowSnackBars();
                    break;
                case "message-box":
                    // The app's own for an error a page doesn't handle (See ClientExceptionHandlerBase).
                    _ = messageBoxService.Show(AppLocalizer[nameof(AppStrings.Error)], AppLocalizer[nameof(AppStrings.UnknownException)]);
                    break;
                case ReconnectingOverlay or UnreachableOverlay or CircuitErrorOverlay:
                    await JSRuntime.InvokeVoidAsync("workbench.showConnectionCard", Overlay);
                    break;
                case UpdateOverlay:
                    pubSubService.Publish(ClientAppMessages.FORCE_UPDATE, persistent: true);
                    break;
                case WorkbenchStatusPageService.Outage or WorkbenchStatusPageService.Maintenance:
                    // The app asks its status page a few seconds after it opens, which the view isn't ready before.
                    _ = ScenarioState.Hold(StatusPageNotice.FirstCheckDelay + TimeSpan.FromSeconds(1), CurrentCancellationToken);
                    break;
            }

            StateHasChanged();
        }
        catch (Exception exception) when (exception is JSDisconnectedException or OperationCanceledException)
        {
            // The view went away while the browser was being asked.
        }
    }

    /// <summary>Each token's value in the view, read in the browser inside the page's root, where the density overlay applies.</summary>
    private ValueTask<Dictionary<string, string>> ReadTokens() =>
        JSRuntime.InvokeAsync<Dictionary<string, string>>("workbench.readTokenValues", ThemeTokens.Requests, ScopeId);

    /// <summary>
    /// Writes the tab picked into the view's address, so a reload, a link or a comment opens on it; an overlay of the
    /// Overlays tab, which would open that tab instead, goes out of it.
    /// </summary>
    private Task ReportSection()
    {
        var scenario = Scenario.WithSwitch(SectionSwitch, selectedSection is DefaultSection ? null : selectedSection).WithSwitch(ComponentSwitch, null);

        return ReportScenario(IsOverlayInPlace ? scenario.WithSwitch(OverlaySwitch, null) : scenario);
    }

    /// <summary>
    /// Opens the tab a part of the page switched the view to, with its component in sight, and reads the token values again
    /// when the view's theme or accent changed, not when only the tab did.
    /// </summary>
    private void OnScenarioChanged()
    {
        var section = Scenario.GetSwitch(SectionSwitch) ?? DefaultSection;

        if (section != selectedSection && Scenario.GetSwitch(ComponentSwitch) is { } component)
        {
            selectedSection = section;
            componentToShow = component;
            _ = InvokeAsync(StateHasChanged);
        }

        var look = (Scenario.Theme, Scenario.Accent);

        if (look == readLook)
            return;

        readLook = look;

        _ = InvokeAsync(RefreshTokens);
    }

    private void OnAccentChanged(object? sender, EventArgs e) => _ = InvokeAsync(RefreshTokens);

    /// <summary>Reads the token values again and shows them.</summary>
    private async Task RefreshTokens()
    {
        try
        {
            values = await ReadTokens();
            StateHasChanged();
        }
        catch (Exception exception) when (exception is JSDisconnectedException or OperationCanceledException)
        {
            // The view went away while the browser was being asked.
        }
    }

    /// <summary>Shows a success, a warning and an error snack bar.</summary>
    private async Task ShowSnackBars()
    {
        // The switch's stay until they are dismissed, so a screenshot has them.
        TimeSpan? time = Overlay is SnackBarOverlay ? TimeSpan.Zero : null;

        await snackBarService.Success(Localizer[nameof(WorkbenchStrings.ThemeSuccess)], Localizer[nameof(WorkbenchStrings.ThemeMessage), BitColor.Success], autoDismissTime: time);
        await snackBarService.Warning(Localizer[nameof(WorkbenchStrings.ThemeWarning)], Localizer[nameof(WorkbenchStrings.ThemeMessage), BitColor.Warning], autoDismissTime: time);
        await snackBarService.Error(Localizer[nameof(WorkbenchStrings.ThemeError)], Localizer[nameof(WorkbenchStrings.ThemeMessage), BitColor.Error], autoDismissTime: time);
    }

    protected override void Dispose(bool disposing)
    {
        ScenarioState.Changed -= OnScenarioChanged;
        accentColorService.AccentChanged -= OnAccentChanged;

        base.Dispose(disposing);
    }
}
