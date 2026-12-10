using Microsoft.AspNetCore.Components;

namespace Bit.Cli.Extension.Components;

public partial class SidePage
{
    [Inject] private WorkbenchFinder Finder { get; set; } = default!;

    /// <summary>The Workbench leads the side bar once the project has one, running or not, since it's what the user comes back for.</summary>
    private bool workbenchFirst;

    protected override void OnInitialized()
    {
        base.OnInitialized();
        workbenchFirst = Finder.HasAny();
    }
}
