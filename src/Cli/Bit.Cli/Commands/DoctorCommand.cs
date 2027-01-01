using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Templates;
using Bit.Cli.Tools;
using Spectre.Console;

namespace Bit.Cli.Commands;

public static class DoctorCommand
{
    public static Command Create(Func<CliServices> services)
    {
        var fixOption = new Option<bool>("--fix") { Description = "Install what's missing: bit asks which first, and without a terminal or with --yes installs what's needed." };
        var platformsOption = new Option<string[]>("--platforms") { Description = "Also check what these platforms need: android, ios, macos, windows, linux.", AllowMultipleArgumentsPerToken = true, HelpName = "android,..." };
        var yesOption = new Option<bool>("--yes", "-y") { Description = "With --fix, install what's needed without asking." };

        var command = new Command("doctor", "Check this machine for the tools a bit Boilerplate project needs. Inside a project, its own needs are checked.")
        {
            fixOption,
            platformsOption,
            yesOption
        };

        var projectOptions = new ProjectOptions();
        projectOptions.AddTo(command, projectOptions.Project, projectOptions.AppHost, projectOptions.ClientCore, projectOptions.Web);

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();

            if (parseResult.GetValue(yesOption))
            {
                cli.DisablePrompts();
            }

            var (platforms, error) = SharedOptions.ParsePlatforms(parseResult.GetValue(platformsOption), cli.Environment.Os);

            if (error is not null)
            {
                return cli.UsageError("platforms-invalid", error);
            }

            var directory = projectOptions.Folder(parseResult, cli);
            var projectName = Directory.Exists(directory) ? ProjectContext.FindProjectName(directory) : null;
            var (parts, partsError) = projectOptions.Read(parseResult, cli, directory);

            if (partsError is not null)
            {
                return cli.UsageError("project-part-missing", partsError);
            }

            if (projectName is null && (projectOptions.IsGiven(parseResult) || parts.IsEmpty is false))
            {
                return cli.UsageError("not-a-project", $"{directory} isn't a bit Boilerplate project folder (no *.Web.slnf or *.slnx). {ProjectOptions.ProjectName} names the project's folder.");
            }

            var project = projectName is null ? null : ProjectContext.At(directory, projectName, parts);
            var newProject = new TemplateSelection(TemplateManifest.Embedded);
            var aspire = project is null ? newProject.Aspire : Directory.Exists(project.AppHostDirectory);
            var requirements = project is null ? TemplateRequirements.Embedded.For(newProject) : TemplateRequirements.FromProject(project);
            var needs = new ToolNeeds
            {
                Aspire = aspire,
                Containers = project is null ? newProject.AspireContainers() : [],
                ContainersRequired = project is null ? newProject.NeedsContainers : aspire && ProjectContext.AppHostNeedsContainers(project.AppHostDirectory),
                NativeWebAssembly = project is null || project.UsesNativeWebAssembly,
                Platforms = platforms,
                Ide = IdeLocator.FindVsCode(cli.Environment, cli.Runner)?.Id ?? IdeLocator.None,
                Sdk = requirements.Sdk,
                NodeMajor = requirements.NodeMajor,
                AspireVersion = requirements.Aspire
            };

            var context = NewWorkflow.CreateToolContext(cli, needs);
            var hardware = NewWorkflow.ProbeHardwareAsync(cli, directory, cancellationToken);
            var (checks, facts) = await cli.Console.RunWithStatusAsync("Checking this machine", async _ => (await ToolCatalog.CheckAsync(context, cancellationToken), hardware is null ? null : await hardware));

            cli.Console.Out.MarkupLine(projectName is null
                ? "[grey]Checked for a new project with Aspire and the web app. Run it in a project folder to check that project's own needs.[/]"
                : $"[grey]Checked for {Markup.Escape(projectName)}'s {string.Join(", ", platforms.Select(Platforms.Title))}{(platforms.Count == 1 ? "; --platforms checks its native apps' needs too" : "")}.[/]");

            foreach (var note in project?.PartsNotFound(settingUp: false) ?? [])
            {
                cli.Console.Warn(note);
            }

            var table = new Table().Border(TableBorder.Simple).BorderColor(Color.Grey)
                .AddColumn("")
                .AddColumn("Tool")
                .AddColumn("Found")
                .AddColumn("Why it matters");

            foreach (var check in checks)
            {
                var symbol = check switch
                {
                    { Status.IsSatisfied: true } => $"[green]{cli.Console.OkSymbol}[/]",
                    { Required: true } => $"[red]{cli.Console.FailSymbol}[/]",
                    { Needed: true } => $"[yellow]{cli.Console.WarnSymbol}[/]",
                    _ => $"[grey]{cli.Console.SkipSymbol}[/]"
                };
                var found = check.Status.State switch
                {
                    ToolState.Installed => check.Status.Version ?? "yes",
                    ToolState.NotRunning => check.Status.Detail ?? "not running",
                    ToolState.Outdated => $"{check.Status.Version} (too old)",
                    ToolState.NeedsRepair => check.Status.Detail ?? "needs a repair",
                    _ => check.Status.Detail is { } detail ? $"no, {detail}" : check.Needed ? "no" : "no, optional"
                };

                table.AddRow(symbol, Markup.Escape(check.Tool.Name), Markup.Escape(found), $"[grey]{Markup.Escape(check.Why)}[/]");
            }

            cli.Console.Out.Write(table);

            if (facts is not null)
            {
                WriteHardware(cli, facts, needs);
                cli.Console.Out.WriteLine();
            }

            var missing = checks.Where(c => c.Status.IsSatisfied is false).ToList();
            StepRunner? steps = null;

            if (parseResult.GetValue(fixOption) && missing.Count > 0)
            {
                var interactive = cli.IsInteractive && cli.Prompter.CanPrompt;
                var selected = interactive
                    ? NewWorkflow.ChooseMissing(cli, missing)
                    : [.. missing.Where(c => c.Needed)];

                if (selected.Count > 0)
                {
                    steps = new StepRunner(cli);
                    await AdministratorNeeds.AskForToolsAsync(cli, selected, needs, cancellationToken);
                    await new ToolInstaller(cli, steps).InstallAsync(selected, context, cancellationToken);
                    missing = [.. (await ToolCatalog.CheckAsync(NewWorkflow.CreateToolContext(cli, needs), cancellationToken)).Where(c => c.Status.IsSatisfied is false)];
                    NewWorkflow.WriteToFinish(cli, steps);
                    cli.Console.Out.WriteLine();
                }
            }

            var isReady = missing.Any(c => c.Required) is false;

            if (isReady)
            {
                cli.Console.Step(StepStatus.Succeeded, "Every tool needed is here", $"{(project is null ? "bit new" : "bit setup")} installs the build support");
            }

            if (steps is not null)
            {
                if (isReady is false)
                {
                    cli.Console.Step(StepStatus.Failed, "Still missing", string.Join(", ", missing.Where(c => c.Required).Select(c => c.Tool.Name)));
                }

                if (steps.Reports.Any(r => r.Result.Status is StepStatus.Failed or StepStatus.Warning))
                {
                    NewWorkflow.WriteLog(cli, steps.AnyFailed);
                }
            }
            else if (missing.Any(c => c.Needed))
            {
                cli.Console.Out.MarkupLine($"[grey]{(isReady ? "Install what's recommended with" : "Install what's missing with")}[/] {Markup.Escape($"bit {string.Join(' ', cli.Arguments.Where(argument => argument is not "--fix").Select(argument => ProcessSpec.ShellQuote(argument, cli.Environment.Os)))} --fix")}");
            }

            return steps is { AnyFailed: true } ? CliApp.ExitFailed : isReady ? CliApp.ExitOk : CliApp.ExitCheckFailed;
        });

        return command;
    }

    private static void WriteHardware(CliServices cli, HardwareFacts facts, ToolNeeds needs)
    {
        var warnings = Hardware.Evaluate(facts, needs, cli.Environment.Os);

        if (facts.MemoryBytes is { } memory && warnings.Any(w => w.Id is "memory") is false)
        {
            cli.Console.Step(StepStatus.Succeeded, $"{Math.Round(memory / (1024d * 1024 * 1024))} GB of memory");
        }

        if (facts.VirtualizationEnabled is true)
        {
            cli.Console.Step(StepStatus.Succeeded, "Virtualization is on");
        }

        if (facts.OnHardDisk is false)
        {
            cli.Console.Step(StepStatus.Succeeded, "This folder's drive is an SSD");
        }

        NewWorkflow.WriteHardwareWarnings(cli, facts, needs);
    }
}
