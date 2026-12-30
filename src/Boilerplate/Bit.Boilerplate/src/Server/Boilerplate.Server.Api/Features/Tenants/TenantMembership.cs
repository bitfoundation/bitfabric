namespace Boilerplate.Server.Api.Features.Tenants;

/// <summary>
/// A user can have many tenants and a tenant can have many users.
/// </summary>
public partial class TenantMembership
{
    public Guid Id { get; set; }

    public Guid TenantId { get; set; }

    [ForeignKey(nameof(TenantId))]
    public Tenant? Tenant { get; set; }

    public Guid UserId { get; set; }

    [ForeignKey(nameof(UserId))]
    public User? User { get; set; }

    /// <summary>
    /// The email or phone number the open invitation was sent to, as the inviter typed it: until the user joins, all the tenant sees of them.
    /// Null once they joined.
    /// </summary>
    [MaxLength(256)]
    public string? InvitedAs { get; set; }

    /// <summary>
    /// Null means the user has been invited to the tenant, but has not accepted the invitation yet (or has left the tenant).
    /// It gets set the first time the user switches into the tenant, and it's set upfront for the user who has created the tenant.
    /// </summary>
    public DateTimeOffset? AcceptedOn { get; set; }

    /// <summary>
    /// When the user last switched into the tenant, so the next sign-in goes back to it (See TenantMembershipExtensions.SelectTenantToEnter).
    /// </summary>
    public DateTimeOffset? LastUsedOn { get; set; }

    /// <summary>
    /// Null means the user may use the tenant. A disabled member keeps their place on its Users page, but can't sign or switch into it,
    /// nor leave it, until it enables them again (See UserManagementController.Disable). <see cref="User.DisabledOn"/> is the whole account's.
    /// </summary>
    public DateTimeOffset? DisabledOn { get; set; }
}
