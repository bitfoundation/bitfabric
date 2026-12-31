using Boilerplate.Shared.Features.Attachments;

namespace Boilerplate.Shared.Features.Tenants.Dtos;

[DtoResourceType(typeof(AppStrings))]
public partial class TenantDto
{
    /// <summary>
    /// The tenant's name must match sub domain name restrictions, so the tenant
    /// can get resolved from the sub domain for anonymous requests (See TenantProvider).
    /// <para>
    /// SECURITY: this is a <b>shape</b> check only, and it also runs client-side. It deliberately does not know
    /// which labels are already taken by the deployment itself - the server rejects those separately
    /// (See <c>ReservedTenantNames</c>), because the name is the sub domain resolution key and creating a
    /// tenant is self-service. Do not treat matching this pattern as sufficient.
    /// </para>
    /// </summary>
    public const string NAME_REGEX_PATTERN = "^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$";

    /// <summary>
    /// A tenant's optional custom domain must be a valid host (FQDN with at least one dot, e.g. <c>myapp.com</c>),
    /// with no scheme, port or path, so the tenant can be resolved from the complete request host (See TenantProvider).
    /// Case-insensitive on input; it's stored lowercased by the server.
    /// </summary>
    public const string DOMAIN_REGEX_PATTERN = "^(?=.{1,253}$)([a-zA-Z0-9]([a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\\.)+[a-zA-Z]{2,}$";

    /// <summary>How long a verified domain keeps serving its tenant after its TXT record is found gone.</summary>
    public static readonly TimeSpan DomainRecordGracePeriod = TimeSpan.FromDays(7);

    public const string ACCENT_COLOR_REGEX_PATTERN = "^#[0-9a-fA-F]{6}$";

    public Guid Id { get; set; }

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Name))]
    [MaxLength(63, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [RegularExpression(NAME_REGEX_PATTERN, ErrorMessage = nameof(AppStrings.TenantNameRegexPatternError))]
    public string? Name { get; set; }

    [Display(Name = nameof(AppStrings.Title))]
    [MaxLength(64, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? Title { get; set; }

    [Display(Name = nameof(AppStrings.Domain))]
    [MaxLength(253, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [RegularExpression(DOMAIN_REGEX_PATTERN, ErrorMessage = nameof(AppStrings.TenantDomainRegexPatternError))]
    public string? Domain { get; set; }

    /// <summary>
    /// What the domain's TXT record must hold before the domain serves this tenant. Set by the server whenever the domain changes.
    /// </summary>
    public string? DomainVerificationToken { get; set; }

    /// <summary>
    /// When the server found the TXT record. Until then the domain serves nothing.
    /// </summary>
    public DateTimeOffset? DomainVerifiedOn { get; set; }

    /// <summary>
    /// Since when a verified domain's TXT record is gone; the domain stops serving this tenant <see cref="DomainRecordGracePeriod"/> later.
    /// </summary>
    public DateTimeOffset? DomainRecordMissingSince { get; set; }

    /// <summary>The tenant's logo (See <see cref="GetLogoUrl(Uri)"/>). Read only: set through <c>UploadTenantLogo</c>.</summary>
    public Guid? LogoId { get; set; }

    /// <summary>The app's primary color for the tenant's visitors and users who haven't picked an accent color of their own.</summary>
    [Display(Name = nameof(AppStrings.TenantAccentColor))]
    [MaxLength(7, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [RegularExpression(ACCENT_COLOR_REGEX_PATTERN, ErrorMessage = nameof(AppStrings.TenantAccentColorError))]
    public string? AccentColor { get; set; }

    [Display(Name = nameof(AppStrings.Active))]
    public bool IsActive { get; set; } = true;

    /// <summary>When a closed tenant is deleted with everything in it; null for one that isn't closed. Read only: set through <c>Close</c>.</summary>
    public DateTimeOffset? DeletionOn { get; set; }

    /// <summary>
    /// The current user's membership state for this tenant: <see cref="TenantMembershipStatus.Member"/> when she has
    /// accepted it, <see cref="TenantMembershipStatus.Invited"/> when she has been invited but hasn't accepted yet (See
    /// <c>TenantMembership.AcceptedOn</c>), <see cref="TenantMembershipStatus.Disabled"/> when the tenant disabled her (See
    /// <c>TenantMembership.DisabledOn</c>), and <see cref="TenantMembershipStatus.None"/> when she has no membership row
    /// at all - which only happens for a global admin, who is listed every active tenant whether or not she belongs to it.
    /// Only populated by <c>UserController.GetTenants</c>.
    /// </summary>
    public TenantMembershipStatus CurrentUserMembershipStatus { get; set; }

    /// <summary>
    /// Whether the current user may change this tenant once they are in it: its <see cref="AppFeatures.Management.Tenant_Manage"/>
    /// or <see cref="AppFeatures.Management.AppSettings_Manage"/>. Only populated by <c>UserController.GetTenants</c>.
    /// </summary>
    public bool CanCurrentUserEdit { get; set; }

    /// <summary>
    /// For whoever may close this tenant and open it again, one of its admins or a global admin, how many days it waits for that
    /// before it is deleted; null for everyone else. Only populated by <c>UserController.GetTenants</c> and
    /// <c>TenantController.GetCurrentTenant</c>.
    /// </summary>
    public int? ClosingDays { get; set; }

    public long Version { get; set; }

    [JsonIgnore]
    public string? DisplayName => string.IsNullOrWhiteSpace(Title) ? Name : Title;

    public string? GetLogoUrl(Uri absoluteServerAddress) => LogoUrlOf(LogoId, absoluteServerAddress);

    public static string? LogoUrlOf(Guid? logoId, Uri absoluteServerAddress)
    {
        return logoId is null ? null : new Uri(absoluteServerAddress, $"api/v1/Attachment/GetAttachment/{logoId}/{AttachmentKind.TenantLogo}").ToString();
    }

    /// <summary>
    /// Where the TXT record that proves the domain is the tenant's goes: under the domain, with a leading underscore so it
    /// never clashes with the domain's own records.
    /// </summary>
    public string? GetDomainVerificationRecordName() => string.IsNullOrWhiteSpace(Domain) ? null : DomainVerificationRecordNameOf(Domain);

    public static string DomainVerificationRecordNameOf(string domain) => $"_app-verification.{domain.Trim().ToLowerInvariant()}";
}
