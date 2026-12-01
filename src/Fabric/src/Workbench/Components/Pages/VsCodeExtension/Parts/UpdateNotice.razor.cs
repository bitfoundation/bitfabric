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

    /// <summary>On the bit tab: a card of its own, with room around it.</summary>
    [Parameter] public bool Wide { get; set; }

    /// <summary>A newer release than the project's; false for the project's own, which the bit tab shows when none is out.</summary>
    [Parameter] public bool IsNewer { get; set; } = true;

    private string Title => IsNewer ? T($"bit {Release.Version} is out", $"bit {Release.Version} منتشر شد")
                                    : T($"What's new in bit {Release.Version}", $"تازه‌های bit {Release.Version}");

    private string Lead => IsNewer ? T($"This project is on {CurrentVersion}. What's new:", $"این پروژه روی {CurrentVersion} است. چه چیزهایی تازه است:")
                                   : T("This project is on the newest bit. What it brought:", "این پروژه روی جدیدترین bit است. چه چیزهایی آورد:");

    private string UpgradePrompt => T($"Upgrade this project to bit Boilerplate {Release.Version}, keeping our own changes.",
                                      $"این پروژه را به bit Boilerplate {Release.Version} ببر و تغییرات خودمان را نگه دار.");
}
