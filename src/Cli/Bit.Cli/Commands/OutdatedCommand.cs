using System.CommandLine;
using System.Globalization;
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
        var newestOption = new Option<bool>("--newest") { Description = "Move the packages bit Boilerplate brought to their newest too, past the versions its release ran with, as bit platform's own repositories do." };

        var command = new Command("outdated", "List the versions the project pins that have a newer one out: NuGet packages and MSBuild SDKs, npm packages, GitHub Actions and the .NET SDK, read from the project's own files, with the file and line of each pin. A stable pin compares with stables, whatever their major, and the Bit.* packages with the versions bit Fabric lists. In a project bit Boilerplate made, the packages it brought move no higher than the versions its release ran with, which bit Fabric keeps; newer ones come with bit diff. A vulnerable version always moves to the nearest one that isn't. Any other version is offered once it is 7 days old, like npm's min-release-age and NuGet's minPublishAgeHours, and a newer one shows as too new. A version .github/dependency-holds.md skips shows as held, with why. It changes nothing.")
        {
            prereleaseOption,
            checkOption,
            newestOption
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
            var pins = await outdated.ReadPinsAsync(cancellationToken);
            var holds = outdated.ReadHolds();

            cli.Console.Out.MarkupLine($"Checking {pins.Select(p => (p.Kind, p.Name)).Distinct().Count()} pins [grey]in {Markup.Escape(directory)}[/]");

            if (pins.Count == 0)
            {
                cli.Console.Dim("It pins no version bit outdated reads.");
                return CliApp.ExitOk;
            }

            var found = await cli.Console.RunWithStatusAsync("Asking the registries for the newest versions", progress => outdated.FindAsync(pins, parseResult.GetValue(prereleaseOption), progress, cancellationToken, holds, parseResult.GetValue(newestOption)));
            var behind = found.Where(p => p.IsOutdated).ToList();

            if (outdated.Template is { } template && outdated.CapsAnswer is PackageCapsAnswer.Unreachable)
            {
                cli.Console.Warn($"Couldn't reach bit Fabric, which says how far the packages bit Boilerplate {template.Version} brought may move, so no NuGet package was checked.");
            }
            else if (outdated.Template is { } missing && outdated.CapsAnswer is PackageCapsAnswer.Missing)
            {
                cli.Console.Warn($"bit Fabric keeps no package versions for bit Boilerplate {missing.Version}, so no NuGet package was checked. bit diff shows a newer bit Boilerplate, which has them.");
            }

            if (outdated.MissedBitPlatform)
            {
                cli.Console.Warn("Couldn't reach bit Fabric, which lists bit platform's versions, so the Bit.* packages weren't checked.");
            }
            var held = found.Where(p => p.HeldBack is not null).ToList();
            var tooNew = found.Where(p => p.TooNew is not null).ToList();

            if (behind.Count > 0)
            {
                var table = new Table().Border(TableBorder.Simple).AddColumns("Kind", "Name", "Pinned", "Newest", "Where");

                foreach (var pin in behind)
                {
                    var newest = pin.Advisory is not null ? $"[green]{Markup.Escape(pin.Newest)}[/] [red]security fix[/]" : $"[green]{Markup.Escape(pin.Newest)}[/]";
                    table.AddRow(Kind(pin.Kind), Markup.Escape(pin.Name), Markup.Escape(pin.Current), newest, Where(directory, pin));
                }

                cli.Console.Out.Write(table);
                cli.Console.Out.MarkupLine($"[grey]{behind.Count} of them {(behind.Count == 1 ? "has" : "have")} a newer version. bit diff shows a newer bit Boilerplate.[/]");
            }
            else
            {
                cli.Console.Out.MarkupLine(tooNew.Count > 0 ? $"  [green bold]Everything is on its newest version published {Outdated.MinimumAge.Days} days ago or more[/]" : "  [green bold]Everything is on its newest version[/]");
            }

            if (found.Any(p => p.Cap is not null) && outdated.Template is { } capped)
            {
                cli.Console.Out.MarkupLine($"[grey]The packages bit Boilerplate {Markup.Escape(capped.Version)} brought move no higher than the versions it ran with on {Markup.Escape(capped.Framework)}; bit diff brings newer ones with the next bit Boilerplate.[/]");
            }

            foreach (var pin in behind.Where(p => p.Advisory is not null))
            {
                cli.Console.Out.MarkupLine($"[grey]{Markup.Escape(pin.Name)} moves to {Markup.Escape(pin.Newest)}, past a vulnerable version: {Markup.Escape(pin.Advisory!)}[/]");
            }

            if (held.Count > 0)
            {
                var table = new Table().Border(TableBorder.Simple).Title("[bold]Held back[/]").AddColumns("Name", "Pinned", "Skip", "Newest", "Why");

                foreach (var pin in held)
                {
                    table.AddRow(Markup.Escape(pin.Name), Markup.Escape(pin.Current), Markup.Escape(pin.Hold!.Skip), Markup.Escape(pin.HeldBack!), Markup.Escape(pin.Hold.Why));
                }

                cli.Console.Out.Write(table);
                cli.Console.Out.MarkupLine($"[grey]From {Markup.Escape(Path.GetRelativePath(directory, held[0].Hold!.File).Replace('\\', '/'))}. Only that version is skipped: a newer one is tried again.[/]");
            }

            if (tooNew.Count > 0)
            {
                var table = new Table().Border(TableBorder.Simple).Title("[bold]Too new[/]").AddColumns("Name", "Pinned", "Newest", "Published", "Offered from");

                foreach (var pin in tooNew)
                {
                    table.AddRow(Markup.Escape(pin.Name), Markup.Escape(pin.Current), Markup.Escape(pin.TooNew!.Version), Day(pin.TooNew.Published), Day(pin.TooNew.OfferedFrom));
                }

                cli.Console.Out.Write(table);
                cli.Console.Out.MarkupLine($"[grey]A version is offered once it is {Outdated.MinimumAge.Days} days old, as most versions published from a stolen token are removed by then. bit platform's own packages and a move off a vulnerable version don't wait.[/]");
            }

            foreach (var hold in outdated.ObsoleteHolds)
            {
                cli.Console.Out.MarkupLine($"[grey]{Markup.Escape(hold.Package)} is past {Markup.Escape(hold.Skip)}, so its row can go: {Markup.Escape(Path.GetRelativePath(directory, hold.File).Replace('\\', '/'))}:{hold.Line}[/]");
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

    private static string Day(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Kind(PinKind kind) => kind switch
    {
        PinKind.NuGet => "NuGet",
        PinKind.Npm => "npm",
        PinKind.Action => "Action",
        _ => ".NET SDK"
    };
}
