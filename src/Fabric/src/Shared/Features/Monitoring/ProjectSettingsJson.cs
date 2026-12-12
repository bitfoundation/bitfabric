using System.Text.Json.Nodes;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Shared.Features.Monitoring;

/// <summary>
/// An app's settings (See BitFabricSettingsDto) as bit Fabric keeps them, whole as the app sent them, read as paths and
/// values: each value has a path of its own, such as <c>caching.outputCachingEnabled</c>, so a value a newer template adds
/// shows and compares like the rest, and what a deployment changed is every value that differs
/// (bitfabric-internal/specs/monitoring.md, A project's Deployments tab). The server and the Workbench read them alike.
/// </summary>
public static class ProjectSettingsJson
{
    /// <summary>The groups, in the order BitFabricSettingsDto declares them; a group a newer template adds comes after.</summary>
    public static readonly string[] Groups = ["template", "deployment", "rendering", "caching", "security", "languages", "apps", "telemetry"];

    /// <summary>The values of each group, in the order BitFabricSettingsDto declares them; one a newer template adds comes after.</summary>
    public static readonly string[] KnownPaths =
    [
        "template.version", OptionsPath,
        "deployment.environment", "deployment.applicationVersion", "deployment.commit", "deployment.startedAt", "deployment.dotnetVersion",
        "rendering.blazorMode", "rendering.prerenderEnabled", "rendering.serviceWorkerAssetsUrl",
        "caching.outputCachingEnabled", "caching.cdnEdgeCachingEnabled", "caching.cloudflareCachePurgeConfigured",
        "security.strictTransportSecurity", "security.contentSecurityPolicy", "security.rateLimitPolicies", "security.twoFactorRequired", "security.passkeysEnabled", "security.signUpOpen",
        "languages.supported", "languages.default",
        "apps.appStoreId", "apps.googlePlayId", "apps.microsoftStoreId", "apps.minimumAndroidVersion", "apps.minimumIosVersion", "apps.minimumMacOSVersion", "apps.minimumWindowsVersion", "apps.minimumLinuxVersion", "apps.minimumWebVersion",
        "telemetry.samplingRatio", "telemetry.dashboardMaxLogCount", "telemetry.dashboardMaxTraceCount", "telemetry.otlpExporterConfigured", "telemetry.azureMonitorConfigured", "telemetry.sentryConfigured"
    ];

    /// <summary>The options the project was created with, each a value of its own beneath it: <c>template.options.signalR</c>.</summary>
    public const string OptionsPath = "template.options";

    /// <summary>The template version, whose change is an upgrade of the template.</summary>
    public const string TemplateVersionPath = "template.version";

    /// <summary>When the instance that answered started, which tells a value read as a date.</summary>
    public const string StartedAtPath = "deployment.startedAt";

    /// <summary>Values every deployment changes: they say which deployment it is, which its own line shows, rather than what it changed.</summary>
    private static readonly HashSet<string> ofTheDeploymentItself = new(StringComparer.OrdinalIgnoreCase) { "deployment.applicationVersion", "deployment.commit", StartedAtPath };

    /// <summary>Every value of <paramref name="json"/>, in the order its groups and values are declared; none for no settings.</summary>
    public static ProjectSettingValueDto[] Values(string? json)
        => [.. Leaves(json).OrderBy(leaf => OrderOf(leaf.Key)).ThenBy(leaf => leaf.Key, StringComparer.Ordinal)
                           .Select(leaf => new ProjectSettingValueDto { Path = leaf.Key, Value = TextOf(leaf.Value) })];

    /// <summary>
    /// The values <paramref name="after"/> has otherwise than <paramref name="before"/>, besides those of the deployment
    /// itself: a value one of them lacks counts as null, so a value a newer template adds is a change only once it is set.
    /// None when either is missing, since nothing can be told then.
    /// </summary>
    public static ProjectSettingChangeDto[] Changes(string? before, string? after)
    {
        if (string.IsNullOrWhiteSpace(before) || string.IsNullOrWhiteSpace(after))
            return [];

        var old = Leaves(before);
        var @new = Leaves(after);

        return [.. @new.Keys.Union(old.Keys, StringComparer.OrdinalIgnoreCase)
            .Where(path => ofTheDeploymentItself.Contains(path) is false)
            .Select(path => (Path: path, Before: old.GetValueOrDefault(path), After: @new.GetValueOrDefault(path)))
            .Where(value => JsonNode.DeepEquals(value.Before, value.After) is false)
            .OrderBy(value => OrderOf(value.Path))
            .ThenBy(value => value.Path, StringComparer.Ordinal)
            .Select(value => new ProjectSettingChangeDto
            {
                Path = value.Path,
                Before = old.ContainsKey(value.Path) ? TextOf(value.Before) : null,
                After = @new.ContainsKey(value.Path) ? TextOf(value.After) : null
            })];
    }

    /// <summary>The group a value is in: the first part of its path.</summary>
    public static string GroupOf(string? path) => path?.Split('.', 2)[0] ?? "";

    /// <summary>Where a value comes among the others: by its group, then by its place in the group, then a new one.</summary>
    public static int OrderOf(string? path)
    {
        var group = Array.FindIndex(Groups, group => string.Equals(group, GroupOf(path), StringComparison.OrdinalIgnoreCase));
        var known = Array.FindIndex(KnownPaths, known => string.Equals(known, path, StringComparison.OrdinalIgnoreCase)
                                                        || path?.StartsWith($"{known}.", StringComparison.OrdinalIgnoreCase) is true);

        return (group < 0 ? Groups.Length : group) * 1000 + (known < 0 ? 999 : known);
    }

    /// <summary>Each value of a settings document by its path; an object is a group of values, anything else one value.</summary>
    private static Dictionary<string, JsonNode?> Leaves(string? json)
    {
        Dictionary<string, JsonNode?> leaves = new(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(json))
            return leaves;

        JsonNode? root;

        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return leaves; // Kept only once it read as settings (See ProjectProber), so this never is; nothing shows rather than a crash.
        }

        if (root is JsonObject group)
        {
            Add(group, null);
        }

        return leaves;

        void Add(JsonObject group, string? prefix)
        {
            foreach (var (name, value) in group)
            {
                var path = prefix is null ? name : $"{prefix}.{name}";

                if (value is JsonObject inner)
                {
                    Add(inner, path);
                }
                else
                {
                    leaves[path] = value;
                }
            }
        }
    }

    private static string TextOf(JsonNode? value) => value?.ToJsonString() ?? "null";
}
