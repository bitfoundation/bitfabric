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
        var prereleaseOption = new Option<bool>("--prerelease") { Description = "Compare stable pins with prereleases too. A pin on a prerelease takes prereleases until a newer stable is out, and the Bit.* packages take the newest version bit Fabric lists, a prerelease included." };
        var checkOption = new Option<bool>("--check") { Description = "Exit with code 3 when a pin that isn't held is outdated, for CI." };

        var command = new Command("outdated", "List the versions the project pins that have a newer one out: NuGet packages and MSBuild SDKs, npm packages, GitHub Actions and the .NET SDK, read from the project's own files, with the file and line of each pin. A stable pin compares with stables, whatever their major, and the Bit.* packages with the versions bit Fabric lists. A version held back in .github/dependency-holds.md shows as held, with why. It changes nothing.")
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
            var holds = outdated.ReadHolds();

            cli.Console.Out.MarkupLine($"Checking {pins.Select(p => (p.Kind, p.Name)).Distinct().Count()} pins [grey]in {Markup.Escape(directory)}[/]");

            if (pins.Count == 0)
            {
                cli.Console.Dim("It pins no version bit outdated reads.");
                return CliApp.ExitOk;
            }

            var found = await cli.Console.RunWithStatusAsync("Asking the registries for the newest versions", progress => outdated.FindAsync(pins, parseResult.GetValue(prereleaseOption), progress, cancellationToken, holds));
            var behind = found.Where(p => p.IsOutdated).ToList();

            if (outdated.MissedBitPlatform)
            {
                cli.Console.Warn("Couldn't reach bit Fabric, which lists bit platform's versions, so the Bit.* packages weren't checked.");
            }
            var held = found.Where(p => p.HeldBack is not null).ToList();

            if (behind.Count > 0)
            {
                var table = new Table().Border(TableBorder.Simple).AddColumns("Kind", "Name", "Pinned", "Newest", "Where");

                foreach (var pin in behind)
                {
                    table.AddRow(Kind(pin.Kind), Markup.Escape(pin.Name), Markup.Escape(pin.Current), $"[green]{Markup.Escape(pin.Newest)}[/]", Where(directory, pin));
                }

                cli.Console.Out.Write(table);
                cli.Console.Out.MarkupLine($"[grey]{behind.Count} of them {(behind.Count == 1 ? "has" : "have")} a newer version. bit diff shows a newer bit Boilerplate.[/]");
            }
            else
            {
                cli.Console.Out.MarkupLine("  [green bold]Everything is on its newest version[/]");
            }

            if (held.Count > 0)
            {
                var table = new Table().Border(TableBorder.Simple).Title("[bold]Held back[/]").AddColumns("Name", "Pinned", "Held at", "Newest", "Why");

                foreach (var pin in held)
                {
                    table.AddRow(Markup.Escape(pin.Name), Markup.Escape(pin.Current), Markup.Escape(pin.Hold!.HeldAt), Markup.Escape(pin.HeldBack!), Markup.Escape(pin.Hold.Why));
                }

                cli.Console.Out.Write(table);
                cli.Console.Out.MarkupLine($"[grey]From {Markup.Escape(Path.GetRelativePath(directory, held[0].Hold!.File).Replace('\\', '/'))}. Delete a hold's row once its reason is gone.[/]");
            }

            return parseResult.GetValue(checkOption) && behind.Count > 0 ? CliApp.ExitCheckFailed : CliApp.ExitOk;
        });

        return command;
    }

    private static string Where(string directory, OutdatedPin pin)
    {
        var first = pin.Places[0];
        var where = Markup.Escape($"{Path.GetRelativePath(directory, first.File).Replace('\\', '/')}:{first.Line}");
        return pin.Places.Count > 1 ? $"{where} [grey]and {pin.Places.Count - 1} more[/]" : where;
    }

    private static string Kind(PinKind kind) => kind switch
    {
        PinKind.NuGet => "NuGet",
        PinKind.Npm => "npm",
        PinKind.Action => "Action",
        _ => ".NET SDK"
    };
}
