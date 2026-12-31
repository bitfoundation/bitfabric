//+:cnd:noEmit
namespace Boilerplate.Shared.Infrastructure.Services;

public class AppRoles
{
    /// <summary>
    /// Has all features <see cref="AppFeatures"/> automatically assigned (See IAuthTokenProvider.ReadClaims and AppJwtSecureDataFormat.Unprotect).
    /// </summary>
    public const string GlobalAdmin = "g-admin";

    //#if (multitenant == true)
    /// <summary>
    /// Each tenant has its own role named t-admin (Scoped by Role's TenantId).
    /// Has the features returned by <see cref="AppFeatures.GetTenantAdminFeatures"/> automatically assigned (See <see cref="AppFeatures.GetRoleImpliedFeatures"/>).
    /// </summary>
    public const string TenantAdmin = "t-admin";
    //#endif


    /// <summary>
    /// Every new member joins it, so what it gives, every member gets.
    /// </summary>
    public const string Members = "members";

    /// <summary>
    /// An example of a group whose members get more than the app-wide defaults: longer voice calls, more privileged sessions. Seeded, not built in.
    /// </summary>
    public const string Premium = "premium";

    /// <summary>
    /// An example of a group that gets a feature before everyone. Seeded, not built in.
    /// </summary>
    public const string EarlyAdopters = "early-adopters";

    /// <summary>
    /// Roles the system itself depends on, so they may not be renamed or deleted.
    /// <see cref="Members"/> is included because new accounts are assigned to it by name during sign-up
    /// (See UserManagerExtensions.CreateUserWithMembersRole).
    /// A name in other capitals is the same one to some databases.
    /// </summary>
    public static bool IsBuiltInRole(string name)
    {
        return name.ToLowerInvariant() is GlobalAdmin
            //#if (multitenant == true)
            or TenantAdmin
            //#endif
            or Members
            ;
    }
}
