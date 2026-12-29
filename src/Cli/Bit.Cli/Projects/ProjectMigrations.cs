using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Projects;

public sealed partial class ProjectMigrations(CliServices cli, ProjectContext project)
{
    public const string MigrationsFolder = "Infrastructure/Data/Migrations";

    private const string MissingProviderText = "Install and configure any database supported by ef core";

    private static readonly string[] diagnostics = ["--verbose", "--no-color", "--prefix-output"];

    /// <summary>EF Core's tools take the settings of the environment the shell names, which can be another one's.</summary>
    private static readonly Dictionary<string, string?> development = new() { ["ASPNETCORE_ENVIRONMENT"] = "Development", ["DOTNET_ENVIRONMENT"] = "Development" };

    public string Tool => (project.PackageVersion("Microsoft.EntityFrameworkCore.Design") ?? project.PackageVersion("Microsoft.EntityFrameworkCore")) is { } version ? $"dotnet-ef@{version}" : "dotnet-ef";

    private MigrationTargets? targets;

    public MigrationLookup Find() => (targets ??= new(project, () => Tool)).Find();

    public bool HasDatabaseProvider(MigrationTarget target) => new[] { target.StartupDirectory, target.ProjectDirectory }
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .All(directory => ReadText(Path.Combine(directory, "Program.Services.cs")).Contains(MissingProviderText, StringComparison.Ordinal) is false);

    /// <summary>
    /// EF Core's tools read the projects' metadata before they build, which fails with NETSDK1004 in a project that was never restored, such as a fresh clone or worktree.
    /// The startup project is the target's project or references it, so its restore covers both.
    /// </summary>
    public async Task<bool> RestoreAsync(StepRunner steps, MigrationTarget target, CancellationToken cancellationToken)
    {
        if (new[] { target.StartupDirectory, target.ProjectDirectory }.All(directory => File.Exists(Path.Combine(directory, "obj", "project.assets.json"))))
            return true;

        var restored = await steps.RunAsync("restore", "Restoring NuGet packages", (progress, token) => new ProjectSteps(cli, project).RestoreProjectAsync(project.Relative(target.StartupDirectory), progress, token), cancellationToken);
        return restored.Status is not StepStatus.Failed;
    }

    public string Describe(MigrationTarget target)
    {
        var where = $"{target.Context} in {Path.GetRelativePath(project.Directory, target.ProjectFile)}";
        return target.StartsItself ? where : $"{where}, started with {Path.GetRelativePath(project.Directory, target.StartupDirectory)}";
    }

    public Task<ProcessResult> RunAsync(string directory, IReadOnlyList<string> arguments, Action<string> progress, CancellationToken cancellationToken)
    {
        return cli.Runner.RunAsync(new ProcessSpec
        {
            FileName = "dotnet",
            Arguments = ["dnx", Tool, "--", .. arguments],
            WorkingDirectory = directory,
            Environment = development,
            OnOutputLine = progress,
            Timeout = TimeSpan.FromMinutes(30)
        }, cancellationToken);
    }

    public string FollowUp(string directory, IReadOnlyList<string> arguments) => FollowUpIn(directory, ["dnx", Tool, "--", .. arguments]);

    /// <summary>Two lines, since not every shell can join them the same way.</summary>
    private static string FollowUpIn(string directory, IEnumerable<string> arguments) => $"cd {ProcessSpec.Quote(directory)}\n    dotnet {string.Join(' ', arguments.Select(ProcessSpec.Quote))}";

    public string Attempt(string directory, IReadOnlyList<string> arguments)
        => $"bit was running EF Core's command-line tool, {Tool.Replace("@", " ", StringComparison.Ordinal)}, in {directory}: dotnet {string.Join(' ', new[] { "dnx", Tool, "--" }.Concat(arguments).Select(ProcessSpec.Quote))}";

    public IReadOnlySet<string> MigrationFiles()
    {
        if (Find().Target is not { } target)
            return new HashSet<string>();

        var folder = Path.Combine(target.ProjectDirectory, target.MigrationsFolder);

        try
        {
            return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.cs").ToHashSet(StringComparer.OrdinalIgnoreCase) : new HashSet<string>();
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return new HashSet<string>();
        }
    }

    public async Task<StepResult> FormatAsync(IReadOnlySet<string> before, Action<string> progress, CancellationToken cancellationToken)
    {
        var target = Target();
        var directory = target.ProjectDirectory;
        var added = MigrationFiles().Where(f => before.Contains(f) is false).Select(f => Path.GetRelativePath(directory, f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToList();

        if (added.Count == 0)
            return StepResult.Skipped("Skipped dotnet format", "the migration added no files");

        // The two parts a generated file needs: a whole dotnet format runs every analyzer of the project too
        string[][] formats = [["format", "whitespace", "--folder", ".", "--include", .. added], ["format", "style", Path.GetFileName(target.ProjectFile), "--no-restore", "--include", .. added]];

        foreach (var arguments in formats)
        {
            var result = await cli.Runner.RunAsync(new ProcessSpec { FileName = "dotnet", Arguments = arguments, WorkingDirectory = directory, OnOutputLine = progress, Timeout = TimeSpan.FromMinutes(15) }, cancellationToken);

            if (result.Succeeded is false)
                return StepResult.FromProcess(result, "", "Couldn't format the migration", FollowUpIn(directory, arguments)) with { Status = StepStatus.Warning };
        }

        return StepResult.Succeeded("Formatted the migration", string.Join(", ", added.Select(Path.GetFileName)));
    }

    public Task<StepResult> AddAsync(string name, Action<string> progress, CancellationToken cancellationToken)
    {
        var target = Target();
        string[] arguments = ["migrations", "add", name, "--output-dir", target.MigrationsFolder, .. Arguments(target)];
        return StepAsync(target.StartupDirectory, arguments, $"Added the {name} migration", $"Couldn't add the {name} migration", Where(), progress, cancellationToken);
    }

    public async Task<StepResult> RemoveAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        var target = Target();
        string[] arguments = ["migrations", "remove", .. Arguments(target)];
        var result = await RunAsync(target.StartupDirectory, [.. arguments, .. diagnostics], progress, cancellationToken);
        var removed = RemovedMigrationRegex().Match(result.Output) is { Success: true } match ? match.Groups["name"].Value : Where();

        return Step(result, target.StartupDirectory, arguments, "Removed the last migration", "Couldn't remove the last migration", removed);
    }

    public Task<StepResult> BundleAsync(string runtime, Action<string> progress, CancellationToken cancellationToken)
    {
        var target = Target();
        string[] arguments = ["migrations", "bundle", "--configuration", "Release", "--self-contained", "--target-runtime", runtime, "--output", BundleFile(runtime), "--force", .. Arguments(target)];
        return StepAsync(target.StartupDirectory, arguments, "Built the migrations bundle", "Couldn't build the migrations bundle", $"for {runtime}", progress, cancellationToken);
    }

    /// <summary>Drops the server's database where its development settings point, for a project the AppHost doesn't run (bit db reset).</summary>
    public async Task<StepResult> DropAsync(Action<string> progress, CancellationToken cancellationToken)
    {
        var target = Target();
        string[] arguments = ["database", "drop", "--force", .. Arguments(target)];
        var result = await RunAsync(target.StartupDirectory, [.. arguments, .. diagnostics], progress, cancellationToken);

        return result.Succeeded && result.Output.Contains("did not exist, no action was taken", StringComparison.Ordinal)
            ? StepResult.Skipped("Nothing to reset", "EF Core found no such database")
            : Step(result, target.StartupDirectory, arguments, "Dropped the database", "Couldn't drop the database", Where());
    }

    public string BundlePath(string runtime) => Path.GetRelativePath(project.Directory, Path.Combine(Target().StartupDirectory, BundleFile(runtime)));

    private static string BundleFile(string runtime) => runtime.StartsWith("win", StringComparison.OrdinalIgnoreCase) ? "efbundle.exe" : "efbundle";

    private static string[] Arguments(MigrationTarget target) =>
    [
        .. target.ContextFound ? new[] { "--context", target.Context } : [],
        .. target.StartsItself ? [] : new[] { "--project", Path.GetRelativePath(target.StartupDirectory, target.ProjectFile).Replace('\\', '/') }
    ];

    private MigrationTarget Target() => Find().Target ?? throw new InvalidOperationException(Find().Problem);

    private string Where()
    {
        var name = Path.GetFileNameWithoutExtension(Target().ProjectFile);
        var shortName = name.StartsWith($"{project.Name}.", StringComparison.Ordinal) ? name[(project.Name.Length + 1)..] : name;
        return $"{project.Database ?? "the"} database, {shortName}";
    }

    private async Task<StepResult> StepAsync(string directory, string[] arguments, string succeeded, string failed, string detail, Action<string> progress, CancellationToken cancellationToken)
    {
        return Step(await RunAsync(directory, [.. arguments, .. diagnostics], progress, cancellationToken), directory, arguments, succeeded, failed, detail);
    }

    private StepResult Step(ProcessResult result, string directory, string[] arguments, string succeeded, string failed, string detail)
    {
        var step = StepResult.FromProcess(result, succeeded, failed, FollowUp(directory, [.. arguments, "--verbose"]), detail);

        if (step.Status is StepStatus.Failed)
            return step with { Hint = Errors(result.Output) ?? step.Hint, Attempt = Attempt(directory, arguments) };

        return Warnings(result.Output) is { } warnings ? StepResult.Warning(succeeded, detail, hint: warnings) : step;
    }

    private string? Errors(string output)
    {
        var root = Path.TrimEndingDirectorySeparator(project.Directory) + Path.DirectorySeparatorChar;
        var lines = output.Split('\n').Select(l => l.Trim()).ToArray();

        var build = lines
            .Select(l => l.StartsWith("verbose:", StringComparison.Ordinal) ? l["verbose:".Length..].Trim() : l)
            .Where(l => BuildErrorRegex().IsMatch(l))
            .Select(l => ProjectSuffixRegex().Replace(l, "").Replace(root, "", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal)
            .Take(5);

        var tool = lines
            .Where(l => l.StartsWith("error:", StringComparison.Ordinal))
            .Select(l => l["error:".Length..].Trim())
            .Where(l => l.Length > 0);

        var errors = build.Concat(tool).Distinct(StringComparer.Ordinal).ToList();
        return errors.Count == 0 ? null : string.Join('\n', errors);
    }

    private static string? Warnings(string output)
    {
        var warnings = output.Split('\n')
            .Select(l => DataLossWarningRegex().Match(l.TrimEnd()))
            .Where(m => m.Success)
            .Select(m => m.Groups["text"].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return warnings.Count == 0 ? null : string.Join('\n', warnings);
    }

    private static string ReadText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    [GeneratedRegex(@":\s+error\s+[A-Z]{2,8}\d{3,6}\s*:", RegexOptions.CultureInvariant)]
    private static partial Regex BuildErrorRegex();

    [GeneratedRegex(@"\s\[[^\]]+proj\]$", RegexOptions.CultureInvariant)]
    private static partial Regex ProjectSuffixRegex();

    [GeneratedRegex(@"^warn: {4}(?<text>\S.*\bloss of data\b.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex DataLossWarningRegex();

    [GeneratedRegex(@"Removing migration '(?<name>[^']+)'", RegexOptions.CultureInvariant)]
    private static partial Regex RemovedMigrationRegex();
}
