using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;
using Bit.Cli.Telemetry;

namespace Bit.Cli.Projects;

/// <summary>A test project and the test classes of it that a change touches.</summary>
public sealed record RelatedTests(string Project, IReadOnlyList<string> Classes)
{
    /// <summary>The --filter that runs these classes: each one by its name, between dots, so FooTests doesn't run FooBarTests.</summary>
    public string Filter => string.Join('|', Classes.Select(c => $"FullyQualifiedName~.{c}."));
}

/// <summary>
/// The checks bit check runs before a pull request: the code's formatting, the api against the app versions it supports,
/// and the tests that cover the change, which it finds by the names the changed files declare.
/// </summary>
public sealed partial class ProjectCheck(CliServices cli, ProjectContext project)
{
    // https://aka.ms/testingplatform/exitcodes
    private const int ZeroTestsRanExitCode = 8;

    // dotnet format takes the files to check on its command line, which Windows caps at 32,767 characters
    private const int MaxIncludeLength = 16_000;

    private static readonly string[] testFrameworks = ["Microsoft.NET.Test.Sdk", "MSTest", "xunit", "NUnit", "TUnit"];

    private static readonly string[] testAttributes = ["[TestMethod", "[DataTestMethod", "[Fact", "[Theory", "[Test]", "[TestCase", "[Test("];

    // Names every part of a project has, which would make every test look related
    private static readonly HashSet<string> commonNames = new(["Program", "Startup", "Usings", "GlobalUsings", "_Imports", "AssemblyInfo", "Routes", "AppStrings"], StringComparer.Ordinal);

    private static readonly HashSet<string> codeExtensions = new([".cs", ".razor", ".cshtml", ".ts", ".js", ".scss", ".css", ".json", ".resx"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The project's test projects, but the end-to-end ones, which run against a deployed app, and those under src/Internal,
    /// which never ship and some of which run against a deployed app too.
    /// </summary>
    public IReadOnlyList<string> TestProjects() => [.. ProjectContext.FilesUnder(project.Directory, "*.csproj")
        .Where(csproj => Path.GetFileNameWithoutExtension(csproj).Contains("E2E", StringComparison.OrdinalIgnoreCase) is false)
        .Where(csproj => ProjectProcesses.IsUnder(csproj, Path.Combine(project.Directory, "src", "Internal")) is false)
        .Where(csproj => ProjectContext.ReadText(csproj) is var text
            && (text.Contains("<IsTestProject>true</IsTestProject>", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Sdk=\"MSTest.Sdk", StringComparison.OrdinalIgnoreCase)
                || testFrameworks.Any(framework => text.Contains($"Include=\"{framework}\"", StringComparison.OrdinalIgnoreCase))))];

    /// <summary>
    /// What changed against <paramref name="baseRef"/>, or else against where the branch left origin's default branch: the
    /// commits, what isn't committed yet and new files git doesn't ignore. Full paths, in the project's folder only.
    /// </summary>
    public async Task<(IReadOnlyList<string> Files, string? Base, string? Problem)> ChangedFilesAsync(string? baseRef, CancellationToken cancellationToken)
    {
        var top = await GitAsync(["rev-parse", "--show-toplevel"], cancellationToken);

        if (top.Succeeded is false)
            return ([], null, $"{project.Directory} isn't in a git repository, so bit can't tell what changed");

        var root = Path.GetFullPath(top.Output.Trim());
        var candidates = baseRef is { Length: > 0 } ? [baseRef] : new[] { "origin/HEAD", "origin/main", "main" };
        string? found = null;
        string? mergeBase = null;

        foreach (var candidate in candidates)
        {
            var result = await GitAsync(["merge-base", "HEAD", candidate], cancellationToken);

            if (result.Succeeded)
            {
                (found, mergeBase) = (candidate, result.Output.Trim());
                break;
            }
        }

        if (mergeBase is null)
            return ([], null, baseRef is { Length: > 0 } ? $"git finds no common commit of HEAD and {baseRef}" : "this branch has no origin/main or main to compare with; --base names one");

        var changed = await GitAsync(["diff", "--name-only", mergeBase], cancellationToken);
        var added = await GitAsync(["ls-files", "--others", "--exclude-standard"], cancellationToken);
        var projectRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(project.Directory));

        IReadOnlyList<string> files = [.. changed.OutputLines.Select(path => Path.GetFullPath(Path.Combine(root, path.Trim())))
            .Concat(added.OutputLines.Select(path => Path.GetFullPath(Path.Combine(project.Directory, path.Trim()))))
            .Where(path => ProjectProcesses.IsUnder(path, projectRoot))
            .Distinct(StringComparer.OrdinalIgnoreCase)];

        return (files, found, null);
    }

    /// <summary>
    /// The test classes of each test project that a change touches: the changed test files' own classes, and every test class
    /// whose code names a type or a component the changed files declare.
    /// </summary>
    public IReadOnlyList<RelatedTests> RelatedTests(IReadOnlyList<string> testProjects, IReadOnlyList<string> changedFiles)
    {
        var names = changedFiles.Where(file => codeExtensions.Contains(Path.GetExtension(file))).SelectMany(DeclaredNames).ToHashSet(StringComparer.Ordinal);
        var mentions = names.Count == 0 ? null : new Regex($@"\b(?:{string.Join('|', names.Select(Regex.Escape))})\b", RegexOptions.CultureInvariant);
        var related = new List<RelatedTests>();

        foreach (var testProject in testProjects)
        {
            var folder = Path.GetDirectoryName(testProject)!;
            var classes = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var file in ProjectContext.FilesUnder(folder, "*.cs"))
            {
                var text = ProjectContext.ReadText(file);

                if (testAttributes.Any(attribute => text.Contains(attribute, StringComparison.Ordinal)) is false)
                    continue;

                var changedItself = changedFiles.Contains(file, StringComparer.OrdinalIgnoreCase);

                if (changedItself || mentions?.IsMatch(text) is true)
                {
                    classes.UnionWith(ClassRegex().Matches(text).Select(m => m.Groups["name"].Value));
                }
            }

            if (classes.Count > 0)
            {
                related.Add(new RelatedTests(testProject, [.. classes]));
            }
        }

        return related;
    }

    /// <summary>The names a file stands for: its own, up to its first dot (ProductsPage of ProductsPage.razor.cs), and the C# types it declares.</summary>
    public static IEnumerable<string> DeclaredNames(string file)
    {
        var own = Path.GetFileName(file).Split('.')[0];
        var declared = Path.GetExtension(file).Equals(".cs", StringComparison.OrdinalIgnoreCase) && File.Exists(file)
            ? TypeRegex().Matches(ProjectContext.ReadText(file)).Select(m => m.Groups["name"].Value)
            : [];

        return new[] { own }.Concat(declared).Where(name => name.Length >= 4 && commonNames.Contains(name) is false).Distinct(StringComparer.Ordinal);
    }

    /// <summary>
    /// The code style rules a build with EnforceCodeStyleInBuild fails on, such as file-scoped namespaces, and the order of
    /// the usings .editorconfig asks for, in the changed C# files, or in the whole solution when <paramref name="changedFiles"/> is null.
    /// </summary>
    public async Task<StepResult> StyleAsync(IReadOnlyList<string>? changedFiles, bool fix, Action<string> progress, CancellationToken cancellationToken)
    {
        if (File.Exists(Path.Combine(project.Directory, ".template.config", "template.json")))
            return StepResult.Skipped("Didn't check the code style", "bit Boilerplate's own source: sorting its usings would break its //#if blocks");

        IReadOnlyList<string> files = [.. (changedFiles ?? []).Where(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && File.Exists(file)).Select(file => Path.GetRelativePath(project.Directory, file))];

        if (changedFiles is not null && files.Count == 0)
            return StepResult.Skipped("No C# file changed", "no code style to check");

        var whole = changedFiles is null || files.Sum(file => file.Length + 1) > MaxIncludeLength;
        string[] check = ["format", "style", Path.GetFileName(File.Exists(project.Solution) ? project.Solution : project.WebSolutionFilter), "--no-restore", "--severity", "error"];
        var result = await cli.Runner.RunAsync(Dotnet([.. check, .. whole ? Array.Empty<string>() : ["--include", .. files], .. fix ? Array.Empty<string>() : ["--verify-no-changes"]], project.Directory, progress, TimeSpan.FromMinutes(20)), cancellationToken);

        if (result.Succeeded)
            return StepResult.Succeeded(fix ? "Fixed the code style" : "The code follows .editorconfig", whole ? "the whole solution" : Count(files.Count, "changed C# file"));

        var errors = FormatErrorRegex().Matches(result.Output);
        var broken = errors.Select(m => Path.GetFileName(m.Groups["file"].Value)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        if (fix is false && result.ExitCode == 2 && broken.Count > 0)
            return StepResult.Failed($"{Count(broken.Count, "file")} break{(broken.Count == 1 ? "s" : "")} .editorconfig's rules", $"{Listed(broken)} ({string.Join(", ", errors.Select(m => m.Groups["code"].Value).Distinct(StringComparer.Ordinal))})", "bit check --fix fixes them.", resultCode: "format");

        return StepResult.FromProcess(result, "", fix ? "Couldn't fix the code style" : "Couldn't check the code style", $"cd {ProcessSpec.Quote(project.Directory)} && dotnet {string.Join(' ', check)} --verify-no-changes");
    }

    public async Task<StepResult> FormatAsync(bool fix, Action<string> progress, CancellationToken cancellationToken)
    {
        string[] arguments = ["format", "whitespace", "--folder", ".", .. fix ? Array.Empty<string>() : ["--verify-no-changes"]];
        var result = await cli.Runner.RunAsync(Dotnet(arguments, project.Directory, progress, TimeSpan.FromMinutes(20)), cancellationToken);

        if (result.Succeeded)
            return StepResult.Succeeded(fix ? "Formatted the code" : "The code is formatted");

        var files = FormatErrorRegex().Matches(result.Output).Select(m => Path.GetFileName(m.Groups["file"].Value)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        if (fix is false && result.ExitCode == 2 && files.Count > 0)
            return StepResult.Failed($"{Count(files.Count, "file")} need{(files.Count == 1 ? "s" : "")} formatting", Listed(files), "bit check --fix formats them.", resultCode: "format");

        return StepResult.FromProcess(result, "", fix ? "Couldn't format the code" : "Couldn't check the formatting", $"cd {ProcessSpec.Quote(project.Directory)} && dotnet {string.Join(' ', arguments)}");
    }

    public async Task<StepResult> TestAsync(string testProject, string? filter, Action<string> progress, CancellationToken cancellationToken)
    {
        string[] arguments = ["test", .. filter is null ? Array.Empty<string>() : ["--filter", filter]];
        var folder = Path.GetDirectoryName(testProject)!;
        var name = Path.GetFileNameWithoutExtension(testProject);
        var result = await cli.Runner.RunAsync(Dotnet(arguments, folder, progress, TimeSpan.FromMinutes(60)), cancellationToken);
        var followUp = $"cd {ProcessSpec.Quote(folder)} && dotnet {string.Join(' ', arguments.Select(ProcessSpec.Quote))}";
        var summary = TestSummaryRegex().Matches(result.Output).LastOrDefault() is { } match ? $"{match.Groups["passed"].Value} passed, {match.Groups["failed"].Value} failed" : null;

        if (result.Succeeded)
            return StepResult.Succeeded($"{name} passed", summary);

        if (result.ExitCode == ZeroTestsRanExitCode)
            return StepResult.Skipped($"{name} has no test to run", filter is null ? "it has no tests" : "the filter selects none of its tests");

        if (result.TimedOut)
            return StepResult.Failed($"{name} took over an hour", "bit stopped it", followUp);

        if (BuildErrorRegex().IsMatch(result.Output))
            return StepResult.Failed($"{name} didn't build", DiagnosticCodes.FirstErrorLine(result.Output), followUp) with { Attempt = result.Spec?.Attempt };

        return StepResult.Failed($"{name} has failing tests", summary ?? $"dotnet test ended with exit code {result.ExitCode}", followUp, resultCode: "tests", hint: string.Join('\n', FailedTestRegex().Matches(result.Output).Select(m => m.Groups["name"].Value).Distinct(StringComparer.Ordinal).Take(10)));
    }

    private static ProcessSpec Dotnet(string[] arguments, string folder, Action<string> progress, TimeSpan timeout) => new()
    {
        FileName = "dotnet",
        Arguments = arguments,
        WorkingDirectory = folder,
        OnOutputLine = progress,
        Timeout = timeout,
        Environment = new Dictionary<string, string?> { ["DOTNET_NOLOGO"] = "1", ["MSBUILDTERMINALLOGGER"] = "off" }
    };

    private Task<ProcessResult> GitAsync(string[] arguments, CancellationToken cancellationToken) =>
        cli.Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = project.Directory, Timeout = TimeSpan.FromMinutes(1) }, cancellationToken);

    private static string Count(int count, string what) => count == 1 ? $"1 {what}" : $"{count} {what}s";

    private static string Listed(IReadOnlyList<string> files) => string.Join(", ", files.Take(5)) + (files.Count > 5 ? $" and {files.Count - 5} more" : "");

    [GeneratedRegex(@"\b(?:class|record|struct|interface|enum)\s+(?<name>[A-Z]\w+)", RegexOptions.CultureInvariant)]
    private static partial Regex TypeRegex();

    [GeneratedRegex(@"\bclass\s+(?<name>[A-Za-z_]\w*)", RegexOptions.CultureInvariant)]
    private static partial Regex ClassRegex();

    [GeneratedRegex(@"(?<file>[^\s:]+\.\w+)\(\d+,\d+\):\s+error\s+(?<code>[A-Z]+\d*)\b", RegexOptions.CultureInvariant)]
    private static partial Regex FormatErrorRegex();

    [GeneratedRegex(@":\s+error\s+[A-Z]{2,8}\d{3,6}\s*:|Build FAILED", RegexOptions.CultureInvariant)]
    private static partial Regex BuildErrorRegex();

    [GeneratedRegex(@"failed:\s*(?<failed>\d+).*?succeeded:\s*(?<passed>\d+)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TestSummaryRegex();

    [GeneratedRegex(@"^\s*failed\s+(?<name>\S+)\s+\(", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex FailedTestRegex();
}
