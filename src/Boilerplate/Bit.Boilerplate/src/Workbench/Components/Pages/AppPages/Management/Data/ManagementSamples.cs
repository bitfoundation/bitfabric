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
    //#if (multitenant == true)
    /// <summary>The index of someone who has an account and is in another tenant.</summary>
    public const int OtherTenantsUser = 7;

    //#endif
    public static Guid RoleId(int number) => new(number, 0, 0, [0, 0, 0, 0, 0, 0, 0, 6]);

    /// <summary>Each group, by its id, with the users in it, by the index of their user (See WorkbenchClaims.UserIdOf).</summary>
    public static (RoleDto Role, int[] Members, ClaimDto[] Claims)[] Roles() =>
    [
        (Role(1, AppRoles.GlobalAdmin), [0], []),
        //#if (multitenant == true)
        (Role(2, AppRoles.TenantAdmin), [1], []),
        //#endif
        (Role(3, AppRoles.Members), [0, 1, 2, 4, 5, 6, .. Enumerable.Range(8, 992)], [.. AppFeatures.GetMembersFeatures().Select(feature => Feature(feature.Value))]),
        (Role(4, AppRoles.Premium), [2, 4], [Quota(AppQuotas.MaxPrivilegedSessions, 5)]),
        //#if (module == "Admin")
        (Role(5, AppRoles.EarlyAdopters), [3], [Feature(AppFeatures.AdminPanel.Dashboard_Customize)]),
        //#endif
        (Role(6, WorkbenchDemoUsers.SupportRole), [3], [.. WorkbenchDemoUsers.Find(3).Features!.Select(Feature)]),
        // Gives what someone who reads it may not have.
        (Role(7, "operations"), [4], [Feature(AppFeatures.System.Operations_View)])
    ];
    //#if (multitenant == true)

    /// <summary>Whether the group belongs to the view's tenant rather than to the whole app (RoleConfiguration).</summary>
    public static bool IsTheTenants(RoleDto role) => role.Name is not (AppRoles.GlobalAdmin or AppRoles.Premium or AppRoles.EarlyAdopters);
    //#endif

    /// <summary>The demo users, then a few more, each with the time they were last seen, in minutes ago, and the rest of the long list.</summary>
    public static List<UserDto> Users(Func<string, string> nameOf, WorkbenchScenario scenario)
    {
        var now = DateTimeOffset.UtcNow;

        UserDto User(int index, string? fullName, string? email, string? phone, int minutesAgo, Gender? gender = null) => new()
        {
            Id = WorkbenchClaims.UserIdOf(index),
            UserName = email ?? phone,
            Email = email,
            PhoneNumber = phone,
            FullName = fullName,
            Gender = gender,
            BirthDate = gender is null ? null : new DateTimeOffset(1991, 4, 18, 0, 0, 0, TimeSpan.Zero),
            // Someone without a photo shows their initials.
            HasProfileImage = WorkbenchProfileImages.SampleOf(WorkbenchClaims.UserIdOf(index)) is not null,
            LastSeenOn = now.AddMinutes(-minutesAgo).ToUnixTimeSeconds(),
            Version = "0"
        };

        string[] firstNames = ["Emma", "Noah", "Julia", "Levi", "Mila", "Sem", "Tess", "Finn", "Lotte", "Bram"];
        string[] lastNames = ["Bakker", "Visser", "Smit", "Meijer", "Mulder", "Bos", "Vos", "Peters", "Hendriks", "Dekker"];

        return WorkbenchSampleRows.Of(scenario,
        [
            .. WorkbenchDemoUsers.All.Select((user, index) => User(index, nameOf(user.NameKey), user.Email, index is 0 ? "+31648217735" : null, index * 7, index is 2 ? Gender.Female : null)),
            User(4, "Daan de Vries", "daan@example.com", null, 60 * 26),
            User(5, "Sofia Alexandra van den Heuvel-Groenewegen", "sofia.alexandra.vandenheuvel-groenewegen@example.com", "+31687654321", 60 * 24 * 9),
            User(6, null, null, "+31687654321", 60 * 3),
            //#if (multitenant == true)
            User(OtherTenantsUser, "Noor Yilmaz", "noor@example.com", null, 60 * 50)
            //#endif
        ], number =>
        {
            var (firstName, lastName) = (firstNames[number % 10], lastNames[number / 10 % 10]);
            return User(number - 1, $"{firstName} {lastName}", $"{firstName}.{lastName}.{number}@example.com".ToLowerInvariant(), null, number * 13);
        });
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
