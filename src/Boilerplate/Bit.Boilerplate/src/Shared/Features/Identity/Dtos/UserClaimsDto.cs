namespace Boilerplate.Shared.Features.Identity.Dtos;

/// <summary>What a user holds on the Users page's Features and Quota tabs.</summary>
[DtoResourceType(typeof(AppStrings))]
public partial class UserClaimsDto
{
    /// <summary>The user's own features and quotas.</summary>
    public List<ClaimDto> Claims { get; set; } = [];

    /// <summary>The features and quotas the user gets from their user groups.</summary>
    public List<UserGroupClaimDto> GroupClaims { get; set; } = [];
}

[DtoResourceType(typeof(AppStrings))]
public partial class UserGroupClaimDto
{
    public string? RoleName { get; set; }

    public string? ClaimType { get; set; }

    public string? ClaimValue { get; set; }
}
