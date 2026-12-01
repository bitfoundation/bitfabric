namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension;

/// <summary>
/// bit's tab in VS Code's editor area (bitfabric-internal specs/vscode-extension.md, "The bit tab"): a webview panel that
/// opens beside the code, the wide counterpart of the sidebar, with the prompts, the running apps, the boards, the
/// Workbenches' pages, what's new in bit and the settings. Its data loads in ExtensionPageBase, as the sidebar's does.
/// </summary>
public partial class VsCodeHomePage
{
    public const string Key = "vscode-home";
}
