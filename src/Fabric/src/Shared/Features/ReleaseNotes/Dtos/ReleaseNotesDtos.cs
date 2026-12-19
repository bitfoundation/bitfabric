// [mirror] the api's release notes DTOs - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Infrastructure/Api/ReleaseNotesDtos.cs
namespace Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;

// bit Fabric's release notes (bitfabric-internal/specs/home-page.md, "The release notes"): each version's highlights in plain
// words, for a visitor who isn't a developer, in English and Persian. The server keeps them (See ReleaseNotesCatalog); the
// site's stories and pages, and the GetBitFabricReleases MCP tool, read them from there.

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

    /// <summary>The highlights as Markdown: a <c>###</c> heading per group, then a <c>- **Title**: text</c> line per highlight.</summary>
    public string Highlights { get; set; } = default!;

    /// <summary>The same highlights, by group, for a page or the stories to lay out.</summary>
    public List<ReleaseHighlightGroupDto> Groups { get; set; } = [];
}

/// <summary>
/// The stories the site's "New" pill opens: the most important things of a major version, from several of its releases, in
/// order of importance, with the pill's and the opening story's title and line and the last story's call to action.
/// </summary>
public partial class ReleaseStoriesDto
{
    /// <summary>The major version they are about, such as 11, which their badge shows.</summary>
    public int Major { get; set; }

    /// <summary>The language they are in: en or fa.</summary>
    public string Language { get; set; } = "en";

    /// <summary>Such as "bit Fabric 11.2 has been released".</summary>
    public string Title { get; set; } = default!;

    public string Lead { get; set; } = default!;

    /// <summary>Such as "Start my project".</summary>
    public string CtaText { get; set; } = default!;

    /// <summary>The page it leads to, without a culture, such as /new.</summary>
    public string CtaUrl { get; set; } = default!;

    /// <summary>A story each, in the order they show.</summary>
    public List<ReleaseStoryDto> Stories { get; set; } = [];
}

/// <summary>One story: a highlight, with the label of the group it belongs to.</summary>
public partial class ReleaseStoryDto : ReleaseHighlightDto
{
    /// <summary>Such as "In your app".</summary>
    public string Group { get; set; } = default!;
}

/// <summary>Highlights that belong together, such as those for going live.</summary>
public partial class ReleaseHighlightGroupDto
{
    public string Title { get; set; } = default!;

    public List<ReleaseHighlightDto> Highlights { get; set; } = [];
}

/// <summary>
/// The NuGet packages a bit Boilerplate version brings into a project, direct and transitive, each at the highest version the
/// projects made with that version restore, per .NET version (net10.0, net11.0). bit outdated moves the packages a project
/// got from bit Boilerplate no higher than these: the versions bit Fabric and the demos ran, so a newer one comes with the
/// next bit Boilerplate, through template-diff (bitfabric-internal/specs/home-page.md, "The release notes").
/// </summary>
public partial class PackageCapsDto
{
    /// <summary>The bit Boilerplate version, as bit.json records it.</summary>
    public string Version { get; set; } = default!;

    /// <summary>By .NET version, each package's name and the highest version it may move to.</summary>
    public Dictionary<string, Dictionary<string, string>> Frameworks { get; set; } = [];
}

/// <summary>One thing a version brings, said in a title and a line.</summary>
public partial class ReleaseHighlightDto
{
    /// <summary>A BitIconName that pictures it.</summary>
    public string Icon { get; set; } = default!;

    public string Title { get; set; } = default!;

    public string Text { get; set; } = default!;
}
