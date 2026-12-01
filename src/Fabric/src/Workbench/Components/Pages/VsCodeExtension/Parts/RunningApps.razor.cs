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

    /// <summary>Where the row opens the app, which its tooltip says, as the row itself has room only for the branch.</summary>
    private string OpenTitle(ExtensionRunningApp app) => T($"Open the app at {new Uri(app.WebUrl).Authority}", $"باز کردن اپ در {new Uri(app.WebUrl).Authority}");
}
