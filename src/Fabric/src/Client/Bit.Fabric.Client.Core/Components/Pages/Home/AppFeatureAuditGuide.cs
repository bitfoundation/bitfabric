namespace Bit.Fabric.Client.Core.Components.Pages.Home;

/// <summary>
/// Feature Audit, the skill bitfabric.co/feature-audit introduces: where its files are in bitfabric's public repository
/// (<c>skills/feature-audit</c>), the folders each kind of agent reads skills from and the lines that put the files there.
/// </summary>
public static class AppFeatureAuditGuide
{
    public const string RepositoryUrl = "https://github.com/bitfoundation/bitfabric/tree/main/skills/feature-audit";

    public const string RawUrl = "https://raw.githubusercontent.com/bitfoundation/bitfabric/main/skills/feature-audit";

    /// <summary>The address the page's QR code holds: Production's, whichever host shows the page, so it opens on any phone.</summary>
    public const string QrAddress = "bitfabric.co/feature-audit";

    public const string QrImage = "_content/Bit.Fabric.Client.Core/images/feature-audit-qr.svg";

    /// <summary>What a link to the page shows where it is shared: the skill and its slogan, with a few rows of a report.</summary>
    public const string ShareCard = "images/og/feature-audit.png?v=1";

    /// <summary>The skill's files, the ones an agent needs to run it.</summary>
    public static readonly string[] Files = ["SKILL.md", "FEATURES.md", "REPORT-TEMPLATE.html"];

    /// <summary>Claude Code reads a project's skills from .claude/skills.</summary>
    public const string ClaudeCodeFolder = ".claude/skills/feature-audit";

    /// <summary>Codex, GitHub Copilot, Cursor, Gemini CLI, Antigravity, Junie and Devin read them from .agents/skills (See the /for pages).</summary>
    public const string AgentsFolder = ".agents/skills/feature-audit";

    public const string RunLine = "run feature-audit";

    /// <summary>The sentence that has an agent install the skill, in English in every language, as the skill's README gives it.</summary>
    public const string AskLine = $"Install the Feature Audit skill from {RepositoryUrl}: put its files in a feature-audit folder where you read your skills.";

    /// <summary>The line that downloads the files into <paramref name="folder"/> on macOS and Linux.</summary>
    public static string ShellLine(string folder) =>
        $"curl -fsSL --fail-early --create-dirs -o \"{folder}/#1\" \"{RawUrl}/{{{string.Join(',', Files)}}}\"";

    /// <summary>The line that downloads the files into <paramref name="folder"/> in Windows PowerShell.</summary>
    public static string PowerShellLine(string folder) =>
        $"New-Item -ItemType Directory -Force {folder} | Out-Null; {string.Join(", ", Files.Select(file => $"'{file}'"))} | ForEach-Object {{ Invoke-WebRequest \"{RawUrl}/$_\" -OutFile \"{folder}/$_\" }}";
}
