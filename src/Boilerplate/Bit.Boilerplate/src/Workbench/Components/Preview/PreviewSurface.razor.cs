//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Workbench.Components.Preview;

/// <summary>
/// A page as the app shows it: inside the app's chrome, or bare when the scenario turns the chrome off. A page that isn't the app's has no chrome at all.
/// </summary>
public partial class PreviewSurface
{
    [Parameter] public WorkbenchPageInfo Page { get; set; } = default!;

    /// <summary>Draws the device's status bar over the top safe area, for previews of handheld devices.</summary>
    [Parameter] public bool ShowStatusBar { get; set; }
    //#if (multitenant == true)

    [AutoInject] private Boilerplate.Client.Core.ClientCoreSettings settings = default!;

    /// <summary>The app's own brand and the whole app's switches, without which the app's components hide what a tenant may turn off.</summary>
    private TenantProfileDto TenantProfile => field ??= new() { FeatureSwitches = settings.FeatureSwitches };
    //#endif
}
