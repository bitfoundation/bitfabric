namespace Bit.Fabric.Shared.Features.Growth.Dtos;

// The growth page's Projects tab: the projects behind its counts, one at a time, for global admins only.

/// <summary>A page of the projects made in a period, newest first.</summary>
public partial class GrowthProjectsDto
{
    /// <summary>How many projects a page holds.</summary>
    public const int PageSize = 24;

    public GrowthProjectDto[] Projects { get; set; } = [];

    /// <summary>The projects made in the period, every page together: the period's projects made on the Overview tab.</summary>
    public int Total { get; set; }

    /// <summary>Older projects are left, which the next page, skipping these, brings.</summary>
    public bool HasMore { get; set; }
}

/// <summary>Where a project stands today.</summary>
public enum GrowthProjectStatus
{
    /// <summary>Its Trial still runs and no team holds a License for it.</summary>
    Trial = 0,

    /// <summary>Its Trial ended and no team holds a License for it.</summary>
    TrialEnded = 1,

    /// <summary>A team holds a License for it.</summary>
    Licensed = 2
}

/// <summary>
/// One project as the growth page counts it: a codebase, known by the id in its bit.json, with its Trial or, with none, its
/// first License.
/// </summary>
public partial class GrowthProjectDto
{
    /// <summary>The id in its bit.json.</summary>
    public Guid Id { get; set; }

    /// <summary>The name bit new gave it, or the one its first License names when it had no Trial.</summary>
    public string? Name { get; set; }

    /// <summary>When bit Fabric first heard of it: its Trial, or its first License when it had none.</summary>
    public DateTimeOffset MadeOn { get; set; }

    public GrowthProjectStatus Status { get; set; }

    /// <summary>When its Trial ends or ended; null when it had none.</summary>
    public DateTimeOffset? TrialEndsOn { get; set; }

    /// <summary>When it got its first License, from any team; null while it has none.</summary>
    public DateTimeOffset? LicensedOn { get; set; }

    /// <summary>The teams that hold a License for it, the first to license it first.</summary>
    public string[] Teams { get; set; } = [];

    /// <summary>
    /// The bit Boilerplate options it was made with, as its Trial, or with none its first License that has them, kept them,
    /// unless its bit CLI's telemetry was off; null otherwise.
    /// </summary>
    public Dictionary<string, string>? Options { get; set; }

    /// <summary>The bit CLI version its Trial, or with none its first License, came from; null when that didn't say.</summary>
    public string? CliVersion { get; set; }

    /// <summary>Its bit Boilerplate version, as its Trial, or with none its first License, named it.</summary>
    public string? TemplateVersion { get; set; }

    /// <summary>The two-letter code of the country its Trial, or the License its options came from, was asked from, kept only with <see cref="Options"/>.</summary>
    public string? Country { get; set; }
}
