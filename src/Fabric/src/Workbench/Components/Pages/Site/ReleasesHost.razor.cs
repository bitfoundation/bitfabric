namespace Bit.Fabric.Workbench.Components.Pages.Site;

public partial class ReleasesHost
{
    /// <summary>The sample version the Page switch picks; none lists every version.</summary>
    private string? Version => PageOf(ReleasesKey) switch
    {
        ReleasePage => WorkbenchReleaseNotesController.Release.Version,
        PrereleasePage => WorkbenchReleaseNotesController.Prerelease.Version,
        _ => null
    };
}
