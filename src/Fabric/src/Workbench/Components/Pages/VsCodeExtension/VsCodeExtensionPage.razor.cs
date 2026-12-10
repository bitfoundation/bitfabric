namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension;

/// <summary>
/// bit's view in VS Code's side bar as it is (bitfabric-internal specs/vscode-extension.md): the extension's own page,
/// served by this repository's bit CLI behind the Workbench's stand-in of VS Code (See <see cref="VsCodeStandIn"/>).
/// </summary>
public partial class VsCodeExtensionPage
{
    public const string Key = "vscode-extension";
}
