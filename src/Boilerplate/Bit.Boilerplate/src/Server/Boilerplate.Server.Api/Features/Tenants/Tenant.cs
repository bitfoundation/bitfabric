using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Server.Api.Features.Tenants;

public partial class Tenant
{
    public Guid Id { get; set; }

    /// <summary>
    /// Unique name that must match sub domain name restrictions (See <see cref="TenantDto.NAME_REGEX_PATTERN"/>),
    /// so the tenant can be resolved from the sub domain for anonymous requests (See TenantProvider).
    /// </summary>
    [Required, MaxLength(63)]
    public string? Name { get; set; }

    [MaxLength(64)]
    public string? Title { get; set; }

    public string? DisplayName => string.IsNullOrWhiteSpace(Title) ? Name : Title;

    /// <summary>
    /// Optional custom/vanity host (e.g. <c>myapp.com</c>) that resolves to this tenant for anonymous requests once its
    /// owner proves it is theirs (See <see cref="DomainVerifiedOn"/>).
    /// Unlike <see cref="Name"/> (matched against the request's sub domain), this is matched against the complete request
    /// host and takes precedence over the sub domain match (See <see cref="TenantDto.DOMAIN_REGEX_PATTERN"/> and TenantProvider).
    /// Stored as a lowercase host with no scheme/port. Several tenants may claim a domain; only one can verify it.
    /// </summary>
    [MaxLength(253)]
    public string? Domain { get; set; }

    /// <summary>
    /// What the TXT record at <see cref="TenantDto.GetDomainVerificationRecordName"/> must hold before <see cref="Domain"/>
    /// serves this tenant. A new one is made whenever the domain changes, so a token published for an earlier claim proves nothing.
    /// </summary>
    [MaxLength(64), NotAudited]
    public string? DomainVerificationToken { get; set; }

    /// <summary>
    /// When the TXT record was found. Only a verified domain resolves to this tenant, and it is then trusted the way a
    /// <c>TrustedOrigins</c> entry is (See TenantProvider.IsVerifiedDomain): without the check, a tenant could take another
    /// tenant's sub domain, or any host it doesn't own, along with that host's anonymous traffic.
    /// </summary>
    public DateTimeOffset? DomainVerifiedOn { get; set; }

    /// <summary>
    /// When the daily check first found the verified domain's TXT record gone (See <see cref="TenantDomainsCheckJobRunner"/>); null while it is there.
    /// </summary>
    [NotAudited]
    public DateTimeOffset? DomainRecordMissingSince { get; set; }

    /// <summary>
    /// The tenant's logo, shown in place of the app's own. An attachment under an id of its own, new with each upload, so
    /// no cache holds an old one under the address of the new (See AttachmentController.UploadTenantLogo).
    /// </summary>
    public Guid? LogoId { get; set; }

    /// <summary>The tenant's brand color, such as <c>#0065ef</c>: the app's primary color for whoever hasn't picked an accent color of their own.</summary>
    [MaxLength(7)]
    public string? AccentColor { get; set; }

    /// <summary>
    /// Inactive tenants can't be signed into / switched into.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>When a closed tenant is deleted with everything in it; null for one that isn't closed (See <see cref="TenantClosing"/>).</summary>
    public DateTimeOffset? DeletionOn { get; set; }

    /// <summary>When its admins were told again that the deletion is near.</summary>
    [NotAudited]
    public DateTimeOffset? DeletionReminderSentOn { get; set; }

    public long Version { get; set; }

    public List<TenantMembership> Memberships { get; set; } = [];
}
