using System.Text.Json;
using Bit.Cli.Licensing;
using Bit.Cli.Projects;

namespace Bit.Cli.Infrastructure;

/// <summary>
/// bit platform's versions as bit Fabric lists them in its release notes: the versions bit Boilerplate, bit CLI and every
/// <c>Bit.*</c> package may move to, prereleases included. NuGet can have more, such as a prerelease left out of the list
/// because it has a problem, so bit's update and bit outdated take a version from this list and only its download from
/// NuGet. When bit Fabric can't be reached, nothing moves this time.
/// </summary>
public static class ReleaseCatalog
{
    public const string VersionsPath = "api/v1/ReleaseNotes/GetVersions";

    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>Whether a NuGet package is one of bit platform's, whose versions come from this list.</summary>
    public static bool IsBitPlatformPackage(string name) => name.StartsWith("Bit.", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether the list lets a version be moved to: it names it, or the version is older than the list's oldest, which the
    /// list doesn't speak for, as it starts with the first release bit Fabric wrote notes for.
    /// </summary>
    public static bool Allows(IReadOnlyList<string> listed, string version)
    {
        return listed.Contains(version, StringComparer.OrdinalIgnoreCase)
            || (listed.Count > 0 && VersionOrder.Compare(version, listed.Min(VersionOrder.Comparer)) < 0);
    }

    /// <summary>The versions bit Fabric lists, newest first; null when it can't be reached or answers with something else.</summary>
    public static async Task<IReadOnlyList<string>?> VersionsAsync(CliServices cli, CancellationToken cancellationToken)
    {
        using var ownHandler = cli.License.Http is null ? new HttpClientHandler() : null;
        using var http = new HttpClient(cli.License.Http ?? ownHandler!, disposeHandler: false) { BaseAddress = new Uri(LicenseOptions.ApiAddress), Timeout = Timeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"bit-cli/{BuildInfo.Version.Split('+')[0]}");

        try
        {
            using var response = await http.GetAsync(VersionsPath, cancellationToken);

            if (response.IsSuccessStatusCode is false)
            {
                cli.Log.Write($"bit Fabric answered {VersionsPath} with {(int)response.StatusCode}.");
                return null;
            }

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var versions = Parse(json.RootElement);

            if (versions.Count is 0)
            {
                cli.Log.Write($"bit Fabric listed no versions at {VersionsPath}.");
                return null;
            }

            return versions;
        }
        catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException or JsonException && cancellationToken.IsCancellationRequested is false)
        {
            cli.Log.Write($"bit Fabric's versions: {exp.Message}");
            return null;
        }
    }

    public static IReadOnlyList<string> Parse(JsonElement root)
    {
        if (root.ValueKind is not JsonValueKind.Array)
            return [];

        return [.. root.EnumerateArray()
            .Select(item => item.ValueKind is JsonValueKind.Object && (item.TryGetProperty("version", out var version) || item.TryGetProperty("Version", out version)) && version.ValueKind is JsonValueKind.String ? version.GetString() : null)
            .OfType<string>()
            .Where(SelfUpdate.IsValidVersion)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderDescending(VersionOrder.Comparer)];
    }
}
