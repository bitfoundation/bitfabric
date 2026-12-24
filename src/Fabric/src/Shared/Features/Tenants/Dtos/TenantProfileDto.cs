namespace Bit.Fabric.Shared.Features.Tenants.Dtos;

/// <summary>The settings the clients read that a team may have its own value of, as they apply to the team's members.</summary>
public partial class TenantProfileDto
{
    public Guid Id { get; set; }

    /// <summary>The whole app's switches, narrowed by the team's own.</summary>
    public FeatureSwitches FeatureSwitches { get; set; } = new();
}
