namespace Boilerplate.Shared.Features.Identity.Dtos;

public partial class UserRoleDto
{
    public Guid RoleId { get; set; }

    public Guid UserId { get; set; }

    /// <summary>Whether the user is to be in the group or out of it.</summary>
    public bool IsInRole { get; set; }
}
