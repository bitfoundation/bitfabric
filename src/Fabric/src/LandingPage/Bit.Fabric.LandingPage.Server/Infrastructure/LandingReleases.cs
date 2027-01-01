using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Bit.Fabric.LandingPage.Server.Infrastructure;

/// <summary>
/// The versions bit Fabric's release notes have, newest first, from the api's own release-notes.json, which this project links:
/// for the sitemap, llms.txt, the installers and the release pages. The notes themselves come from the api.
/// </summary>
public static partial class LandingReleases
{
    public sealed record Release(string Version, DateOnly ReleasedOn)
    {
        public bool IsPrerelease => Version.Contains("-pre-", StringComparison.Ordinal);
    }

    /// <summary>Every version with notes, newest first: a stable version comes after every prerelease of it.</summary>
    public static Release[] All { get; } = [.. Read().OrderByDescending(release => release.Version, VersionComparer.Instance)];

    /// <summary>The newest stable version.</summary>
    public static Release Latest => All.First(release => release.IsPrerelease is false);

    public static Release? Find(string version) => All.FirstOrDefault(release => string.Equals(release.Version, version, StringComparison.Ordinal));

    private static Release[] Read()
    {
        using var stream = typeof(LandingReleases).Assembly.GetManifestResourceStream("ReleaseNotes/release-notes.json")
            ?? throw new InvalidOperationException("ReleaseNotes/release-notes.json isn't embedded in the landing page's server.");

        return JsonSerializer.Deserialize(stream, LandingReleasesJsonContext.Default.ReleaseArray)
            ?? throw new InvalidOperationException("ReleaseNotes/release-notes.json holds no versions.");
    }

    // [mirror] the order of bit platform's versions - keep in sync with:
    // - src/Server/Bit.Fabric.Server.Shared/Features/ReleaseNotes/ReleaseNotesCatalog.cs (VersionComparer)
    public sealed partial class VersionComparer : IComparer<string>
    {
        public static VersionComparer Instance { get; } = new();

        [GeneratedRegex(@"^v?-?(?<number>[0-9]{1,9}\.[0-9]{1,9}\.[0-9]{1,9})(-pre-(?<prerelease>[0-9]{1,9}))?$", RegexOptions.IgnoreCase)]
        private static partial Regex VersionRegex();

        public int Compare(string? x, string? y)
        {
            var (left, right) = (Parse(x), Parse(y));

            var byNumber = left.Number.CompareTo(right.Number);
            if (byNumber is not 0)
                return byNumber;

            return (left.Prerelease ?? int.MaxValue).CompareTo(right.Prerelease ?? int.MaxValue);
        }

        private static (Version Number, int? Prerelease) Parse(string? version)
            => version is not null && VersionRegex().Match(version.Trim()) is { Success: true } match
                ? (Version.Parse(match.Groups["number"].Value), match.Groups["prerelease"].Success ? int.Parse(match.Groups["prerelease"].Value, CultureInfo.InvariantCulture) : null)
                : (new Version(0, 0, 0), null);
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(LandingReleases.Release[]))]
internal partial class LandingReleasesJsonContext : JsonSerializerContext;
