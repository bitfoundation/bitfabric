namespace Bit.Fabric.Shared.Infrastructure.Services;

public class AppRoles
{
    /// <summary>
    /// Has all features <see cref="AppFeatures"/> automatically assigned (See IAuthTokenProvider.ReadClaims and AppJwtSecureDataFormat.Unprotect).
    /// </summary>
    public const string GlobalAdmin = "g-admin";

    /// <summary>
    /// Each tenant has its own role named t-admin (Scoped by Role's TenantId).
    /// Has the features returned by <see cref="AppFeatures.GetTenantAdminFeatures"/> automatically assigned (See <see cref="AppFeatures.GetRoleImpliedFeatures"/>).
    /// </summary>
    public const string TenantAdmin = "t-admin";


    /// <summary>
    /// Every new member joins it, so what it gives, every member gets.
    /// </summary>
    public const string Members = "members";

    /// <summary>
    /// Roles the system itself depends on, so they may not be renamed or deleted.
    /// <see cref="Members"/> is included because a team's invitees are assigned to it by name
    /// (See UserManagerExtensions.AssignMembersRole).
    /// A name in other capitals is the same one to some databases.
    /// </summary>
    public static bool IsBuiltInRole(string name)
    {
        return name.ToLowerInvariant() is GlobalAdmin
            or TenantAdmin
            or Members
            ;
    }
}
