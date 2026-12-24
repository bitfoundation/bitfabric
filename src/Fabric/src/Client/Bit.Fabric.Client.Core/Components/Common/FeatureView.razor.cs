using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Client.Core.Components.Common;

/// <summary>Shows its content to whoever a feature switch lets use it (See <see cref="FeatureSwitches"/>), following sign-in and sign-out.</summary>
public partial class FeatureView
{
    /// <summary>Picks the switch: <c>switches => switches.AiChat</c>.</summary>
    [Parameter, EditorRequired] public Func<FeatureSwitches, FeatureAccess> Access { get; set; } = default!;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Holds the switches as they apply in the user's team. The content stays hidden from a team's member until it is known,
    /// so a feature the team turned off never shows for a moment as the app starts. Whoever is in no team gets the whole app's.
    /// </summary>
    [CascadingParameter] public TenantProfileDto? TenantProfile { get; set; }

    private bool isShown;

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        var user = (await AuthenticationStateTask).User;
        var switches = user.GetTenantId() is { } tenantId
            ? TenantProfile?.Id == tenantId ? TenantProfile.FeatureSwitches : null
            : FeatureSwitches;

        isShown = switches is not null && Access(switches).Allows(user);
    }
}
