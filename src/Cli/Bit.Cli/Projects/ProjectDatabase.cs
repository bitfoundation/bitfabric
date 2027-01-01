using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;
using Bit.Cli.Telemetry;
using Bit.Cli.Tools;

namespace Bit.Cli.Projects;

/// <summary>
/// The development database of a project, as its Aspire AppHost runs it: a container whose data is in a volume Aspire names
/// after the AppHost (<c>&lt;app&gt;-&lt;hash&gt;-&lt;resource&gt;-data</c>, or with a suffix of the AppHost's own after it,
/// such as a PostgreSQL major's <c>-data-pg19</c>), or a SQLite file in the temp folder. bit reads the resource and the file
/// from the AppHost's code and the volumes from Docker or Podman, not from the template's names. A project without an
/// AppHost keeps its database where its development settings point, which EF Core's tools reach.
/// </summary>
public sealed partial class ProjectDatabase(CliServices cli, ProjectContext project)
{
    private static readonly TimeSpan ToolTimeout = TimeSpan.FromMinutes(2);

    private string? appHostCode;

    public bool HasAppHost => File.Exists(project.AppHostProject);

    /// <summary>All the AppHost's C# code, where bit looks for its resources.</summary>
    private string AppHostCode => appHostCode ??= string.Join('\n', ProjectContext.FilesUnder(project.AppHostDirectory, "*.cs").Select(ProjectContext.ReadText));

    /// <summary>The database server's resource in the AppHost, such as postgresserver; null for SQLite or a project without one.</summary>
    public string? ServerResource => ServerResourceRegex().Match(AppHostCode) is { Success: true } match ? match.Groups["name"].Value : null;

    /// <summary>DbGate's resource in the AppHost: the name it adds it with, or the one WithDbGate gives it.</summary>
    public string? DbGateResource => DbGateResourceRegex().Match(AppHostCode) is { Success: true } match ? match.Groups["name"].Value
        : AppHostCode.Contains("WithDbGate(", StringComparison.Ordinal) ? "dbgate" : null;

    /// <summary>
    /// The SQLite file the AppHost keeps the database in, in the temp folder, or the one the settings name, which each server that
    /// starts has in its own folder; with the files SQLite keeps next to it.
    /// </summary>
    public IReadOnlyList<string> SqliteFiles
    {
        get
        {
            string[] files = HasAppHost
                ? SqliteFileRegex().Match(AppHostCode) is { Success: true } match ? [Path.Combine(TempDirectory, match.Groups["file"].Value)] : []
                : project.Database is "Sqlite" && SettingsDatabase() is { Server: { } source } ? [.. project.ServerWebProjects.Select(web => Path.GetDirectoryName(web)!).Append(project.ServerApiDirectory).Select(server => Path.GetFullPath(source, server)).Distinct().OrderByDescending(File.Exists)] : [];

            return [.. files.SelectMany(file => new[] { file, $"{file}-wal", $"{file}-shm", $"{file}-journal" })];
        }
    }

    /// <summary>
    /// What Aspire puts in the names of this AppHost's volumes: the first 10 characters of the SHA-256 of its project file's full
    /// path, lowercased, so every clone and worktree of a project has volumes of its own.
    /// </summary>
    public string AppHostHash => HashOf(Path.GetFullPath(project.AppHostProject));

    public static string HashOf(string appHostProjectFile) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(appHostProjectFile.ToLowerInvariant())))[..10];

    private string TempDirectory => cli.Environment.IsWindows
        ? cli.Environment.GetVariable("TMP") ?? cli.Environment.GetVariable("TEMP") ?? Path.GetTempPath()
        : cli.Environment.GetVariable("TMPDIR") ?? "/tmp";

    public string Describe() => ServerResource is { } server ? $"{project.Database ?? "the"} database of the {server} container"
        : SqliteFiles is [var file, ..] ? $"the SQLite file {file}{(HasAppHost ? $", which every clone and worktree of {project.Name} on this computer uses" : "")}"
        : $"the database its settings name{(SettingsDatabase() is { Name: { } name, Server: { } on } ? $", {name} on {on}" : "")}";

    /// <summary>Whether this project's AppHost runs now, as aspire ps tells.</summary>
    public async Task<bool> AppHostRunsAsync(CancellationToken cancellationToken)
    {
        var ps = await AspireAsync(["ps", "--format", "Json", "--non-interactive"], cancellationToken);

        if (ps.Succeeded is false)
            return false;

        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(ps.Output) ? "[]" : ps.Output[ps.Output.IndexOfAny(['[', '{'])..]);
            return Strings(document.RootElement).Any(value => string.Equals(value, project.AppHostDirectory, StringComparison.OrdinalIgnoreCase) || ProjectProcesses.IsUnder(value, project.AppHostDirectory));
        }
        catch (Exception exp) when (exp is JsonException or ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    public async Task<StepResult> StopAppHostAsync(CancellationToken cancellationToken)
    {
        var stop = await AspireAsync(["stop", "--apphost", project.AppHostDirectory, "--non-interactive", "--nologo"], cancellationToken);
        return stop.Succeeded
            ? StepResult.Succeeded("Stopped the app", "its database was in use")
            : StepResult.Failed("Couldn't stop the app", DiagnosticCodes.FirstErrorLine(stop.Output), "Stop the app, then run bit db reset again.") with { Attempt = stop.Spec?.Attempt };
    }

    /// <summary>
    /// Whether a volume holds this AppHost's data of a resource: <c>&lt;app&gt;-&lt;hash&gt;-&lt;resource&gt;-data</c>, the name
    /// Aspire's <c>WithDataVolume</c> gives it, or that name with a suffix the AppHost adds after it, such as bit Fabric's
    /// <c>-data-pg19</c>, where each PostgreSQL major keeps its data apart. Another clone's or worktree's volumes have another
    /// hash, and the AppHost's other resources another name, so they never match.
    /// </summary>
    public bool IsDataVolume(string volume, string resource)
    {
        var name = $"-{AppHostHash}-{resource}-data";
        var at = volume.IndexOf(name, StringComparison.OrdinalIgnoreCase);
        return at > 0 && (at + name.Length == volume.Length || volume[at + name.Length] is '-');
    }

    /// <summary>Deletes the database server's container and its data volumes, which the next start of the app creates again, empty.</summary>
    public async Task<StepResult> ResetContainerAsync(string resource, CancellationToken cancellationToken)
    {
        if (await ToolCatalog.ContainerCliAsync(cli.Runner, cli.Environment, cancellationToken) is not { } runtime)
            return StepResult.Failed("Neither Docker nor Podman answers", "the database's data is in one of their volumes", "Start Docker or Podman, then run bit db reset again.");

        var volumes = await ContainerAsync(runtime, ["volume", "ls", "--format", "{{.Name}}"], cancellationToken);

        if (volumes.Succeeded is false)
            return StepResult.Failed("Couldn't list the volumes", DiagnosticCodes.FirstErrorLine(volumes.Output)) with { Attempt = volumes.Spec?.Attempt };

        var ours = volumes.OutputLines.Select(v => v.Trim()).Where(v => IsDataVolume(v, resource)).ToList();

        if (ours.Count == 0)
            return StepResult.Skipped("Nothing to reset", $"{runtime} has no volume with this AppHost's {resource} data");

        var removedContainers = new List<string>();

        foreach (var volume in ours)
        {
            var users = await ContainerAsync(runtime, ["ps", "-a", "--filter", $"volume={volume}", "--format", "{{.Names}}"], cancellationToken);

            foreach (var container in users.OutputLines.Select(c => c.Trim()).Where(c => c.Length > 0))
            {
                var removed = await ContainerAsync(runtime, ["rm", "--force", container], cancellationToken);

                if (removed.Succeeded is false)
                    return StepResult.Failed($"Couldn't delete the {container} container", DiagnosticCodes.FirstErrorLine(removed.Output)) with { Attempt = removed.Spec?.Attempt };

                removedContainers.Add(container);
            }

            var deleted = await ContainerAsync(runtime, ["volume", "rm", "--force", volume], cancellationToken);

            if (deleted.Succeeded is false)
                return StepResult.Failed($"Couldn't delete the {volume} volume", DiagnosticCodes.FirstErrorLine(deleted.Output)) with { Attempt = deleted.Spec?.Attempt };
        }

        return StepResult.Succeeded("Deleted the database", string.Join(", ", ours.Concat(removedContainers.Distinct())));
    }

    /// <summary>Deletes the SQLite file and the files SQLite keeps next to it, stopping the build processes that hold them.</summary>
    public StepResult ResetSqlite(IReadOnlyList<string> files)
    {
        var there = files.Where(File.Exists).ToList();

        if (there.Count == 0)
            return StepResult.Skipped("Nothing to reset", $"{files[0]} isn't there");

        var left = Delete(there);
        var freed = FreedFiles.None;

        if (left.Count > 0)
        {
            freed = ProjectProcesses.Free(cli, left);
            left = Delete(left);

            if (left.Count > 0)
                return StepResult.Failed("Couldn't delete the database", $"{(freed.Holders.Count > 0 ? string.Join(", ", freed.Holders) : "another app")} has it open", "Stop the app that uses it, then run bit db reset again.", hint: string.Join('\n', left));
        }

        return StepResult.Succeeded("Deleted the database", freed.Stopped.Count > 0 ? $"{there[0]}, after stopping {string.Join(", ", freed.Stopped)}" : there[0]);

        static List<string> Delete(IEnumerable<string> paths)
        {
            var left = new List<string>();

            foreach (var path in paths)
            {
                try
                {
                    File.Delete(path);
                }
                catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
                {
                    left.Add(path);
                }
            }

            return left;
        }
    }

    /// <summary>Starts DbGate next to the running app and returns its address.</summary>
    public async Task<(string? Url, StepResult Result)> StartDbGateAsync(string resource, CancellationToken cancellationToken)
    {
        var start = await AspireAsync(["resource", resource, "start", "--apphost", project.AppHostDirectory, "--non-interactive", "--nologo"], cancellationToken);
        var wait = await AspireAsync(["wait", resource, "--status", "up", "--timeout", "120", "--apphost", project.AppHostDirectory, "--non-interactive", "--nologo"], cancellationToken, TimeSpan.FromMinutes(3));

        if (wait.Succeeded is false)
            return (null, StepResult.Failed("DbGate didn't start", DiagnosticCodes.FirstErrorLine(start.Succeeded ? wait.Output : start.Output), "Start DbGate from the Aspire dashboard.") with { Attempt = (start.Succeeded ? wait : start).Spec?.Attempt });

        var describe = await AspireAsync(["describe", resource, "--format", "json", "--apphost", project.AppHostDirectory, "--non-interactive", "--nologo"], cancellationToken);
        var url = Urls(describe.Output, resource).FirstOrDefault();

        return url is null
            ? (null, StepResult.Warning("Started DbGate", "Aspire didn't say its address", hint: "Open it from the Aspire dashboard."))
            : (url, StepResult.Succeeded("Started DbGate", url));
    }

    /// <summary>The database's connection string in the server's development settings, for a project without an AppHost.</summary>
    public string? SettingsConnectionString()
    {
        foreach (var file in new[] { "appsettings.Development.json", "appsettings.json" }.Select(name => Path.Combine(project.ServerApiDirectory, name)))
        {
            var text = ProjectContext.ReadText(file);

            if (ConnectionStringRegex().Match(text) is { Success: true } match)
                return JsonText(match.Groups["value"].Value);
        }

        return null;
    }

    private static string JsonText(string value)
    {
        try
        {
            using var document = JsonDocument.Parse($"\"{value}\"");
            return document.RootElement.GetString()!;
        }
        catch (JsonException)
        {
            return value;
        }
    }

    /// <summary>The database the settings name and its server, or no name and the file for SQLite. Never the user or the password.</summary>
    private (string? Name, string? Server)? SettingsDatabase()
    {
        try
        {
            var settings = new DbConnectionStringBuilder { ConnectionString = SettingsConnectionString() };

            return (Value("Database", "Initial Catalog"), Value("Server", "Host", "Data Source"));

            string? Value(params string[] names) => names.Select(name => settings.TryGetValue(name, out var value) ? value.ToString() : null).FirstOrDefault(value => string.IsNullOrEmpty(value) is false);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    public static IReadOnlyList<string> Urls(string describeJson, string resource)
    {
        var start = describeJson.IndexOf('{');

        if (start < 0)
            return [];

        try
        {
            using var document = JsonDocument.Parse(describeJson[start..]);

            if (document.RootElement.TryGetProperty("resources", out var resources) is false || resources.ValueKind is not JsonValueKind.Array)
                return [];

            return [.. resources.EnumerateArray()
                .Where(r => Text(r, "name") == resource || Text(r, "displayName") == resource)
                .SelectMany(r => r.TryGetProperty("urls", out var urls) && urls.ValueKind is JsonValueKind.Array ? urls.EnumerateArray() : Enumerable.Empty<JsonElement>())
                .Where(u => u.TryGetProperty("isInternal", out var isInternal) is false || isInternal.ValueKind is not JsonValueKind.True)
                .Select(u => Text(u, "url"))
                .OfType<string>()
                .Where(u => u.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                .OrderBy(u => u.StartsWith("https:", StringComparison.OrdinalIgnoreCase) ? 0 : 1)];
        }
        catch (JsonException)
        {
            return [];
        }

        static string? Text(JsonElement element, string name) => element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String ? value.GetString() : null;
    }

    private static IEnumerable<string> Strings(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => [element.GetString()!],
        JsonValueKind.Array => element.EnumerateArray().SelectMany(Strings),
        JsonValueKind.Object => element.EnumerateObject().SelectMany(property => Strings(property.Value)),
        _ => []
    };

    private Task<ProcessResult> AspireAsync(string[] arguments, CancellationToken cancellationToken, TimeSpan? timeout = null) =>
        cli.Runner.RunAsync(new ProcessSpec { FileName = "aspire", Arguments = arguments, WorkingDirectory = project.Directory, Timeout = timeout ?? ToolTimeout, Quiet = arguments is ["describe", ..] }, cancellationToken);

    private Task<ProcessResult> ContainerAsync(string runtime, string[] arguments, CancellationToken cancellationToken) =>
        cli.Runner.RunAsync(new ProcessSpec { FileName = runtime, Arguments = arguments, Timeout = ToolTimeout }, cancellationToken);

    [GeneratedRegex(@"\.Add(?:SqlServer|Postgres|MySql)\(\s*""(?<name>[^""]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex ServerResourceRegex();

    [GeneratedRegex(@"\.AddDbGate\(\s*""(?<name>[^""]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex DbGateResourceRegex();

    [GeneratedRegex(@"\.AddSqlite\(\s*""[^""]+""\s*,[^,]+,\s*""(?<file>[^""]+)""\s*\)", RegexOptions.CultureInvariant)]
    private static partial Regex SqliteFileRegex();

    [GeneratedRegex(@"""ConnectionStrings""\s*:\s*\{[^}]*?""(?!\w*_Comment)(?<name>[^""]+)""\s*:\s*""(?<value>[^""]*(?:Data Source|Host|Server)=[^""]*)""", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex ConnectionStringRegex();
}
