namespace Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;

// bit Fabric's release notes (bitfabric-internal/specs/home-page.md, "The release notes"): each version's highlights in plain
// words, for a visitor who isn't a developer, in English and Persian. The server keeps them (See ReleaseNotesCatalog); the
// site's stories and pages, and the docs MCP server's GetBitFabricReleaseNotes tool, read them from there.

/// <summary>A version of bit Fabric that has release notes.</summary>
public partial class ReleaseVersionDto
{
    /// <summary>As bit.json records it: 11.0.0, or 11.0.0-pre-26 for a prerelease.</summary>
    public string Version { get; set; } = default!;

    /// <summary>The day it was published.</summary>
    public DateOnly ReleasedOn { get; set; }

    public bool IsPrerelease { get; set; }
}

/// <summary>A version's release notes: its highlights, grouped, in one language.</summary>
public partial class ReleaseNotesDto : ReleaseVersionDto
{
    /// <summary>The language the highlights are in: en or fa.</summary>
    public string Language { get; set; } = "en";

    /// <summary>What the site's stories show around the highlights; a stable version has it.</summary>
    public ReleaseStoriesDto? Stories { get; set; }

    /// <summary>The highlights as Markdown: a <c>###</c> heading per group, then a <c>- **Title**: text</c> line per highlight.</summary>
    public string Highlights { get; set; } = default!;

    /// <summary>The same highlights, by group, for a page or the stories to lay out.</summary>
    public List<ReleaseHighlightGroupDto> Groups { get; set; } = [];
}

/// <summary>
/// The stories' frame around the highlights: the pill's and the opening story's title and line, and the last story's call to
/// action, so the stories look the same whichever version they show.
/// </summary>
public partial class ReleaseStoriesDto
{
    /// <summary>Such as "bit Fabric 11 has been released".</summary>
    public string Title { get; set; } = default!;

    public string Lead { get; set; } = default!;

    /// <summary>Such as "Start my project".</summary>
    public string CtaText { get; set; } = default!;

    /// <summary>The page it leads to, without a culture, such as /new.</summary>
    public string CtaUrl { get; set; } = default!;
}

/// <summary>Highlights that belong together, such as those for going live.</summary>
public partial class ReleaseHighlightGroupDto
{
    public string Title { get; set; } = default!;

    public List<ReleaseHighlightDto> Highlights { get; set; } = [];
}

/// <summary>One thing a version brings, said in a title and a line.</summary>
public partial class ReleaseHighlightDto
{
    /// <summary>A BitIconName that pictures it.</summary>
    public string Icon { get; set; } = default!;

    public string Title { get; set; } = default!;

    public string Text { get; set; } = default!;
}
