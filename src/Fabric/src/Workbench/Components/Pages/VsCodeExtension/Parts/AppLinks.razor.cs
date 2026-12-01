using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The addresses of the app running from this repository: the web app, its public link for phones and teammates, the
/// Aspire dashboard and the inbox of the app's emails. The extension reads them from the AppHost through Aspire's own
/// agent MCP server (aspire agent mcp).
/// </summary>
public partial class AppLinks
{
    [Parameter, EditorRequired] public ExtensionAppLink[] Links { get; set; } = [];

    private static string Host(string url) => new Uri(url).Authority;
}
