using System.Text.Json;
using Bit.Cli.Licensing;

namespace Bit.Cli.Infrastructure;

/// <summary>What bit Fabric answered for a bit Boilerplate version's package caps.</summary>
public enum PackageCapsAnswer
{
    /// <summary>The caps, by .NET version.</summary>
    Found,

    /// <summary>bit Fabric has none for this version, such as one older than the first it wrote them for.</summary>
    Missing,

    /// <summary>bit Fabric couldn't be reached, or answered with something else.</summary>
    Unreachable
}

/// <summary>
/// The highest version of each NuGet package a bit Boilerplate version brings into a project, direct and transitive, per .NET
/// version, as bit Fabric gives them: the versions its projects restore when the version is published, which bit Fabric and the
/// demos then run. bit outdated moves the packages a project got from bit Boilerplate no higher than these, so a newer one comes
/// with the next bit Boilerplate, through template-diff, and nobody's project is the first to meet a broken release of one.
/// </summary>
public static class PackageCaps
{
    public const string CapsPath = "api/v1/ReleaseNotes/GetPackageCaps/";

    /// <summary>A version's caps by .NET version, such as net10.0, then by package, case-insensitive; null unless found.</summary>
    public static async Task<(PackageCapsAnswer Answer, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? Frameworks)> GetAsync(CliServices cli, string version, CancellationToken cancellationToken)
    {
        using var ownHandler = cli.License.Http is null ? new HttpClientHandler() : null;
        using var http = new HttpClient(cli.License.Http ?? ownHandler!, disposeHandler: false) { BaseAddress = new Uri(LicenseOptions.ApiAddress), Timeout = ReleaseCatalog.Timeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"bit-cli/{BuildInfo.Version.Split('+')[0]}");

        try
        {
            using var response = await http.GetAsync(CapsPath + Uri.EscapeDataString(version), cancellationToken);

            if (response.StatusCode is System.Net.HttpStatusCode.NotFound)
                return (PackageCapsAnswer.Missing, null);

            if (response.IsSuccessStatusCode is false)
            {
                cli.Log.Write($"bit Fabric answered {CapsPath}{version} with {(int)response.StatusCode}.");
                return (PackageCapsAnswer.Unreachable, null);
            }

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var frameworks = Parse(json.RootElement);

            return frameworks.Count is 0 ? (PackageCapsAnswer.Missing, null) : (PackageCapsAnswer.Found, frameworks);
        }
        catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException or JsonException && cancellationToken.IsCancellationRequested is false)
        {
            cli.Log.Write($"bit Fabric's package caps: {exp.Message}");
            return (PackageCapsAnswer.Unreachable, null);
        }
    }

    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Parse(JsonElement root)
    {
        var frameworks = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        if (root.ValueKind is not JsonValueKind.Object || (root.TryGetProperty("frameworks", out var all) || root.TryGetProperty("Frameworks", out all)) is false || all.ValueKind is not JsonValueKind.Object)
            return frameworks;

        foreach (var framework in all.EnumerateObject().Where(f => f.Value.ValueKind is JsonValueKind.Object))
        {
            frameworks[framework.Name] = framework.Value.EnumerateObject()
                .Where(p => p.Value.ValueKind is JsonValueKind.String && Projects.VersionOrder.TryParse(p.Value.GetString()!, out _))
                .ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.OrdinalIgnoreCase);
        }

        return frameworks;
    }
}
