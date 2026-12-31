//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Management.Data;

/// <summary>
/// The users and user groups the Users and Roles pages manage: the demo users a view signs in as (See WorkbenchDemoUsers),
/// the people of the activity log, and the app's own groups with the features and quotas each gives.
/// </summary>
public static class ManagementSamples
{
    public static Guid RoleId(int number) => new(number, 0, 0, [0, 0, 0, 0, 0, 0, 0, 6]);

    /// <summary>Each group, by its id, with the users in it, by the index of their user (See WorkbenchClaims.UserIdOf).</summary>
    public static (RoleDto Role, int[] Members, ClaimDto[] Claims)[] Roles() =>
    [
        (Role(1, AppRoles.GlobalAdmin), [0], []),
        //#if (multitenant == true)
        (Role(2, AppRoles.TenantAdmin), [1], []),
        //#endif
        (Role(3, AppRoles.Members), [0, 1, 2, 4, 5], [Feature(AppFeatures.Todo.Todo_Manage_Self)]),
        (Role(4, AppRoles.Premium), [2, 4], [Quota(AppQuotas.MaxPrivilegedSessions, 5)]),
        //#if (module == "Admin")
        (Role(5, AppRoles.EarlyAdopters), [3], [Feature(AppFeatures.AdminPanel.Dashboard_Customize)]),
        //#endif
        (Role(6, WorkbenchDemoUsers.SupportRole), [3], [.. WorkbenchDemoUsers.Find(3).Features!.Select(Feature)])
    ];

    /// <summary>The demo users, then two more members, each with the time they were last seen, in minutes ago.</summary>
    public static UserDto[] Users(Func<string, string> nameOf)
    {
        var now = DateTimeOffset.UtcNow;

        UserDto User(int index, string fullName, string email, string? phone, int minutesAgo) => new()
        {
            Id = WorkbenchClaims.UserIdOf(index),
            UserName = email,
            Email = email,
            PhoneNumber = phone,
            FullName = fullName,
            // Someone without a photo shows their initials.
            HasProfileImage = WorkbenchProfileImages.SampleOf(WorkbenchClaims.UserIdOf(index)) is not null,
            LastSeenOn = now.AddMinutes(-minutesAgo).ToUnixTimeSeconds(),
            Version = "0"
        };

        return
        [
            .. WorkbenchDemoUsers.All.Select((user, index) => User(index, nameOf(user.NameKey), user.Email, index is 0 ? "+31648217735" : null, index * 7)),
            User(4, "Daan de Vries", "daan@example.com", null, 60 * 26),
            User(5, "Sofia Jansen", "sofia@example.com", "+31687654321", 60 * 24 * 9)
        ];
    }

    /// <summary>What a group gives its members by its name alone, as the server's ClaimGrantRules.ImpliedBy adds it.</summary>
    public static IEnumerable<ClaimDto> ImpliedBy(string roleName, SharedSettings settings) =>
    [
        .. AppFeatures.GetRoleImpliedFeatures(name => name == roleName).Select(feature => Feature(feature.Value)),
        .. AppQuotas.GetRoleImpliedQuotas(name => name == roleName, settings).Select(implied => Quota(implied.Quota, implied.Value))
    ];

    /// <summary>The quotas a group or a user gets when nothing gives them more.</summary>
    public static List<ClaimDto> QuotaDefaults() => [.. AppQuotas.All.Select(quota => Quota(quota, quota == AppQuotas.MaxPrivilegedSessions ? 3 : Math.Max(quota.Min, 10)))];

    private static RoleDto Role(int number, string name) => new() { Id = RoleId(number), Name = name, NormalizedName = name.ToUpperInvariant() };

    private static ClaimDto Feature(string feature) => new() { ClaimType = AppClaimTypes.FEATURES, ClaimValue = feature };

    private static ClaimDto Quota(AppQuota quota, int value) => new() { ClaimType = quota.ClaimType, ClaimValue = value.ToString(CultureInfo.InvariantCulture) };
}
