using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Telemetry;
using Spectre.Console;

namespace Bit.Cli.Licensing;

/// <summary>A line the check says; <paramref name="Link"/> is what the link after it does, such as "Renew it", when it has one.</summary>
public sealed record LicenseLine(string Text, string? Link = null);

/// <summary>What the check found: the license, when it is one for this project, whether commands stop, and what to say.</summary>
public sealed record LicenseStatus(ProjectLicense? License, bool Stops, IReadOnlyList<LicenseLine> Lines)
{
    /// <summary>The license for this project's id that names another repository's first commit.</summary>
    public ProjectLicense? Elsewhere { get; init; }
}

/// <summary>
/// The project's license, checked before a command with nothing but the project's own files: the signature, the project's
/// id in bit.json, and that the commit the license names is in this repository's history. A trial is silent for
/// two weeks, then says when it ends, and once it has ended the commands stop with the link that gets the project its free
/// license. A free license says when it is about to end, and keeps working for two weeks after.
/// </summary>
public sealed class LicenseCheck(CliServices cli)
{
    /// <summary>The commands that don't work on a project, and <c>bit license</c> itself.</summary>
    public static readonly IReadOnlySet<string> CommandsWithoutACheck = new HashSet<string>(Infrastructure.SelfUpdate.CommandsWithoutAProject) { "license", Commands.ExtensionCommand.Name };

    public static readonly TimeSpan QuietTrial = TimeSpan.FromDays(14);

    public static readonly TimeSpan RenewalNotice = TimeSpan.FromDays(30);

    public static readonly TimeSpan Grace = TimeSpan.FromDays(14);

    /// <summary>How far ahead of this computer's clock a license may be dated, for a clock that is a little behind.</summary>
    public static readonly TimeSpan ClockSkew = TimeSpan.FromDays(1);

    /// <summary>What a line's link does, the same few words wherever bit says it.</summary>
    public const string GetANewOne = "Get this project a new license";

    private const string GetIt = "Get its license";

    private const string RenewIt = "Renew it";

    private readonly string code = Base64UrlCode();

    private LicenseOptions Options => cli.License;

    private DateTimeOffset Now => Options.Clock.GetUtcNow();

    /// <summary>Whether bit can wait for the license here: someone is at the terminal, and it isn't CI.</summary>
    public bool CanWait => cli.IsInteractive && cli.Environment.IsCI is false;

    /// <summary>The first bit Boilerplate whose projects <c>bit new</c> gives an id and a license.</summary>
    public const string FirstLicensedTemplate = "11.0.0-pre-24";

    /// <summary>
    /// Whether the project <paramref name="bitJson"/> belongs to has a license to check: every project on
    /// <see cref="FirstLicensedTemplate"/> or later, with an id or without, and one whose bit.json doesn't say its version.
    /// A project on an older bit Boilerplate never had an id, and bit Boilerplate's own source folder isn't a project.
    /// </summary>
    public static bool IsLicensed(BitJsonFile bitJson) => bitJson.IsTemplateSource is false
        && (bitJson.TemplateVersion is not { } version
            || Infrastructure.SelfUpdate.IsValidVersion(version) is false
            || Infrastructure.SelfUpdate.CompareVersions(version, FirstLicensedTemplate) >= 0);

    /// <summary>Before a command that works on the project in <paramref name="folder"/>: true when the command goes on.</summary>
    public async Task<bool> BeforeCommandAsync(string folder, CancellationToken cancellationToken)
    {
        if (Options.ChecksCommands is false)
            return true;

        if (BitJsonFile.Find(folder) is not { } bitJson)
        {
            if (ProjectBit.FindFile(folder) is { } file)
            {
                cli.Console.Warn($"bit can't read {file}, so it doesn't know this project's version or license. If it has merge conflict marks or a name twice, solve them first.");
            }

            return true;
        }

        if (IsLicensed(bitJson) is false)
            return true;

        if (bitJson.ProjectId is null)
        {
            // Without an id there is no link to give; bit license makes one.
            await SayAsync(bitJson, new LicenseStatus(null, true, [new("This project has no id in bit.json. Run bit license to give it one.")]), cancellationToken);
            return false;
        }

        return await SayAndWaitAsync(bitJson, await EvaluateAsync(bitJson, bitJson.License, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Says what the check found and, when commands stop for it, waits for the license its link gets. True when the command
    /// goes on.
    /// </summary>
    public async Task<bool> SayAndWaitAsync(BitJsonFile bitJson, LicenseStatus status, CancellationToken cancellationToken)
    {
        var waits = status.Stops && CanWait;
        var linked = await SayAsync(bitJson, status, cancellationToken, waits);

        return status.Stops is false || (waits && linked && await WaitAsync(bitJson, cancellationToken));
    }

    /// <summary>
    /// What <paramref name="document"/> is worth as the license of the project <paramref name="bitJson"/> belongs to;
    /// <paramref name="given"/> for one that isn't in bit.json yet. A bit.json without an id takes the license's.
    /// </summary>
    public async Task<LicenseStatus> EvaluateAsync(BitJsonFile bitJson, string? document, CancellationToken cancellationToken, bool given = false)
    {
        var theLicense = given ? "license" : "license in bit.json";

        if (document is null)
            return Stop("This project has no license yet.", "Run bit license for its trial, or get its license");

        var license = ProjectLicense.Verify(document, Options.PublicKeys);

        if (license is null)
            return Stop($"The {theLicense} doesn't check out: it was changed, bit Fabric didn't issue it, or it needs a newer bit (bit update).", GetANewOne);

        if (license.Project != (bitJson.ProjectId ?? license.Project))
            return Stop($"The {theLicense} belongs to another project, {license.Name}.", GetANewOne);

        // A new license would be dated by bit Fabric's clock, later still.
        if (license.Issued > Now + ClockSkew)
            return Stop($"Check this computer's date, {Day(Now)}: the {theLicense} was issued on {Day(license.Issued)}.");

        List<LicenseLine> lines = [];

        switch (await FindCommitAsync(bitJson.Directory, license.Commit, cancellationToken))
        {
            case (_, { } problem):
                return Stop(problem);
            case (CommitPlace.InHistory, _):
                break;
            case (CommitPlace.ShallowClone, _):
                lines.Add(new("This is a shallow clone, without the commit the project's license names. Run git fetch --unshallow to check it."));
                break;
            default:
                return Stop($"The {theLicense} names first commit {license.Commit[..7]}, which isn't in this repository's history. Run bit license.") with { Elsewhere = license };
        }

        var expires = Day(license.Expires);

        if (license.IsTrial)
        {
            if (Now >= license.Expires)
                return new(license, true, [.. lines, new($"The project's trial ended on {expires}, and this computer's date is {Day(Now)}.", GetIt)]);

            if (Now - license.Issued >= QuietTrial)
            {
                lines.Add(new($"The project's trial ends {In(license.Expires)}, on {expires}.", GetIt));
            }
        }
        else if (Now >= license.Expires + Grace)
        {
            return new(license, true, [.. lines, new($"The project's license ended on {expires}, and this computer's date is {Day(Now)}.", RenewIt)]);
        }
        else if (Now >= license.Expires)
        {
            lines.Add(new($"The project's license ended on {expires}, and bit keeps working until {Day(license.Expires + Grace)}.", RenewIt));
        }
        else if (Now >= license.Expires - RenewalNotice)
        {
            lines.Add(new($"The project's license ends {In(license.Expires)}, on {expires}.", RenewIt));
        }

        return new(license, false, lines);

        static LicenseStatus Stop(string text, string? link = null) => new(null, true, [new(text, link)]);
    }

    /// <summary>One plain sentence on <paramref name="license"/>, for <c>bit license</c>.</summary>
    public string Describe(ProjectLicense license) => license switch
    {
        { IsTrial: true } trial => Now >= trial.Expires ? $"A trial, which ended on {Day(trial.Expires)}." : $"A trial, until {Day(trial.Expires)}.",
        var free => $"A free license{(free.Holder.Length > 0 ? $" for {free.Holder}" : "")}, {(Now >= free.Expires ? "which ended on" : "until")} {Day(free.Expires)}."
    };

    /// <summary>Says that the license, <paramref name="described"/> when nothing else does, is in bit.json now, which only this clone has so far.</summary>
    public void SaySaved(IAnsiConsole console, ProjectLicense? described = null)
        => console.MarkupLine($"[green]{cli.Console.OkSymbol}[/] {Markup.Escape($"Saved the license in bit.json. {(described is null ? "" : $"{Describe(described)} ")}Commit bit.json, so your team and CI have it too.")}");

    /// <summary>
    /// Says the lines of <paramref name="status"/>, and whether one of them had a link; <paramref name="waits"/> when this
    /// bit then waits for the license.
    /// </summary>
    public async Task<bool> SayAsync(BitJsonFile bitJson, LicenseStatus status, CancellationToken cancellationToken, bool waits = false)
    {
        var linked = false;

        foreach (var line in status.Lines)
        {
            var (text, link) = await CompleteAsync(bitJson, status, line, waits, cancellationToken);
            linked |= link is not null;

            cli.Console.Error.Markup($"[yellow]{cli.Console.WarnSymbol}[/] ");
            cli.Console.Error.Profile.Out.Writer.WriteLine(text);
        }

        return linked;
    }

    /// <summary>
    /// The whole of <paramref name="line"/> with its link, which names the project's first commit, or, where that isn't
    /// known, with what to do first.
    /// </summary>
    public async Task<(string Text, string? Link)> CompleteAsync(BitJsonFile bitJson, LicenseStatus status, LicenseLine line, bool waits, CancellationToken cancellationToken)
    {
        if (line.Link is null || bitJson.ProjectId is null)
            return (line.Text, null);

        var (commit, doFirst) = await FirstCommitAsync(bitJson.Directory, cancellationToken);

        if ((commit ?? status.License?.Commit) is not { } named)
            return ($"{line.Text} {doFirst}", null);

        var link = Link(bitJson, named, waits);

        return ($"{line.Text} {line.Link} (free for your first project): {link}", link);
    }

    /// <summary>
    /// The page that gets the project its license: <c>https://app.bitfabric.co/license?project=&amp;id=&amp;commit=&amp;code=&amp;cli=&amp;template=&amp;options=</c>,
    /// with the one-time code this bit waits for the license with, when it <paramref name="waits"/>, this bit's version, the
    /// project's bit Boilerplate version and, unless telemetry is off for the project, the options bit.json says it was
    /// made with, as <c>name:value,...</c>.
    /// </summary>
    private string Link(BitJsonFile bitJson, string commit, bool waits)
    {
        var query = new List<string> { $"project={Uri.EscapeDataString(bitJson.Name)}", $"id={bitJson.ProjectId:D}", $"commit={commit}" };

        if (waits)
        {
            query.Add($"code={code}");
        }

        query.Add($"cli={Uri.EscapeDataString(BuildInfo.Version)}");

        if (bitJson.TemplateVersion is { } templateVersion)
        {
            query.Add($"template={Uri.EscapeDataString(templateVersion)}");
        }

        if (bitJson.Options is { Count: > 0 } options
            && TelemetryDecision.Resolve(cli.Environment, cli.Settings, BuildInfo.CanSendTelemetry, bitJson.Directory) is { Level: TelemetryLevel.All })
        {
            query.Add($"options={string.Join(',', options.Select(option => $"{Uri.EscapeDataString(option.Key)}:{Uri.EscapeDataString(option.Value)}"))}");
        }

        return $"{LicenseOptions.AppAddress}license?{string.Join('&', query)}";
    }

    /// <summary>
    /// Asks bit Fabric for the license issued with this bit's code, every few seconds for up to ten minutes, and saves it
    /// in bit.json once it checks out. Only with someone at the terminal; elsewhere the link is all bit says.
    /// </summary>
    private async Task<bool> WaitAsync(BitJsonFile bitJson, CancellationToken cancellationToken)
    {
        cli.Console.Error.MarkupLine("[grey]Sign in or create an account there. bit waits here for the license, and goes on once it's issued. Ctrl+C stops it.[/]");

        var waited = Stopwatch.StartNew();

        while (waited.Elapsed < Options.WaitLimit)
        {
            await Task.Delay(Options.PollInterval, cancellationToken);

            // Read again, as something else may have changed it while bit waits.
            if (BitJsonFile.Read(bitJson.FilePath) is not { } current || await ClaimAsync(current, cancellationToken) is not { } status)
                continue;

            if (status.Stops)
            {
                await SayAsync(current, status, cancellationToken);
                return false;
            }

            SaySaved(cli.Console.Error, status.License!);

            return true;
        }

        cli.Console.Error.MarkupLine(Markup.Escape($"No license came in {(int)Options.WaitLimit.TotalMinutes} minutes. Once it's issued, save it with bit license <license>, which app.bitfabric.co/licenses gives you."));

        return false;
    }

    /// <summary>
    /// Asks bit Fabric once for the license issued with this bit's code: null while there is none yet. One that checks out
    /// is saved in bit.json.
    /// </summary>
    public async Task<LicenseStatus?> ClaimAsync(BitJsonFile bitJson, CancellationToken cancellationToken)
    {
        if (await new LicenseServer(Options, cli.Log).ClaimAsync(code, cancellationToken) is not { } document)
            return null;

        var status = await EvaluateAsync(bitJson, document, cancellationToken, given: true);

        if (status.Stops is false)
        {
            bitJson.SetLicense(document);
        }

        return status;
    }

    private enum CommitPlace
    {
        InHistory,
        ShallowClone,
        Elsewhere
    }

    /// <summary>
    /// Whether <paramref name="commit"/> is in the history of the repository's HEAD, or what keeps git from telling. Replace
    /// refs and the old grafts file are ignored, so <c>git replace --graft</c> can't give another repository the project's
    /// history.
    /// </summary>
    private async Task<(CommitPlace Place, string? Problem)> FindCommitAsync(string directory, string commit, CancellationToken cancellationToken)
    {
        var (isShallow, problem) = await ReadRepositoryAsync(directory, cancellationToken);

        if (problem is not null)
            return (CommitPlace.Elsewhere, problem);

        if ((await GitAsync(directory, ["cat-file", "-e", $"{commit}^{{commit}}"], cancellationToken)).Succeeded)
            return ((await GitAsync(directory, ["merge-base", "--is-ancestor", commit, "HEAD"], cancellationToken)).Succeeded ? CommitPlace.InHistory : CommitPlace.Elsewhere, null);

        return (isShallow ? CommitPlace.ShallowClone : CommitPlace.Elsewhere, null);
    }

    /// <summary>The first commit of the repository's history, or what to do before there is one to name.</summary>
    public async Task<(string? Commit, string? DoFirst)> FirstCommitAsync(string directory, CancellationToken cancellationToken)
    {
        var (isShallow, problem) = await ReadRepositoryAsync(directory, cancellationToken);

        if (problem is not null)
            return (null, problem);

        if (isShallow)
            return (null, "Run git fetch --unshallow first: a license names the project's first commit.");

        var roots = await GitAsync(directory, ["rev-list", "--max-parents=0", "HEAD"], cancellationToken);

        return roots.Succeeded && roots.OutputLines.Select(line => line.Trim()).LastOrDefault(ProjectLicense.IsCommit) is { } commit
            ? (commit, null)
            : (null, "Commit the project to git first: a license names the project's first commit.");
    }

    /// <summary>Whether the repository is a shallow clone, or why git can't tell its history.</summary>
    private async Task<(bool IsShallow, string? Problem)> ReadRepositoryAsync(string directory, CancellationToken cancellationToken)
    {
        var git = await GitAsync(directory, ["rev-parse", "--is-shallow-repository"], cancellationToken);

        return git.Succeeded
            ? (git.OutputLines.Any(line => line.Trim() is "true"), null)
            : (false, "bit needs git and the project's history to check a license. " + (git switch
            {
                { NotFound: true } => "Install git.",
                { TimedOut: true } => "git took too long to answer.",
                _ => $"git says: {string.Join(' ', git.OutputLines.Select(line => line.Trim()))}"
            }));
    }

    private async Task<ProcessResult> GitAsync(string directory, string[] arguments, CancellationToken cancellationToken)
    {
        if (cli.Runner.FindExecutable("git") is null)
            return new ProcessResult { ExitCode = -1, NotFound = true };

        return await cli.Runner.RunAsync(new ProcessSpec
        {
            FileName = "git",
            Arguments = arguments,
            WorkingDirectory = directory,
            Environment = new Dictionary<string, string?>
            {
                ["GIT_NO_REPLACE_OBJECTS"] = "1",
                // A grafts file at a path that never exists, rather than the repository's .git/info/grafts.
                ["GIT_GRAFT_FILE"] = Path.Combine(Path.GetTempPath(), $"bit-no-grafts-{Guid.NewGuid():N}")
            },
            Timeout = TimeSpan.FromSeconds(30)
        }, cancellationToken);
    }

    private string In(DateTimeOffset end) => Math.Max(1, (int)Math.Ceiling((end - Now).TotalDays)) is var days && days == 1 ? "in a day" : $"in {days} days";

    /// <summary>The day it is then in this computer's time zone, as VS Code and the license page show it.</summary>
    public string Day(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, Options.Clock.LocalTimeZone).ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>A one-time code: random and URL-safe.</summary>
    private static string Base64UrlCode() => System.Buffers.Text.Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(18));
}
