//+:cnd:noEmit
namespace Boilerplate.Shared.Infrastructure.Services;

/// <param name="ClaimType">The claim a user or a user group holds the number in. It rides in every access token, so it is short.</param>
/// <param name="Name">The <see cref="AppStrings"/> key of its name.</param>
/// <param name="Description">The <see cref="AppStrings"/> key of what it limits.</param>
/// <param name="Min">The smallest number it takes, besides <see cref="AppQuotas.UNLIMITED"/>.</param>
/// <param name="AllowsUnlimited">Whether <see cref="AppQuotas.UNLIMITED"/> lifts the limit.</param>
/// <param name="RequiredFeature">A feature only whose holders may set it, in any amount, when it limits something beyond one tenant.</param>
/// <param name="Max">Where the settings keep the largest number it takes, when what it limits has a ceiling of its own.</param>
public record AppQuota(string ClaimType, string Name, string Description, int Min, bool AllowsUnlimited, string? RequiredFeature = null, Func<SharedSettings, int>? Max = null)
{
    public int? MaxIn(SharedSettings settings) => Max?.Invoke(settings);

    /// <summary>The most it gives: <see cref="AppQuotas.UNLIMITED"/> where it allows that, else its <see cref="Max"/>.</summary>
    public int HighestIn(SharedSettings settings) => AllowsUnlimited ? AppQuotas.UNLIMITED : MaxIn(settings) ?? int.MaxValue;
}

/// <summary>
/// How much of something a user gets. A user gets the highest number among their own and their user groups', or the app-wide
/// default in the server's settings when none sets one. Code that enforces a quota reads it with <c>ClaimsPrincipal.GetQuota</c>.
//#if (multitenant == true)
/// <para>
/// The ones here are what the app itself gives or pays for, whatever tenant the user is in, so only a global admin sets them
/// (<see cref="AppQuota.RequiredFeature"/>): a tenant's admin could raise their own otherwise.
/// </para>
//#endif
/// </summary>
public static class AppQuotas
{
    public const int UNLIMITED = -1;

    public static readonly AppQuota MaxPrivilegedSessions = new(AppClaimTypes.MAX_PRIVILEGED_SESSIONS,
                                                                nameof(AppStrings.MaxPrevilegedSessions),
                                                                nameof(AppStrings.MaxPrivilegedSessionsDescription),
                                                                Min: 1,
                                                                //#if (multitenant == true)
                                                                RequiredFeature: AppFeatures.Management.Tenant_Manage_Global,
                                                                //#endif
                                                                AllowsUnlimited: true);

    //#if (signalR == true)
    public static readonly AppQuota MaxVoiceCallMinutes = new(AppClaimTypes.MAX_VOICE_CALL_MINUTES,
                                                              nameof(AppStrings.MaxVoiceCallMinutes),
                                                              nameof(AppStrings.MaxVoiceCallMinutesDescription),
                                                              Min: 1,
                                                              //#if (multitenant == true)
                                                              RequiredFeature: AppFeatures.Management.Tenant_Manage_Global,
                                                              //#endif
                                                              AllowsUnlimited: false,
                                                              Max: settings => settings.MaxVoiceCallMinutes);
    //#endif

    //#if (multitenant == true)
    public static readonly AppQuota MaxTenants = new(AppClaimTypes.MAX_TENANTS,
                                                     nameof(AppStrings.MaxTenants),
                                                     nameof(AppStrings.MaxTenantsDescription),
                                                     Min: 0,
                                                     AllowsUnlimited: true,
                                                     RequiredFeature: AppFeatures.Management.Tenant_Manage_Global);

    public static readonly AppQuota MaxInvitationsPerDay = new(AppClaimTypes.MAX_INVITATIONS_PER_DAY,
                                                               nameof(AppStrings.MaxInvitationsPerDay),
                                                               nameof(AppStrings.MaxInvitationsPerDayDescription),
                                                               Min: 0,
                                                               AllowsUnlimited: true,
                                                               RequiredFeature: AppFeatures.Management.Tenant_Manage_Global);
    //#endif

    public static AppQuota[] All { get; } =
    [
        MaxPrivilegedSessions,
        //#if (signalR == true)
        MaxVoiceCallMinutes,
        //#endif
        //#if (multitenant == true)
        MaxTenants,
        MaxInvitationsPerDay,
        //#endif
    ];

    public static AppQuota? Find(string? claimType) => All.FirstOrDefault(q => q.ClaimType == claimType);

    /// <summary>The quotas this user may set for others.</summary>
    public static AppQuota[] SettableBy(ClaimsPrincipal user) => [.. All.Where(quota => quota.RequiredFeature is null || user.HasFeature(quota.RequiredFeature))];

    /// <summary>
    /// The quotas a role holds without a claim of its own: a role that implies features (See <see cref="AppFeatures.GetRoleImpliedFeatures"/>)
    /// holds, at its highest, each quota whose <see cref="AppQuota.RequiredFeature"/>, if any, is among them. They are added to the
    /// user's stored claims wherever those are read (UserClaimsService), so a new quota needs no stored number for the admin groups.
    /// </summary>
    public static (AppQuota Quota, int Value)[] GetRoleImpliedQuotas(Func<string, bool> containsRole, SharedSettings settings)
    {
        var features = AppFeatures.GetRoleImpliedFeatures(containsRole);

        if (features.Length is 0)
            return [];

        return [.. All.Where(quota => quota.RequiredFeature is null || features.Any(feature => feature.Value == quota.RequiredFeature))
                      .Select(quota => (quota, quota.HighestIn(settings)))];
    }
}
