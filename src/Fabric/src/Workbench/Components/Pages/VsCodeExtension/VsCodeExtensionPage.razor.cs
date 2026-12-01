namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension;

/// <summary>
/// bit's VS Code extension, designed here before it is written (bitfabric-internal specs/vscode-extension.md): its view in
/// VS Code's sidebar, a webview built from bit BlazorUI on the theme's tokens, which the extension maps to VS Code's own
/// colors. Two layouts: one column of panes, or three tabs. Its data loads in ExtensionPageBase.
/// </summary>
public partial class VsCodeExtensionPage
{
    public const string Key = "vscode-extension";
    public const string PanesKey = "panes";
    public const string TabsKey = "tabs";

    private string Direction => WorkbenchPageCatalog.Find(Key)?.ResolveVariant(Scenario)?.Key ?? PanesKey;
}
