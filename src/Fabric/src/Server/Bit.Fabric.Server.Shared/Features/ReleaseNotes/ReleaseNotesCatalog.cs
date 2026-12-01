using System.Text;
using System.Text.RegularExpressions;
using Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;

namespace Bit.Fabric.Server.Shared.Features.ReleaseNotes;

/// <summary>
/// bit Fabric's release notes, the one source of the release notes api, the site's stories and pages, the sitemap and the
/// GetBitPlatformReleases MCP tool (bitfabric-internal/specs/home-page.md, "The release notes"). A version is one of the
/// version line bit Boilerplate, bit CLI and every bit library share, as bit.json records it. Its highlights, in English and Persian,
/// are in release-notes.json next to this file, which the release-notes skill writes each release's Key Highlights into:
/// said for a visitor who isn't a developer, with a BitIconName each, and without the license, which /pricing says.
/// </summary>
public static partial class ReleaseNotesCatalog
{
    /// <summary>Where a version's page is, in the links GetBitPlatformReleases gives an agent, whichever host answers it.</summary>
    public const string SiteUrl = "https://bitfabric.co";

    /// <summary>Every version with notes, newest first, whatever the file's order: a stable version comes after every prerelease of it.</summary>
    public static VersionNotes[] All { get; } = [.. Read().OrderByDescending(notes => notes.Version, VersionComparer.Instance)];

    private static VersionNotes[] Read()
    {
        using var stream = typeof(ReleaseNotesCatalog).Assembly.GetManifestResourceStream("ReleaseNotes/release-notes.json")
            ?? throw new InvalidOperationException("ReleaseNotes/release-notes.json isn't embedded in Server.Shared.");

        return JsonSerializer.Deserialize(stream, ReleaseNotesJsonContext.Default.VersionNotesArray)
            ?? throw new InvalidOperationException("ReleaseNotes/release-notes.json holds no versions.");
    }

    /// <summary>The newest version, a prerelease included.</summary>
    public static VersionNotes Newest => All[0];

    /// <summary>The newest stable version, the one GitHub calls Latest.</summary>
    public static VersionNotes Latest => All.First(notes => notes.IsPrerelease is false);

    /// <summary>A version's notes by the version exactly as bit.json records it; null for a version without notes.</summary>
    public static VersionNotes? Find(string version) => All.FirstOrDefault(notes => string.Equals(notes.Version, version, StringComparison.Ordinal));

    /// <summary>The language of the notes for a language or culture name: fa for Persian, en for any other.</summary>
    public static string LanguageOf(string? language)
        => language?.StartsWith("fa", StringComparison.OrdinalIgnoreCase) is true ? "fa" : "en";

    /// <summary>The culture a version's page is linked under for a language of the notes.</summary>
    public static string CultureOf(string language) => language is "fa" ? "fa-IR" : "en-US";

    /// <summary>The address of a version's page on bitfabric.co, in a language of the notes.</summary>
    public static string PageUrlOf(VersionNotes notes, string language) => $"{SiteUrl}/{CultureOf(language)}{PageUrls.Release(notes.Version)}";

    public static ReleaseVersionDto ToVersionDto(VersionNotes notes) => new()
    {
        Version = notes.Version,
        ReleasedOn = notes.ReleasedOn,
        IsPrerelease = notes.IsPrerelease
    };

    /// <summary>A version's notes in a language or culture name, as the api gives them.</summary>
    public static ReleaseNotesDto ToNotesDto(VersionNotes notes, string? language)
    {
        var lang = LanguageOf(language);

        return new()
        {
            Version = notes.Version,
            ReleasedOn = notes.ReleasedOn,
            IsPrerelease = notes.IsPrerelease,
            Language = lang,
            Stories = notes.Stories is { } stories
                ? new() { Title = stories.Title.In(lang), Lead = stories.Lead.In(lang), CtaText = stories.Cta.Text.In(lang), CtaUrl = stories.Cta.Url }
                : null,
            Highlights = Markdown(notes, lang),
            Groups = [.. notes.Groups.Select(group => new ReleaseHighlightGroupDto
            {
                Title = group.Title.In(lang),
                Highlights = [.. group.Highlights.Select(highlight => new ReleaseHighlightDto
                {
                    Icon = highlight.Icon,
                    Title = highlight.Title.In(lang),
                    Text = highlight.Text.In(lang)
                })]
            })]
        };
    }

    /// <summary>The highlights as Markdown, the way the Key Highlights of a GitHub release read: a heading per group, a line per highlight.</summary>
    public static string Markdown(VersionNotes notes, string language)
    {
        var text = new StringBuilder();

        foreach (var group in notes.Groups)
        {
            if (text.Length > 0)
                text.Append('\n');

            text.Append($"### {group.Title.In(language)}\n\n");

            foreach (var highlight in group.Highlights)
            {
                text.Append($"- **{highlight.Title.In(language)}**: {highlight.Text.In(language)}\n");
            }
        }

        return text.ToString();
    }

    /// <summary>Orders versions as bit platform does: by their numbers, and a stable version after every prerelease of it.</summary>
    public sealed partial class VersionComparer : IComparer<string>
    {
        public static VersionComparer Instance { get; } = new();

        [GeneratedRegex(@"^v?-?(?<number>\d+\.\d+\.\d+)(-pre-(?<prerelease>\d+))?$", RegexOptions.IgnoreCase)]
        private static partial Regex VersionRegex();

        /// <summary>A version as bit.json records it, from one an agent may pass otherwise, such as v-11.0.0 or 11.0.0-PRE-26; null for none.</summary>
        public static string? Normalize(string? version)
            => version is not null && VersionRegex().Match(version.Trim()) is { Success: true } match
                ? $"{match.Groups["number"].Value}{(match.Groups["prerelease"].Success ? $"-pre-{match.Groups["prerelease"].Value}" : "")}"
                : null;

        public int Compare(string? x, string? y)
        {
            var (left, right) = (Parse(x), Parse(y));

            var byNumber = left.Number.CompareTo(right.Number);
            if (byNumber is not 0)
                return byNumber;

            // A stable version, with no prerelease part, comes after every prerelease of it.
            return (left.Prerelease ?? int.MaxValue).CompareTo(right.Prerelease ?? int.MaxValue);
        }

        private static (Version Number, int? Prerelease) Parse(string? version)
            => version is not null && VersionRegex().Match(version.Trim()) is { Success: true } match
                ? (Version.Parse(match.Groups["number"].Value), match.Groups["prerelease"].Success ? int.Parse(match.Groups["prerelease"].Value, CultureInfo.InvariantCulture) : null)
                : (new Version(0, 0, 0), null);
    }
}

/// <param name="Version">As bit.json records it: 11.0.0, or 11.0.0-pre-26 for a prerelease.</param>
/// <param name="ReleasedOn">The day it was published on GitHub.</param>
/// <param name="Stories">What the site's stories show around its highlights: a stable version has them, as the stories show the newest one.</param>
/// <param name="Groups">Its highlights, in the order the page and the stories show them.</param>
public sealed record VersionNotes(string Version, DateOnly ReleasedOn, ReleaseStories? Stories, ReleaseHighlightGroup[] Groups)
{
    [JsonIgnore] public bool IsPrerelease => Version.Contains("-pre-", StringComparison.Ordinal);

    [JsonIgnore] public IEnumerable<ReleaseHighlight> Highlights => Groups.SelectMany(group => group.Highlights);
}

/// <param name="Title">The pill's and the opening story's title, such as "bit Fabric 11 has been released".</param>
/// <param name="Lead">The opening story's line under it.</param>
/// <param name="Cta">The last story's call to action.</param>
public sealed record ReleaseStories(ReleaseText Title, ReleaseText Lead, ReleaseCta Cta);

/// <param name="Url">A page of the site, without its culture, such as /new.</param>
public sealed record ReleaseCta(ReleaseText Text, string Url);

public sealed record ReleaseHighlightGroup(ReleaseText Title, ReleaseHighlight[] Highlights);

/// <param name="Icon">A BitIconName that pictures it.</param>
public sealed record ReleaseHighlight(string Icon, ReleaseText Title, ReleaseText Text);

/// <summary>A text in English and in Persian, which keeps technical terms in English.</summary>
public sealed record ReleaseText(string En, string Fa)
{
    /// <summary>In a language of the notes: en or fa.</summary>
    public string In(string language) => language is "fa" ? Fa : En;
}

/// <summary>release-notes.json, by its camelCase names, forgiving the trailing comma or the comment a hand edit may leave.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(VersionNotes[]))]
internal partial class ReleaseNotesJsonContext : JsonSerializerContext;
