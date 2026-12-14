using System.Text.Json;

namespace Bit.Cli.Projects;

/// <summary>
/// The vulnerable versions of NuGet packages, from the data NuGet's own audit reads (the VulnerabilityInfo resource of nuget.org):
/// per package, the version ranges an advisory covers. bit outdated never leaves a pin on one of them, nor moves one onto them: a
/// pin on a vulnerable version moves to the nearest one that isn't, even past the package caps of bit Boilerplate and past a hold.
/// </summary>
public sealed class NuGetAudit(IReadOnlyDictionary<string, IReadOnlyList<(string Range, string Url)>> advisories)
{
    public const string IndexUrl = "https://api.nuget.org/v3/vulnerabilities/index.json";

    /// <summary>The advisory that covers a package's version; null when none does.</summary>
    public string? AdvisoryFor(string package, string version)
        => advisories.TryGetValue(package, out var ranges) ? ranges.FirstOrDefault(r => InRange(r.Range, version)).Url : null;

    /// <summary>NuGet's data, its base and its updates together; null when it can't be read.</summary>
    public static async Task<NuGetAudit?> LoadAsync(HttpClient http, CancellationToken cancellationToken)
    {
        try
        {
            using var index = JsonDocument.Parse(await http.GetStringAsync(IndexUrl, cancellationToken));
            var advisories = new Dictionary<string, List<(string, string)>>(StringComparer.OrdinalIgnoreCase);

            foreach (var page in index.RootElement.EnumerateArray().Select(p => p.TryGetProperty("@id", out var id) ? id.GetString() : null).OfType<string>())
            {
                using var data = JsonDocument.Parse(await http.GetStringAsync(page, cancellationToken));

                foreach (var package in data.RootElement.EnumerateObject().Where(p => p.Value.ValueKind is JsonValueKind.Array))
                {
                    if (advisories.TryGetValue(package.Name, out var ranges) is false)
                    {
                        advisories[package.Name] = ranges = [];
                    }

                    ranges.AddRange(package.Value.EnumerateArray()
                        .Where(a => a.TryGetProperty("versions", out var v) && v.ValueKind is JsonValueKind.String)
                        .Select(a => (a.GetProperty("versions").GetString()!, a.TryGetProperty("url", out var url) ? url.GetString() ?? "" : "")));
                }
            }

            return new NuGetAudit(advisories.ToDictionary(a => a.Key, a => (IReadOnlyList<(string, string)>)a.Value, StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException && cancellationToken.IsCancellationRequested is false)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether a version is in a NuGet version range: <c>[1.0.0, 1.2.3)</c>, <c>(, 5.8.4)</c>, <c>[1.0.0]</c>, or a bare
    /// <c>1.0.0</c>, which takes that version and every newer one.
    /// </summary>
    public static bool InRange(string range, string version)
    {
        range = range.Trim();

        if (range.Length is 0)
            return false;

        if (range[0] is not ('[' or '('))
            return VersionOrder.Compare(version, range) >= 0;

        var inner = range[1..^1];
        var comma = inner.IndexOf(',', StringComparison.Ordinal);

        if (comma < 0)
            return VersionOrder.Compare(version, inner.Trim()) == 0;

        var (low, high) = (inner[..comma].Trim(), inner[(comma + 1)..].Trim());
        var aboveLow = low.Length is 0 || (range[0] is '[' ? VersionOrder.Compare(version, low) >= 0 : VersionOrder.Compare(version, low) > 0);
        var belowHigh = high.Length is 0 || (range[^1] is ']' ? VersionOrder.Compare(version, high) <= 0 : VersionOrder.Compare(version, high) < 0);

        return aboveLow && belowHigh;
    }
}
