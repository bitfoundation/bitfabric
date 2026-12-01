using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Spectre.Console;

namespace Bit.Cli.Commands;

/// <summary>bit outdated: the project's version pins that have a newer version out.</summary>
public static class OutdatedCommand
{
    public static Command Create(Func<CliServices> services)
    {
        var prereleaseOption = new Option<bool>("--prerelease") { Description = "Compare stable pins with prereleases too. A pin on a prerelease always is." };
        var checkOption = new Option<bool>("--check") { Description = "Exit with code 3 when a pin is outdated, for CI." };

        var command = new Command("outdated", "List the versions the project pins that have a newer one out: NuGet packages and MSBuild SDKs, npm packages, GitHub Actions and the .NET SDK, read from the project's own files, with the file and line of each pin. It changes nothing.")
        {
            prereleaseOption,
            checkOption
        };

        var projectOptions = new ProjectOptions().SearchedAbove();
        projectOptions.Project.Description = "A folder of the project. Default: the current folder. The project is the nearest folder with a *.Web.slnf or *.slnx, it or one above it, else the current folder.";
        projectOptions.AddTo(command, projectOptions.Project);

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var cli = services();
            var directory = projectOptions.ProjectDirectory(parseResult, cli, out var folder);

            if (Directory.Exists(folder) is false)
                return cli.UsageError("not-a-project", ProjectOptions.NotInAProject(folder));

            directory ??= folder;
            var outdated = new Outdated(cli, directory);
            var pins = outdated.ReadPins();

            cli.Console.Out.MarkupLine($"Checking {pins.Select(p => (p.Kind, p.Name)).Distinct().Count()} pins [grey]in {Markup.Escape(directory)}[/]");

            if (pins.Count == 0)
            {
                cli.Console.Dim("It pins no version bit outdated reads.");
                return CliApp.ExitOk;
            }

            var found = await cli.Console.RunWithStatusAsync("Asking the registries for the newest versions", progress => outdated.FindAsync(pins, parseResult.GetValue(prereleaseOption), progress, cancellationToken));

            if (found.Count == 0)
            {
                cli.Console.Out.MarkupLine($"  [green bold]Everything is on its newest version[/]");
                return CliApp.ExitOk;
            }

            var table = new Table().Border(TableBorder.Simple).AddColumns("Kind", "Name", "Pinned", "Newest", "Where");

            foreach (var pin in found)
            {
                var first = pin.Places[0];
                var where = $"{Path.GetRelativePath(directory, first.File).Replace('\\', '/')}:{first.Line}";
                var more = pin.Places.Count > 1 ? $" [grey]and {pin.Places.Count - 1} more[/]" : "";

                table.AddRow(Kind(pin.Kind), Markup.Escape(pin.Name), Markup.Escape(pin.Current), $"[green]{Markup.Escape(pin.Newest)}[/]", Markup.Escape(where) + more);
            }

            cli.Console.Out.Write(table);
            cli.Console.Out.MarkupLine($"[grey]{found.Count} of them have a newer version. A pin held back on purpose says why next to it; bit diff shows a newer bit Boilerplate.[/]");

            return parseResult.GetValue(checkOption) ? CliApp.ExitCheckFailed : CliApp.ExitOk;
        });

        return command;
    }

    private static string Kind(PinKind kind) => kind switch
    {
        PinKind.NuGet => "NuGet",
        PinKind.Npm => "npm",
        PinKind.Action => "Action",
        _ => ".NET SDK"
    };
}
