using Bit.Cli.Infrastructure;
using Bit.Cli.Licensing;
using Bit.Cli.Projects;
using Bit.Cli.Telemetry;

namespace Bit.Cli.Extension;

/// <summary>The project the VS Code window is open on: its bit.json, its git folders and its own settings.</summary>
public sealed class ExtensionProject
{
    private readonly CliServices cli;

    public ExtensionProject(CliServices cli, string folder)
    {
        this.cli = cli;
        Folder = folder;
        var bitJson = BitJsonFile.Find(folder);
        Directory = bitJson?.Directory ?? folder;
        Name = bitJson?.Name ?? Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        TemplateVersion = bitJson?.TemplateVersion;
        IsBitProject = bitJson is not null;
        Key = ProjectKey.Find(folder);
        GitCommonDirectory = ProjectKey.GitCommonDirectory(folder);
        WorkingTree = FindWorkingTree(folder);
    }

    /// <summary>The folder VS Code has open.</summary>
    public string Folder { get; }

    /// <summary>The folder of the project's bit.json, which may be below the one VS Code has open.</summary>
    public string Directory { get; }

    public string Name { get; }

    public string? TemplateVersion { get; }

    public bool IsBitProject { get; }

    public ProjectKey? Key { get; }

    public string? GitCommonDirectory { get; }

    public string? WorkingTree { get; }

    public string? Branch => WorkingTree is null ? null : ReadBranch(WorkingTree);

    /// <summary>The AI the user picked, kept on this computer for every project.</summary>
    public string? PickedAi
    {
        get => CliSettings.Load(cli.Environment).Ai;
        set
        {
            var settings = CliSettings.Load(cli.Environment);
            settings.Ai = value;
            settings.Save();
        }
    }

    /// <summary>Whether a copy from a stopped Workbench still says what to do with it, kept on this computer for every project.</summary>
    public bool WorkbenchCopyNoteHidden
    {
        get => CliSettings.Load(cli.Environment).WorkbenchCopyNoteHidden;
        set
        {
            var settings = CliSettings.Load(cli.Environment);
            settings.WorkbenchCopyNoteHidden = value;
            settings.Save();
        }
    }

    /// <summary>Raised when the user picks another language, so every page loads again in it.</summary>
    public event Action? LanguageChanged;

    /// <summary>Makes <paramref name="code"/> the pages' language on this computer, for every project.</summary>
    public void SetLanguage(string code)
    {
        if (ExtensionLanguage.Find(code) is not { } language || language == ExtensionLanguage.Current)
            return;

        var settings = CliSettings.Load(cli.Environment);
        settings.Language = language;
        settings.Save();
        ExtensionLanguage.Apply(language);
        LanguageChanged?.Invoke();
    }

    public TelemetryDecision Telemetry => TelemetryDecision.Resolve(cli.Environment, CliSettings.Load(cli.Environment), BuildInfo.CanSendTelemetry, Folder);

    /// <summary>Sets this project's own telemetry, as <c>bit telemetry &lt;level&gt; --project</c> does, for every clone and worktree of it.</summary>
    public bool SetTelemetry(TelemetryLevel level)
    {
        if (Key is null)
            return false;

        var projects = ProjectSettings.Load(cli.Environment);
        projects.SetTelemetry(Key, TelemetryDecision.Name(level));

        if (projects.Save() is false)
            return false;

        if (level is TelemetryLevel.Errors)
        {
            cli.Telemetry.SendErrorsOnly();
        }

        return true;
    }

    private static string? FindWorkingTree(string folder)
    {
        for (var current = new DirectoryInfo(folder); current is not null; current = current.Parent)
        {
            if (Path.Exists(Path.Combine(current.FullName, ".git")))
                return current.FullName;
        }

        return null;
    }

    /// <summary>The branch checked out in <paramref name="workingTree"/>, from its HEAD; null on a detached HEAD or outside git.</summary>
    public static string? ReadBranch(string workingTree)
    {
        try
        {
            var dotGit = Path.Combine(workingTree, ".git");
            var gitDir = dotGit;

            if (File.Exists(dotGit) && File.ReadAllText(dotGit).Trim() is { } pointer && pointer.StartsWith("gitdir:", StringComparison.Ordinal))
            {
                gitDir = Path.GetFullPath(pointer["gitdir:".Length..].Trim(), workingTree);
            }

            var head = File.ReadAllText(Path.Combine(gitDir, "HEAD")).Trim();
            return head.StartsWith("ref: refs/heads/", StringComparison.Ordinal) ? head["ref: refs/heads/".Length..] : null;
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
