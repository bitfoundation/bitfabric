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
}

/// <summary>
/// How much of something a user gets. A user gets the highest number among their own and their user groups', or the app-wide
/// default in the server's settings when none sets one. Code that enforces a quota reads it with <c>ClaimsPrincipal.GetQuota</c>.
/// </summary>
public static class AppQuotas
{
    public const int UNLIMITED = -1;

    public static readonly AppQuota MaxPrivilegedSessions = new(AppClaimTypes.MAX_PRIVILEGED_SESSIONS,
                                                                nameof(AppStrings.MaxPrevilegedSessions),
                                                                nameof(AppStrings.MaxPrivilegedSessionsDescription),
                                                                Min: 1,
                                                                AllowsUnlimited: true);

    //#if (signalR == true)
    public static readonly AppQuota MaxVoiceCallMinutes = new(AppClaimTypes.MAX_VOICE_CALL_MINUTES,
                                                              nameof(AppStrings.MaxVoiceCallMinutes),
                                                              nameof(AppStrings.MaxVoiceCallMinutesDescription),
                                                              Min: 1,
                                                              AllowsUnlimited: false,
                                                              Max: settings => settings.MaxVoiceCallMinutes);
    //#endif

    //#if (multitenant == true)
    /// <summary>
    /// Read from the token, which carries the current tenant's claims too: only a global admin sets it, so a tenant
    /// admin can't raise their own.
    /// </summary>
    public static readonly AppQuota MaxTenants = new(AppClaimTypes.MAX_TENANTS,
                                                     nameof(AppStrings.MaxTenants),
                                                     nameof(AppStrings.MaxTenantsDescription),
                                                     Min: 0,
                                                     AllowsUnlimited: true,
                                                     RequiredFeature: AppFeatures.Management.Tenants_Manage_Global);
    //#endif

    public static AppQuota[] All { get; } =
    [
        MaxPrivilegedSessions,
        //#if (signalR == true)
        MaxVoiceCallMinutes,
        //#endif
        //#if (multitenant == true)
        MaxTenants,
        //#endif
    ];

    public static AppQuota? Find(string? claimType) => All.FirstOrDefault(q => q.ClaimType == claimType);
}
