//+:cnd:noEmit
namespace Boilerplate.Shared.Features.Tenants.Dtos;

/// <summary>
/// What a tenant's visitors and users see of it: its brand, and the settings the clients read that a tenant may have its own
/// value of. Anyone who opens the tenant's host reads it, so it holds nothing private.
/// </summary>
public partial class TenantProfileDto
{
    public Guid Id { get; set; }

    /// <summary><inheritdoc cref="TenantDto.DisplayName"/></summary>
    public string? DisplayName { get; set; }

    /// <summary><inheritdoc cref="TenantDto.LogoId"/></summary>
    public Guid? LogoId { get; set; }

    /// <summary><inheritdoc cref="TenantDto.AccentColor"/></summary>
    public string? AccentColor { get; set; }

    //#if (signalR == true)
    /// <summary><inheritdoc cref="SharedSettings.AssistantName"/></summary>
    public string? AssistantName { get; set; }

    //#endif
    /// <summary>The switches as they apply in this tenant: the whole app's, narrowed by its own.</summary>
    public FeatureSwitches FeatureSwitches { get; set; } = new();

    public string? GetLogoUrl(Uri absoluteServerAddress) => TenantDto.LogoUrlOf(LogoId, absoluteServerAddress);
}
