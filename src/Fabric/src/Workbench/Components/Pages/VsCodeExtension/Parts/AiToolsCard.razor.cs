using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The official AI coding extensions for VS Code, with an Install button for the ones not installed yet and, for a vendor
/// whose desktop app documents an address that opens a local folder, a link that opens this folder there. The extension
/// installs one with VS Code's own command; here the button opens its Marketplace page.
/// </summary>
public partial class AiToolsCard
{
    [Parameter, EditorRequired] public AiTool[] Tools { get; set; } = [];

    private IEnumerable<AiTool> Ordered => Tools.OrderByDescending(tool => tool.IsInstalled);

    private static string MarketplaceUrl(AiTool tool) => $"https://marketplace.visualstudio.com/items?itemName={tool.ExtensionId}";
}
