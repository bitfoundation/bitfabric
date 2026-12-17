namespace Boilerplate.Client.Core.Components.Layout;

/// <summary>
/// The reconnect state of a Blazor Server circuit, and the error that ended one, shown in a corner without blocking the page. Server.Web's and the
/// Workbench's host pages render it; the WebAssembly and native hosts have no circuit to lose, and a page of Server.Web that starts on WebAssembly keeps
/// it hidden (See Client.Web's Program.cs).
/// </summary>
public partial class AppReconnectIndicator
{
    /// <summary>
    /// Set in session storage by the error card's Reload (See Scripts/reconnect.ts), so App.razor's start of Blazor Auto leaves the
    /// WebAssembly app's hash in place for that one load, on a device kept on Blazor Server too, and Auto starts it on WebAssembly.
    /// </summary>
    public const string StartOnWebAssemblyKey = "start-on-webassembly";

    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;
}
