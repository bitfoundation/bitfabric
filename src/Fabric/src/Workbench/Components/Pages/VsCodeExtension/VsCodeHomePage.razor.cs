namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension;

/// <summary>
/// bit's tab in VS Code's editor area as it is (bitfabric-internal specs/vscode-extension.md, "The bit tab"): the
/// extension's own page, served by this repository's bit CLI behind the Workbench's stand-in of VS Code (See
/// <see cref="VsCodeStandIn"/>).
/// </summary>
public partial class VsCodeHomePage
{
    public const string Key = "vscode-home";
}
