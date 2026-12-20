namespace Bit.Fabric.LandingPage.Client.Infrastructure.Api;

// [mirror] the api's release notes DTOs - keep in sync with:
// - src/Shared/Features/ReleaseNotes/Dtos/ReleaseNotesDtos.cs

/// <summary>A version of bit Fabric that has release notes.</summary>
public class ReleaseVersionDto
{
    /// <summary>As bit.json records it: 11.0.0, or 11.0.0-pre-26 for a prerelease.</summary>
    public string Version { get; set; } = default!;

    public DateOnly ReleasedOn { get; set; }

    public bool IsPrerelease { get; set; }
}

/// <summary>A version's release notes: its highlights, grouped, in one language.</summary>
public class ReleaseNotesDto : ReleaseVersionDto
{
    /// <summary>en or fa.</summary>
    public string Language { get; set; } = "en";

    /// <summary>The highlights as Markdown: a <c>###</c> heading per group, then a <c>- **Title**: text</c> line per highlight.</summary>
    public string Highlights { get; set; } = default!;

    public List<ReleaseHighlightGroupDto> Groups { get; set; } = [];
}

/// <summary>The stories the site's "New" pill opens: the most important things of a major version.</summary>
public class ReleaseStoriesDto
{
    public int Major { get; set; }

    public string Language { get; set; } = "en";

    public string Title { get; set; } = default!;

    public string Lead { get; set; } = default!;

    public string CtaText { get; set; } = default!;

    /// <summary>The page it leads to, without a culture, such as /new.</summary>
    public string CtaUrl { get; set; } = default!;

    public List<ReleaseStoryDto> Stories { get; set; } = [];
}

public class ReleaseStoryDto : ReleaseHighlightDto
{
    public string Group { get; set; } = default!;
}

public class ReleaseHighlightGroupDto
{
    public string Title { get; set; } = default!;

    public List<ReleaseHighlightDto> Highlights { get; set; } = [];
}

public class ReleaseHighlightDto
{
    /// <summary>A BitIconName that pictures it.</summary>
    public string Icon { get; set; } = default!;

    public string Title { get; set; } = default!;

    public string Text { get; set; } = default!;
}
