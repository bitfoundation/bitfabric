using System.Text.Json;

namespace Bit.Cli.Projects;

/// <summary>
/// The workloads a project's build still lacks, as its SDK answers <c>dotnet workload restore</c>. <c>dotnet workload list</c>
/// isn't that answer: it can list a workload Visual Studio installed whose packs the project's SDK doesn't have.
/// </summary>
public static class Workloads
{
    public static string[] Arguments(string project, params string[] properties)
        => ["msbuild", "-t:_GetRequiredWorkloads", "-p:SkipResolvePackageAssets=true", "-getTargetResult:_GetRequiredWorkloads", .. properties.Select(p => $"-p:{p}"), project];

    /// <returns>The workloads the build lacks, or null when the output isn't the SDK's answer.</returns>
    public static IReadOnlyList<string>? ParseMissing(string output)
    {
        var start = output.IndexOf('{');
        var end = output.LastIndexOf('}');

        if (start < 0 || end < start)
            return null;

        try
        {
            using var document = JsonDocument.Parse(output[start..(end + 1)]);

            if (document.RootElement.TryGetProperty("TargetResults", out var results) is false
                || results.TryGetProperty("_GetRequiredWorkloads", out var result) is false
                || result.TryGetProperty("Result", out var outcome) is false || outcome.GetString() is not "Success"
                || result.TryGetProperty("Items", out var items) is false)
                return null;

            return [.. items.EnumerateArray()
                .Select(item => item.TryGetProperty("Identity", out var identity) ? identity.GetString() : null)
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)];
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
