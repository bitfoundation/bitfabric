using Bit.Fabric.Shared.Features.Attachments;

namespace Bit.Fabric.Shared.Features.Tenants.Dtos;

[DtoResourceType(typeof(AppStrings))]
public partial class TenantDto
{
    /// <summary>The team's unique short name: lowercase letters, digits and hyphens.</summary>
    public const string NAME_REGEX_PATTERN = "^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$";

    public const string ACCENT_COLOR_REGEX_PATTERN = "^#[0-9a-fA-F]{6}$";

    public const string WEBSITE_REGEX_PATTERN = "^https://[^\\s/?#]+\\.[^\\s]+$";

    public Guid Id { get; set; }

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Name))]
    [MaxLength(63, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [RegularExpression(NAME_REGEX_PATTERN, ErrorMessage = nameof(AppStrings.TenantNameRegexPatternError))]
    public string? Name { get; set; }

    [Display(Name = nameof(AppStrings.Title))]
    [MaxLength(64, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? Title { get; set; }

    /// <summary>The team's logo, served as an attachment (<c>api/v1/Attachment/GetAttachment/{LogoId}/TeamLogo</c>). Read only: set through <c>UploadTeamLogo</c>.</summary>
    public Guid? LogoId { get; set; }

    [Display(Name = nameof(AppStrings.TeamAccentColor))]
    [MaxLength(7, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [RegularExpression(ACCENT_COLOR_REGEX_PATTERN, ErrorMessage = nameof(AppStrings.TeamAccentColorError))]
    public string? AccentColor { get; set; }

    [Display(Name = nameof(AppStrings.TeamWebsite))]
    [MaxLength(200, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [RegularExpression(WEBSITE_REGEX_PATTERN, ErrorMessage = nameof(AppStrings.TeamWebsiteError))]
    public string? WebsiteUrl { get; set; }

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

    public string? GetLogoUrl(Uri absoluteServerAddress)
        => LogoId is { } id ? new Uri(absoluteServerAddress, $"api/v1/Attachment/GetAttachment/{id}/{AttachmentKind.TeamLogo}").ToString() : null;
}
