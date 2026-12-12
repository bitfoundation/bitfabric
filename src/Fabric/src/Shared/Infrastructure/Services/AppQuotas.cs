namespace Bit.Fabric.Shared.Infrastructure.Services;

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

    public static readonly AppQuota MaxVoiceCallMinutes = new(AppClaimTypes.MAX_VOICE_CALL_MINUTES,
                                                              nameof(AppStrings.MaxVoiceCallMinutes),
                                                              nameof(AppStrings.MaxVoiceCallMinutesDescription),
                                                              Min: 1,
                                                              AllowsUnlimited: false,
                                                              Max: settings => settings.MaxVoiceCallMinutes);

    /// <summary>
    /// Only global admins set it, so a team's admin can't raise their own.
    /// </summary>
    public static readonly AppQuota MaxTenants = new(AppClaimTypes.MAX_TENANTS,
                                                     nameof(AppStrings.MaxTenants),
                                                     nameof(AppStrings.MaxTenantsDescription),
                                                     Min: 0,
                                                     AllowsUnlimited: true,
                                                     RequiredFeature: AppFeatures.Management.Tenants_Manage_Global);

    /// <summary>
    /// How many projects a user gets a free license for (See FreeLicenses). It counts in every team, whichever team
    /// gives it, so only the holders of <see cref="AppFeatures.System.FreeLicenses_Manage"/> set it.
    /// </summary>
    public static readonly AppQuota MaxFreeLicenses = new(AppClaimTypes.MAX_FREE_LICENSES,
                                                          nameof(AppStrings.FreeLicenses),
                                                          nameof(AppStrings.MaxFreeLicensesDescription),
                                                          Min: 0,
                                                          AllowsUnlimited: true,
                                                          RequiredFeature: AppFeatures.System.FreeLicenses_Manage);

    public static AppQuota[] All { get; } =
    [
        MaxPrivilegedSessions,
        MaxVoiceCallMinutes,
        MaxTenants,
        MaxFreeLicenses,
    ];

    public static AppQuota? Find(string? claimType) => All.FirstOrDefault(q => q.ClaimType == claimType);
}
