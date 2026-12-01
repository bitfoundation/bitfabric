using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The notice of a newer bit Boilerplate, read from bit Fabric's docs MCP server's release notes tool and compared with the
/// version bit.json records. It hands the user the prompt their AI upgrades the project with (the template-diff skill).
/// </summary>
public partial class UpdateNotice
{
    [Parameter, EditorRequired] public ExtensionRelease Release { get; set; } = default!;

    [Parameter, EditorRequired] public string CurrentVersion { get; set; } = default!;

    private string UpgradePrompt => T($"Upgrade this project to bit Boilerplate {Release.Version}, keeping our own changes.",
                                      $"این پروژه را به bit Boilerplate {Release.Version} ببر و تغییرات خودمان را نگه دار.");
}
