namespace Boilerplate.Workbench.Components.Layout;

/// <summary>
/// The reconnect state of the Workbench's Blazor Server circuit, shown in a corner without blocking the page. The host
/// page (App.razor) renders it, for the shell and for every preview.
/// </summary>
public partial class ReconnectIndicator
{
    [AutoInject] private IStringLocalizer<WorkbenchStrings> localizer = default!;
}
