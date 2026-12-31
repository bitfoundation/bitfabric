namespace Boilerplate.Shared.Features.Identity.Dtos;

[DtoResourceType(typeof(AppStrings))]
public partial class SendNotificationToRoleDto
{
    public Guid RoleId { get; set; }

    /// <summary>A push notification takes about 4 KB in all, and a character up to 3 bytes.</summary>
    public const int MaxMessageLength = 1_000;

    [MaxLength(MaxMessageLength, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? Message { get; set; }

    /// <summary>
    /// The page to be opened when the notification is clicked.
    /// </summary>
    public string? PageUrl { get; set; }
}
