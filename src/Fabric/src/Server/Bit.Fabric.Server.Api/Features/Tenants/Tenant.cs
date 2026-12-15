using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Server.Api.Features.Tenants;

public partial class Tenant
{
    public Guid Id { get; set; }

    /// <summary>
    /// The team's unique short name (See <see cref="TenantDto.NAME_REGEX_PATTERN"/>). A team answers on no host of its own:
    /// a signed-in user's team comes from their token, and an anonymous request gets the fallback team (See TenantProvider).
    /// </summary>
    [Required, MaxLength(63)]
    public string? Name { get; set; }

    [MaxLength(64)]
    public string? Title { get; set; }

    public string? DisplayName => string.IsNullOrWhiteSpace(Title) ? Name : Title;

    /// <summary>
    /// The team's logo, which its status pages show in place of the app's icon. An attachment under an id of its own, never
    /// the team's, as public pages show it (See AttachmentController.UploadTeamLogo).
    /// </summary>
    public Guid? LogoId { get; set; }

    /// <summary>The team's brand color, such as <c>#0065ef</c>, which its status pages take as their accent.</summary>
    [MaxLength(7)]
    public string? AccentColor { get; set; }

    /// <summary>The team's own website, which the logo on its status pages leads to.</summary>
    [MaxLength(200)]
    public string? WebsiteUrl { get; set; }

    /// <summary>
    /// Inactive tenants can't be signed into / switched into.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public long Version { get; set; }

    public List<TenantMembership> Memberships { get; set; } = [];
}
