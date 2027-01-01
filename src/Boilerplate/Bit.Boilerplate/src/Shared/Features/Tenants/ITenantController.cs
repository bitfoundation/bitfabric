using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Shared.Features.Tenants;

/// <summary>
/// Manages the tenant the user is currently signed into (See <see cref="ITenantManagementController"/> for global admin's tenants management).
/// </summary>
[Route("api/v1/[controller]/[action]/"), AuthorizedApi]
public interface ITenantController : IAppController
{
    /// <summary>
    /// Returns the tenant the user is currently signed into, or null if the user doesn't belong to any tenant yet.
    /// </summary>
    [HttpGet]
    Task<TenantDto?> GetCurrentTenant(CancellationToken cancellationToken);

    /// <summary>
    /// Returns what the current tenant's visitors and users see of it, whether or not they are signed in: the tenant the user
    /// is signed into, else the one the host belongs to.
    /// </summary>
    [HttpGet]
    Task<TenantProfileDto> GetProfile(CancellationToken cancellationToken);

    /// <summary>
    /// Creates a new tenant, its t-admin role and assigns the current user to it, so she can switch into it afterwards.
    /// </summary>
    [HttpPost]
    Task<TenantDto> Create(TenantDto request, CancellationToken cancellationToken);

    /// <summary>
    /// <inheritdoc cref="AppFeatures.Management.Tenant_Manage"/>
    /// </summary>
    [HttpPut]
    Task<TenantDto> Update(TenantDto request, CancellationToken cancellationToken);

    /// <summary>
    /// Closes a tenant the user is an admin of, or any for a global admin: nobody enters it from then on, and it is deleted with
    /// everything in it at <see cref="TenantDto.DeletionOn"/> unless it is opened again.
    /// </summary>
    [HttpPost]
    Task<TenantDto> Close(CloseTenantRequestDto request, CancellationToken cancellationToken);

    /// <summary>
    /// Opens a closed tenant again, for whoever may close it.
    /// </summary>
    [HttpPost("{id}")]
    Task<TenantDto> OpenAgain(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Looks up the TXT record that proves the current tenant's domain is its own (See <see cref="TenantDto.GetDomainVerificationRecordName"/>),
    /// and once found, the domain serves the tenant.
    /// </summary>
    [HttpPost]
    Task<TenantDto> VerifyDomain(CancellationToken cancellationToken);

    /// <summary>
    /// Finds or creates the user by email/phone number, invites it to the current tenant and sends an invitation email/sms to her,
    /// again when she is invited already or has left the tenant.
    /// </summary>
    [HttpPost]
    Task InviteUser(InviteUserToTenantRequestDto request, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the current tenant's invitations that aren't accepted, those of people who left it included.
    /// </summary>
    [HttpGet]
    Task<List<TenantInvitationDto>> GetInvitations(CancellationToken cancellationToken);

    /// <summary>
    /// Takes an invitation to the current tenant back, as long as it isn't accepted.
    /// </summary>
    [HttpDelete("{userId}")]
    Task TakeInvitationBack(Guid userId, CancellationToken cancellationToken);
}
