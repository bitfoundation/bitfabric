namespace Boilerplate.Shared.Features.Tenants.Dtos;

/// <summary>Someone who isn't in the tenant and may enter it by themselves.</summary>
public partial class TenantInvitationDto
{
    public Guid UserId { get; set; }

    public string? DisplayName { get; set; }

    /// <summary>They were in the tenant and left it, which keeps their invitation (See <c>UserController.LeaveTenant</c>).</summary>
    public bool HasLeft { get; set; }
}
