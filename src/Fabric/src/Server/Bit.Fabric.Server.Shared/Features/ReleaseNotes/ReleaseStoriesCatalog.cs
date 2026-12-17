using Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;

namespace Bit.Fabric.Server.Shared.Features.ReleaseNotes;

/// <summary>
/// The stories the site's "New" pill opens on the home page and /new (bitfabric-internal/specs/home-page.md, "The release
/// notes"): the most important things of a major version, from its first release through the newest prerelease, in order of
/// importance, in release-stories.json next to this file, kept apart from each version's notes, which stay for the release
/// pages and GetBitFabricReleases. The founder picks them; a release doesn't change them.
/// </summary>
public static class ReleaseStoriesCatalog
{
    public static ReleaseStories Stories { get; } = Read();

    private static ReleaseStories Read()
    {
        using var stream = typeof(ReleaseStoriesCatalog).Assembly.GetManifestResourceStream("ReleaseNotes/release-stories.json")
            ?? throw new InvalidOperationException("ReleaseNotes/release-stories.json isn't embedded in Server.Shared.");

        return JsonSerializer.Deserialize(stream, ReleaseStoriesJsonContext.Default.ReleaseStories)
            ?? throw new InvalidOperationException("ReleaseNotes/release-stories.json holds no stories.");
    }

    /// <summary>The stories in a language or culture name, as the api gives them.</summary>
    public static ReleaseStoriesDto ToDto(string? language)
    {
        var lang = ReleaseNotesCatalog.LanguageOf(language);

        return new()
        {
            Major = Stories.Major,
            Language = lang,
            Title = Stories.Title.In(lang),
            Lead = Stories.Lead.In(lang),
            CtaText = Stories.Cta.Text.In(lang),
            CtaUrl = Stories.Cta.Url,
            Stories = [.. Stories.Stories.Select(story => new ReleaseStoryDto
            {
                Group = story.Group.In(lang),
                Icon = story.Icon,
                Title = story.Title.In(lang),
                Text = story.Text.In(lang)
            })]
        };
    }
}

/// <param name="Major">The major version they are about, such as 11, which their badge shows.</param>
/// <param name="Title">The pill's and the opening story's title.</param>
/// <param name="Lead">The opening story's line under it.</param>
/// <param name="Cta">The last story's call to action.</param>
/// <param name="Stories">A story each, in the order they show.</param>
public sealed record ReleaseStories(int Major, ReleaseText Title, ReleaseText Lead, ReleaseCta Cta, ReleaseStory[] Stories);

/// <param name="Url">A page of the site, without its culture, such as /new.</param>
public sealed record ReleaseCta(ReleaseText Text, string Url);

/// <param name="Group">The label above it, such as "In your app".</param>
/// <param name="Icon">A BitIconName that pictures it.</param>
public sealed record ReleaseStory(ReleaseText Group, string Icon, ReleaseText Title, ReleaseText Text);

/// <summary>release-stories.json, by its camelCase names, forgiving the trailing comma or the comment a hand edit may leave.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(ReleaseStories))]
internal partial class ReleaseStoriesJsonContext : JsonSerializerContext;
