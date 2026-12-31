//+:cnd:noEmit
namespace Boilerplate.Shared.Features.Identity.Dtos;

/// <summary>What a user holds on the Users page: their user groups, features and quotas.</summary>
[DtoResourceType(typeof(AppStrings))]
public partial class UserClaimsDto
{
    public List<RoleDto> Groups { get; set; } = [];

    /// <summary>The user's own features and quotas.</summary>
    public List<ClaimDto> Claims { get; set; } = [];

    /// <summary>The features and quotas the user gets from their user groups.</summary>
    public List<UserGroupClaimDto> GroupClaims { get; set; } = [];
    //#if (multitenant == true)

    /// <summary>Whether the user is in the current tenant, whose features only its members are given.</summary>
    public bool IsInTenant { get; set; } = true;
    //#endif
}

[DtoResourceType(typeof(AppStrings))]
public partial class UserGroupClaimDto
{
    public string? RoleName { get; set; }

    public string? ClaimType { get; set; }

    public string? ClaimValue { get; set; }
}
