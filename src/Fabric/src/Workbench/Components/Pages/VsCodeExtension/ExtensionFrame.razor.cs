namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension;

/// <summary>
/// Frames one of the extension's two pages, <c>side</c> for its view in VS Code's side bar or <c>home</c> for the bit tab,
/// from the bit that <see cref="VsCodeStandIn"/> runs for this view's language, theme and switches. A view in the System
/// theme gets the theme the browser applied.
/// </summary>
public partial class ExtensionFrame
{
    [AutoInject] private BitThemeManager bitThemeManager = default!;

    [Parameter, EditorRequired] public string Path { get; set; } = default!;

    private string? address;
    private string? error;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            await Load();
        }
    }

    private async Task Load()
    {
        address = null;
        error = null;
        StateHasChanged();

        var isDark = Scenario.Theme switch
        {
            WorkbenchThemeMode.Dark => true,
            WorkbenchThemeMode.Light => false,
            _ => (await bitThemeManager.GetCurrentThemeAsync())?.Contains("dark", StringComparison.OrdinalIgnoreCase) is not false
        };

        var origin = new Uri(NavigationManager.BaseUri).GetLeftPart(UriPartial.Authority);
        var language = CultureInfo.CurrentUICulture.Name;
        var view = new VsCodeView(language, isDark, Scenario.GetSwitch(VsCodeStandIn.AisSwitch) ?? VsCodeStandIn.AisInstalled,
                                  Scenario.GetSwitch(VsCodeStandIn.WorkbenchSwitch) ?? VsCodeStandIn.WorkbenchRunning,
                                  Scenario.GetSwitch(VsCodeStandIn.LicenseSwitch) ?? VsCodeStandIn.LicenseSilent, origin);

        try
        {
            address = await VsCodeStandIn.PagesAsync(view, CurrentCancellationToken);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            error = exp.Message;
        }
        catch (OperationCanceledException)
        {
            return;
        }

        StateHasChanged();
    }
}
