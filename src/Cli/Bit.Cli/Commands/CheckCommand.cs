using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Templates;
using Spectre.Console;

namespace Bit.Cli.Commands;

/// <summary>bit check: what a change has to pass before its pull request, in one command.</summary>
public static class CheckCommand
{
    public static Command Create(Func<CliServices> services)
    {
        var fixOption = new Option<bool>("--fix") { Description = "Fix the code's style and format it instead of only checking them." };
        var filterOption = new Option<string?>("--filter") { Description = "The tests to run, as dotnet test --filter takes them, instead of the ones that cover the change, e.g. \"TestCategory=UITest\".", HelpName = "expression" };
        var allTestsOption = new Option<bool>("--all-tests") { Description = "Run every test, but the end-to-end ones, instead of the ones that cover the change." };
        var noTestsOption = new Option<bool>("--no-tests") { Description = "Don't run the tests." };
        var noApiOption = new Option<bool>("--no-api") { Description = "Don't check the api with bit api check." };
        var baseOption = new Option<string?>("--base") { Description = "What the change is compared with to find the files it changed. Default: where the branch left origin's default branch, else main.", HelpName = "ref" };

        var command = new Command("check", "Check a change before its pull request: the code style of the C# files it changed, the formatting, the api against the app versions it supports (bit api check), and the tests that cover the change, found by the types and components the changed files declare.")
        {
            fixOption,
            filterOption,
            allTestsOption,
            noTestsOption,
            noApiOption,
            baseOption
        };

        var projectOptions = new ProjectOptions().SearchedAbove();
        projectOptions.AddTo(command, projectOptions.Project, projectOptions.ServerApi);

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();
            var directory = projectOptions.ProjectDirectory(parseResult, cli, out var folder);

            if (directory is null || ProjectContext.FindProjectName(directory) is not { } name)
                return cli.UsageError("not-a-project", $"{ProjectOptions.NotInAProject(folder)} Run bit check in the project's folder, or name it with {ProjectOptions.ProjectName}.");

            var (parts, partsError) = projectOptions.Read(parseResult, cli, directory);

            if (partsError is not null)
                return cli.UsageError("project-part-missing", partsError);

            var project = new ProjectContext { Name = name, Directory = directory, Platforms = new HashSet<Platform> { Platform.Web }, Parts = parts };
            var check = new ProjectCheck(cli, project);
            var steps = new StepRunner(cli);
            var fix = parseResult.GetValue(fixOption);

            cli.Console.Out.MarkupLine($"Checking [bold]{Markup.Escape(name)}[/] [grey]in {Markup.Escape(directory)}[/]");

            var changes = await check.ChangedFilesAsync(parseResult.GetValue(baseOption), cancellationToken);

            await steps.RunAsync("check-style", fix ? "Fixing the code style" : "Checking the code style", (progress, token) => check.StyleAsync(changes.Problem is null ? changes.Files : null, fix, progress, token), cancellationToken);
            await steps.RunAsync("check-format", fix ? "Formatting the code" : "Checking the formatting", (progress, token) => check.FormatAsync(fix, progress, token), cancellationToken);

            var apiExit = CliApp.ExitOk;

            if (parseResult.GetValue(noApiOption))
            {
                steps.Add("check-api", StepResult.Skipped("Didn't check the api", "--no-api"));
            }
            else if (File.Exists(project.ServerApiProject) is false)
            {
                steps.Add("check-api", StepResult.Skipped("No api to check", $"{project.Relative(project.ServerApiProject)} isn't there"));
            }
            else
            {
                cli.Console.Out.WriteLine();
                cli.Console.Out.MarkupLine("[grey]bit api check[/]");
                var api = ApiCommand.Create(() => cli);
                apiExit = await api.Parse(["check", "--project", directory, .. parts.ServerApi is { } serverApi ? new[] { "--server-api", serverApi } : []])
                    .InvokeAsync(new InvocationConfiguration { EnableDefaultExceptionHandler = false }, cancellationToken);
                cli.Console.Out.WriteLine();
            }

            if (parseResult.GetValue(noTestsOption))
            {
                steps.Add("check-tests", StepResult.Skipped("Didn't run the tests", "--no-tests"));
            }
            else
            {
                await TestAsync(cli, check, steps, parseResult.GetValue(filterOption), parseResult.GetValue(allTestsOption), changes, cancellationToken);
            }

            return Finish(cli, steps, apiExit);
        });

        return command;
    }

    private static async Task TestAsync(CliServices cli, ProjectCheck check, StepRunner steps, string? filter, bool all, (IReadOnlyList<string> Files, string? Base, string? Problem) changes, CancellationToken cancellationToken)
    {
        var testProjects = check.TestProjects();

        if (testProjects.Count == 0)
        {
            steps.Add("check-tests", StepResult.Skipped("No tests to run", "the project has no test project"));
            return;
        }

        IReadOnlyList<(string Project, string? Filter)> runs;

        if (filter is { Length: > 0 } || all)
        {
            runs = [.. testProjects.Select(p => (p, filter is { Length: > 0 } ? filter : null))];
        }
        else
        {
            var (changed, comparedWith, problem) = changes;

            if (problem is not null)
            {
                steps.Add("check-tests", StepResult.Failed("Couldn't tell which tests cover the change", problem, "Name them with --filter, or run them all with --all-tests."));
                return;
            }

            var related = check.RelatedTests(testProjects, changed);

            if (related.Count == 0)
            {
                steps.Add("check-tests", StepResult.Skipped("No test covers the change", $"{Count(changed.Count, "file")} changed since {comparedWith}; --filter or --all-tests runs others"));
                return;
            }

            foreach (var tests in related)
            {
                cli.Console.Dim($"{Path.GetFileNameWithoutExtension(tests.Project)}: {string.Join(", ", tests.Classes)}");
            }

            runs = [.. related.Select(r => (r.Project, (string?)r.Filter))];
        }

        var results = new List<StepResult>();

        foreach (var (project, projectFilter) in runs)
        {
            results.Add(await steps.RunAsync("check-tests", $"Running {Path.GetFileNameWithoutExtension(project)}", (progress, token) => check.TestAsync(project, projectFilter, progress, token), cancellationToken));
        }

        // A test project is skipped only when no test ran in it
        if (filter is { Length: > 0 } && results.All(r => r.Status is StepStatus.Skipped))
        {
            steps.Add("check-tests", StepResult.Failed("No test matches the filter", $"in {Count(runs.Count, "test project")}: {filter}", "Check its spelling, e.g. \"TestCategory=UITest\" or \"FullyQualifiedName~ProductControllerTests\".", resultCode: "tests.none"));
        }
    }

    private static int Finish(CliServices cli, StepRunner steps, int apiExit)
    {
        var failed = steps.Reports.Where(r => r.Result.Status is StepStatus.Failed).ToList();

        cli.Console.Out.WriteLine();

        if (failed.Count == 0 && apiExit == CliApp.ExitOk)
        {
            cli.Console.Out.MarkupLine("  [green bold]Ready for a pull request[/]");
            return CliApp.ExitOk;
        }

        cli.Console.Out.MarkupLine("  [yellow bold]Not ready yet[/]");

        foreach (var report in failed)
        {
            cli.Console.Out.MarkupLine($"    {Markup.Escape(report.Result.Title)}");

            if (report.Result.FollowUp is { } followUp)
            {
                cli.Console.Commands(followUp);
            }
        }

        if (apiExit != CliApp.ExitOk)
        {
            cli.Console.Out.MarkupLine("    bit api check failed: see above.");
        }

        // A check that ran and found something is exit code 3; a tool that couldn't run is 1
        return failed.All(r => r.Result.ResultCode is "format" or "tests" or "tests.none") && apiExit is CliApp.ExitOk or CliApp.ExitCheckFailed ? CliApp.ExitCheckFailed : CliApp.ExitFailed;
    }

    private static string Count(int count, string what) => count == 1 ? $"1 {what}" : $"{count} {what}s";
}
