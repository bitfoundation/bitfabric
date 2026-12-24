//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Common;

/// <summary>Shows its content to whoever a feature switch lets use it (See <see cref="FeatureSwitches"/>), following sign-in and sign-out.</summary>
public partial class FeatureView
{
    /// <summary>Picks the switch: <c>switches => switches.AiChat</c>.</summary>
    [Parameter, EditorRequired] public Func<FeatureSwitches, FeatureAccess> Access { get; set; } = default!;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    //#if (multitenant == true)
    /// <summary>
    /// Holds the switches as they apply in the current tenant. The content stays hidden until it is known, so a feature the
    /// tenant turned off never shows for a moment as the app starts.
    /// </summary>
    [CascadingParameter] public TenantProfileDto? TenantProfile { get; set; }
    //#endif

    private bool isShown;

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        var switches = FeatureSwitches;
        //#if (multitenant == true)
        if (TenantProfile is null)
        {
            isShown = false;
            return;
        }

        switches = TenantProfile.FeatureSwitches;
        //#endif

        isShown = Access(switches).Allows((await AuthenticationStateTask).User);
    }
}
