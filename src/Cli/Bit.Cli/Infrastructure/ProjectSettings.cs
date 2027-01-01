using System.Text.Json;
using System.Text.Json.Nodes;
using Bit.Cli.Projects;

namespace Bit.Cli.Infrastructure;

/// <summary>
/// What the user decided for one project, kept in <c>~/.bitplatform/projects.json</c> rather than in the project: every
/// clone and worktree of it then shares the decision, and nothing of it reaches the repository. bit's VS Code extension
/// writes the same file, so its shape is a contract (See the README's Telemetry):
/// <code>{ "projects": { "&lt;key&gt;": { "telemetry": "off", "name": "Shop" } } }</code>
/// A key is one of a project's names (<see cref="ProjectKey"/>). <c>telemetry</c> is <c>off</c>, <c>errors</c> or
/// <c>all</c>; <c>name</c> only helps a person reading the file. Anything else in the file is kept as it is.
/// </summary>
public sealed class ProjectSettings
{
    public const string FileName = "projects.json";

    public const string TelemetryProperty = "telemetry";

    private readonly string path;
    private readonly JsonObject root;

    private ProjectSettings(string path)
    {
        this.path = path;
        var read = CliSettings.Read(path);
        IsUnread = read is null;
        root = read ?? [];
    }

    /// <summary>Whether the file is there and couldn't be read, as <see cref="CliSettings.IsUnread"/>.</summary>
    public bool IsUnread { get; }

    public static string PathOf(CliEnvironment environment) => Path.Combine(environment.BitDirectory, FileName);

    public static ProjectSettings Load(CliEnvironment environment) => new(PathOf(environment));

    /// <summary>Whether the file names no project.</summary>
    public bool IsEmpty => Projects is not { Count: > 0 };

    /// <summary>The project's telemetry setting under the first of its names that has one; null when none has.</summary>
    public string? Telemetry(ProjectKey project)
    {
        foreach (var key in project.All)
        {
            if (Projects?[key] is JsonObject entry && entry[TelemetryProperty] is JsonValue value && value.TryGetValue<string>(out var level) && level.Trim().Length > 0)
                return level.Trim();
        }

        return null;
    }

    /// <summary>
    /// Sets the project's telemetry under its preferred name and takes it off its other names, so the one written last is
    /// the one that applies; null takes it off every name, and the project follows the user's setting again.
    /// </summary>
    public void SetTelemetry(ProjectKey project, string? level)
    {
        if (root["projects"] is not JsonObject projects)
        {
            if (level is null)
                return;

            root["projects"] = projects = [];
        }

        foreach (var key in project.All)
        {
            if (projects[key] is not JsonObject entry)
                continue;

            entry.Remove(TelemetryProperty);

            // An entry left with nothing but the name it was written with goes too.
            if (entry.Count == 0 || (entry.Count == 1 && entry.ContainsKey("name")))
            {
                projects.Remove(key);
            }
        }

        if (level is null)
            return;

        if (projects[project.Preferred] is not JsonObject preferred)
        {
            projects[project.Preferred] = preferred = [];
        }

        preferred[TelemetryProperty] = level;
        preferred["name"] = project.Name;
    }

    public bool Save()
    {
        if (IsUnread)
            return false;

        try
        {
            AtomicFile.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private JsonObject? Projects => root["projects"] as JsonObject;
}
