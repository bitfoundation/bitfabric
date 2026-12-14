namespace Boilerplate.Client.Core.Components.Layout;

/// <summary>
/// The reconnect state of a Blazor Server circuit, and the error that ended one, shown in a corner without blocking the page. Server.Web's and the
/// Workbench's host pages render it; the WebAssembly and native hosts have no circuit to lose, and a page of Server.Web that starts on WebAssembly takes away its ids, so Blazor no longer finds
/// it (See Client.Web's Program.cs).
/// </summary>
public partial class AppReconnectIndicator
{
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;
}
