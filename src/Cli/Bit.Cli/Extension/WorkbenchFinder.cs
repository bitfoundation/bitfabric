using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Extension;

public sealed record WorkbenchRegistration(int Port, string Url, int ProcessId, DateTimeOffset? StartedAt, string? GitCommonDir, string? WorkingTree, string? Project);

public sealed record RunningWorkbench(string Url, string? WorkingTree, string? Branch, bool IsThisFolder, IReadOnlyList<WorkbenchBoard> Boards, IReadOnlyList<WorkbenchPage> Pages, IReadOnlyList<WorkbenchTask> Tasks)
{
    public string Name => WorkingTree is null ? Url : Path.GetFileName(Path.TrimEndingDirectorySeparator(WorkingTree));

    public string Address => Url.Replace("http://", "", StringComparison.Ordinal);
}

/// <summary>A board as a Workbench lists it, in its group, such as "Comparisons", named in the Workbench's language.</summary>
public sealed record WorkbenchBoard(string Id, string Title, string? Summary, string? Kind, string? IconName, WorkbenchBoardVersion? Version, string? Group);

public sealed record WorkbenchBoardVersion(int Number, DateTimeOffset? At, string? Note);

public sealed record WorkbenchPage(string Key, string Title, string? Group, string? Status)
{
    /// <summary>Its review status as the Workbench names it: Draft, In review, Approved or Built.</summary>
    public string? StatusText => Status switch
    {
        "draft" => "Draft",
        "inreview" => "In review",
        "approved" => "Approved",
        "built" => "Built",
        _ => null
    };
}

public sealed record WorkbenchTask(string Id, string Title, string Status, string Page, int NeedsYou, WorkbenchTaskSteps? Steps, string? WorkingTree, DateTimeOffset? UpdatedAt)
{
    public bool IsOpen => Status is not ("done" or "failed" or "stopped");
}

public sealed record WorkbenchTaskSteps(int Done, int Total);

/// <summary>A task as bit lists it: the Workbench it opens on, null when that one doesn't run, and the Workbench's address or folder.</summary>
public sealed record ListedTask(WorkbenchTask Task, RunningWorkbench? Running, string Source);

/// <summary>The tasks, boards and pages a folder's Workbench had the last time bit saw it run, shown while it doesn't.</summary>
public sealed record KnownWorkbench(string WorkingTree, string? GitCommonDir, IReadOnlyList<WorkbenchBoard> Boards, IReadOnlyList<WorkbenchPage> Pages)
{
    /// <summary>Its Progress tasks as bit last read them; none in a file bit wrote before it kept them.</summary>
    public IReadOnlyList<WorkbenchTask> Tasks { get; init; } = [];

    public string Name => Path.GetFileName(Path.TrimEndingDirectorySeparator(WorkingTree));

    [JsonIgnore]
    public bool IsThisFolder { get; init; }

    /// <summary>The branch its folder has checked out now, which the AI starts its Workbench on; null on a detached HEAD.</summary>
    [JsonIgnore]
    public string? Branch { get; init; }
}

/// <summary>
/// The Workbenches running from the window's project, the main clone's and each worktree's: each writes
/// <c>~/.bitplatform/workbenches/&lt;port&gt;.json</c> while it runs (vscode-extension.md, Finding the Workbenches). One that
/// runs code from before that file, on the port of the project's own launch settings, is found there too.
/// </summary>
public sealed class WorkbenchFinder(CliServices cli, ExtensionProject project, HttpClient http)
{
    private static readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web) { NumberHandling = JsonNumberHandling.AllowReadingFromString };

    public string Folder => Path.Combine(cli.Environment.BitDirectory, "workbenches");

    public async Task<IReadOnlyList<RunningWorkbench>> FindAsync(CancellationToken cancellationToken)
    {
        var candidates = new Dictionary<string, WorkbenchRegistration>(StringComparer.OrdinalIgnoreCase);

        foreach (var registration in ReadRegistrations())
        {
            if (IsAlive(registration.ProcessId) is false)
            {
                TryDelete(Path.Combine(Folder, $"{registration.Port}.json"));
                continue;
            }

            if (SameFolder(registration.GitCommonDir, project.GitCommonDirectory))
            {
                candidates[registration.Url] = registration;
            }
        }

        if (SharedPort() is { } port && candidates.Values.Any(c => c.Port == port) is false)
        {
            candidates[$"http://localhost:{port}"] = new(port, $"http://localhost:{port}", 0, null, project.GitCommonDirectory, null, null);
        }

        var found = await Task.WhenAll(candidates.Values.Select(c => ReadAsync(c, cancellationToken)));

        foreach (var workbench in found.OfType<RunningWorkbench>())
        {
            Remember(workbench);
        }

        return [.. found.OfType<RunningWorkbench>()
            .OrderByDescending(w => w.IsThisFolder)
            .ThenBy(w => w.Name, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// Whether the project has a Workbench running or one bit saw run, from the files alone, so the bit tab can put the
    /// section first before it reads them.
    /// </summary>
    public bool HasAny()
        => ReadRegistrations().Any(r => IsAlive(r.ProcessId) && SameFolder(r.GitCommonDir, project.GitCommonDirectory)) || Stopped([]).Count > 0;

    /// <summary>Whether the Workbench at <paramref name="url"/> still answers, before a page of it opens in the browser.</summary>
    public async Task<bool> IsUpAsync(string url, CancellationToken cancellationToken)
        => await GetAsync<JsonElement?>(url, "api/workbench", cancellationToken) is { ValueKind: JsonValueKind.Object };

    /// <summary>
    /// Every Progress task of the project's Workbenches, the main clone's and each worktree's, running or stopped, whichever
    /// folder the window is open on and whichever worktree each task works in: one VS Code window follows them all
    /// (bitfabric#826). A task of the same name in two of them, as two branches may have, is listed once, as the one updated
    /// last; on a tie, the running Workbench's. Tasks of the same name in one Workbench are all listed. A stopped one's are as
    /// bit last read them.
    /// </summary>
    public static IReadOnlyList<ListedTask> AllTasks(IReadOnlyList<RunningWorkbench> running, IReadOnlyList<KnownWorkbench> stopped)
    {
        var listed = running.SelectMany(w => w.Tasks.Select(t => new ListedTask(t, w, w.Url)))
            .Concat(stopped.SelectMany(k => k.Tasks.Select(t => new ListedTask(t, null, k.WorkingTree))))
            .OrderByDescending(x => x.Task.UpdatedAt ?? DateTimeOffset.MinValue)
            .DistinctBy(x => x.Task.Id)
            .ToList();
        var newest = listed
            .GroupBy(x => x.Task.Title.Trim(), StringComparer.CurrentCultureIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Source, StringComparer.CurrentCultureIgnoreCase);

        return [.. listed.Where(x => newest[x.Task.Title.Trim()] == x.Source)];
    }

    /// <summary>
    /// Each board once, in the order the Workbenches and the branches list them: a board two of them have, as two branches
    /// may, is the one with the newer version (bitfabric#826); on a tie, the one listed first.
    /// </summary>
    public static IReadOnlyList<(T Source, WorkbenchBoard Board)> NewestBoards<T>(IEnumerable<(T Source, WorkbenchBoard Board)> boards)
    {
        var listed = boards.ToList();
        var newest = listed.GroupBy(x => x.Board.Id).ToDictionary(g => g.Key, g => g
            .OrderByDescending(x => x.Board.Version?.At ?? DateTimeOffset.MinValue)
            .ThenByDescending(x => x.Board.Version?.Number ?? 0)
            .First());

        return [.. listed.DistinctBy(x => x.Board.Id).Select(x => newest[x.Board.Id])];
    }

    /// <summary>
    /// The project's Workbenches that bit saw run on this computer and that don't run now, with what each had then, this
    /// folder's first. One whose folder is gone, such as a worktree removed after its merge, is forgotten.
    /// </summary>
    public IReadOnlyList<KnownWorkbench> Stopped(IReadOnlyList<RunningWorkbench> running)
    {
        var folder = Path.Combine(Folder, "known");

        if (project.GitCommonDirectory is null || Directory.Exists(folder) is false)
            return [];

        var stopped = new List<KnownWorkbench>();

        foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
        {
            var known = ReadKnown(file);

            if (known is null || SameFolder(known.GitCommonDir, project.GitCommonDirectory) is false)
                continue;

            if (Directory.Exists(known.WorkingTree) is false)
            {
                TryDelete(file);
                continue;
            }

            if (known.Tasks.Count + known.Boards.Count + known.Pages.Count > 0 && running.Any(w => SameFolder(w.WorkingTree, known.WorkingTree)) is false)
            {
                stopped.Add(known with { IsThisFolder = SameFolder(known.WorkingTree, project.WorkingTree), Branch = ExtensionProject.ReadBranch(known.WorkingTree) });
            }
        }

        return [.. stopped.OrderByDescending(k => k.IsThisFolder).ThenBy(k => k.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private void Remember(RunningWorkbench workbench)
    {
        if (workbench.WorkingTree is not { } workingTree)
            return;

        try
        {
            var file = KnownFile(workingTree);
            var text = JsonSerializer.Serialize(new KnownWorkbench(workingTree, project.GitCommonDirectory, workbench.Boards, workbench.Pages) { Tasks = workbench.Tasks }, json);

            if (File.Exists(file) && File.ReadAllText(file) == text)
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            AtomicFile.WriteAllText(file, text);
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            cli.Log.Write($"Couldn't keep what the Workbench of {workingTree} has: {exp.Message}");
        }
    }

    /// <summary>One file for each folder a Workbench ran from, named by its path, beside the files of the running ones.</summary>
    private string KnownFile(string workingTree)
    {
        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(workingTree).Replace('\\', '/'));
        var name = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(OperatingSystem.IsLinux() ? path : path.ToUpperInvariant())))[..16];

        return Path.Combine(Folder, "known", $"{name}.json");
    }

    private IEnumerable<WorkbenchRegistration> ReadRegistrations()
    {
        if (Directory.Exists(Folder) is false)
            yield break;

        foreach (var file in Directory.EnumerateFiles(Folder, "*.json"))
        {
            WorkbenchRegistration? registration = null;

            try
            {
                registration = JsonSerializer.Deserialize<WorkbenchRegistration>(File.ReadAllText(file), json);
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException or JsonException)
            {
            }

            if (registration is { Port: > 0, Url.Length: > 0 })
                yield return registration;
        }
    }

    /// <summary>The port the project's Workbench runs on from its launch settings, the one every chat of the main clone shares.</summary>
    private int? SharedPort()
    {
        var settings = Path.Combine(project.Directory, "src", "Workbench", "Properties", "launchSettings.json");

        try
        {
            if (File.Exists(settings) is false)
                return null;

            var text = File.ReadAllText(settings);
            var match = System.Text.RegularExpressions.Regex.Match(text, @"""applicationUrl""\s*:\s*""https?://localhost:(\d+)");
            return match.Success ? int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : null;
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private async Task<RunningWorkbench?> ReadAsync(WorkbenchRegistration registration, CancellationToken cancellationToken)
    {
        var info = await GetAsync<JsonElement?>(registration.Url, "api/workbench", cancellationToken);

        if (info is not { ValueKind: JsonValueKind.Object } workbench)
            return null;

        var workingTree = registration.WorkingTree ?? (workbench.TryGetProperty("workingTree", out var tree) ? tree.GetString() : null);

        // A Workbench of another clone on the shared port isn't this project's.
        if (registration.ProcessId == 0 && workingTree is not null && SameFolder(ProjectFolderOf(workingTree), project.GitCommonDirectory) is false)
            return null;

        var boards = GetAsync<WorkbenchBoard[]>(registration.Url, "api/boards", cancellationToken);
        var pages = GetAsync<WorkbenchPage[]>(registration.Url, "api/pages", cancellationToken);
        var tasks = GetAsync<WorkbenchTask[]>(registration.Url, "api/progress", cancellationToken);
        await Task.WhenAll(boards, pages, tasks);

        var isThisFolder = workingTree is not null && project.WorkingTree is not null && SameFolder(workingTree, project.WorkingTree);

        // A list that didn't come, such as Progress past its timeout, is the one bit last read, so it is neither emptied
        // on the page nor forgotten for when the Workbench stops; a list that came empty is empty.
        var known = (boards.Result is null || pages.Result is null || tasks.Result is null) && workingTree is not null ? ReadKnown(KnownFile(workingTree)) : null;

        return new RunningWorkbench(registration.Url.TrimEnd('/'), workingTree, workingTree is null ? null : ExtensionProject.ReadBranch(workingTree), isThisFolder,
            boards.Result ?? known?.Boards ?? [], pages.Result ?? known?.Pages ?? [], tasks.Result ?? known?.Tasks ?? []);
    }

    private static KnownWorkbench? ReadKnown(string file)
    {
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<KnownWorkbench>(File.ReadAllText(file), json) : null;
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static string? ProjectFolderOf(string workingTree) => Projects.ProjectKey.GitCommonDirectory(workingTree);

    /// <summary>Reads one of the Workbench's answers, its titles and groups in the language of bit's pages.</summary>
    private async Task<T?> GetAsync<T>(string url, string path, CancellationToken cancellationToken)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{url.TrimEnd('/')}/{path}");
            request.Headers.AcceptLanguage.ParseAdd(ExtensionLanguage.Current);
            using var response = await http.SendAsync(request, timeout.Token);

            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<T>(json, timeout.Token) : default;
        }
        catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            return default;
        }
    }

    private static bool IsAlive(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return process.HasExited is false;
        }
        catch (Exception exp) when (exp is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static bool SameFolder(string? a, string? b)
    {
        if (a is null || b is null)
            return false;

        static string Normalize(string path) => RealPath.Of(path).Replace('\\', '/');

        return string.Equals(Normalize(a), Normalize(b), OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
    }
}
