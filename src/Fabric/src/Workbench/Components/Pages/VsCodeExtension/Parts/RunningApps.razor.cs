using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The apps running from this repository's working trees, one per worktree that runs one, as the extension reads them
/// from each AppHost through Aspire's own agent MCP server (aspire agent mcp). Each opens the app, and its public link, its
/// Aspire dashboard and its emails' inbox are icon buttons that widen to their name on hover or keyboard focus.
/// </summary>
public partial class RunningApps
{
    [Parameter, EditorRequired] public ExtensionRunningApp[] Apps { get; set; } = [];

    private IEnumerable<(string Url, string Icon, string Label)> ToolsOf(ExtensionRunningApp app) =>
    [
        (app.TunnelUrl, BitIconName.Share, T("Public link", "لینک عمومی")),
        (app.DashboardUrl, BitIconName.Diagnostic, T("Aspire dashboard", "داشبورد Aspire")),
        (app.MailUrl, BitIconName.Mail, T("Emails", "ایمیل‌ها"))
    ];

    private static string Host(string url) => new Uri(url).Authority;
}
