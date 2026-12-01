using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The official AI coding extensions for VS Code, the installed ones first and the first three until the user asks for the
/// rest, with an Install button for the ones not installed yet and, for a vendor
/// whose desktop app documents an address that opens a local folder, a link that opens this folder there. The extension
/// installs one with VS Code's own command; here the button opens its Marketplace page.
/// </summary>
public partial class AiToolsCard
{
    [Parameter, EditorRequired] public AiTool[] Tools { get; set; } = [];

    /// <summary>How many show until the user asks for the rest.</summary>
    private const int FirstCount = 3;

    private IEnumerable<AiTool> Ordered => Tools.OrderByDescending(tool => tool.IsInstalled);

    private IEnumerable<AiTool> Shown => Store.IsToolsOpen ? Ordered : Ordered.Take(FirstCount);

    private int MoreCount => Math.Max(0, Tools.Length - FirstCount);

    private string ToggleText => Store.IsToolsOpen ? T("Show fewer", "نمایش کمتر") : T($"Show {MoreCount} more", $"نمایش {N(MoreCount)} مورد دیگر");

    private static string MarketplaceUrl(AiTool tool) => $"https://marketplace.visualstudio.com/items?itemName={tool.ExtensionId}";
}
