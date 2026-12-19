using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;

/// <summary>What the visitor will get, in plain words, and what the setup takes: the download, the time and the disk space.</summary>
public partial class NewProjectSummary
{
    /// <summary>False shows only the estimate, for a bar too small for the list.</summary>
    [Parameter] public bool ShowsList { get; set; } = true;

    /// <summary>The look's line around {0}, where the look's name goes, so the name keeps its Latin digits in Persian.</summary>
    private string[] LookParts => Localizer[nameof(LandingStrings.NewProjectSummaryLook)].Value.Split("{0}");
}
