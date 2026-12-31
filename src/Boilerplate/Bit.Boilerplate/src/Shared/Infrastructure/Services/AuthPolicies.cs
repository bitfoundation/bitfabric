//+:cnd:noEmit
namespace Boilerplate.Shared.Infrastructure.Services;

public class AuthPolicies
{
    /// <summary>
    /// Having this policy/claim in access token means the user is allowed to view pages that require privileged access:
    /// the Todo, AdminPanel and management pages.
    ///
    /// By default, each user is limited to 3 privileged sessions.
    /// The user's max privileged sessions' value is stored in <see cref="AppClaimTypes.MAX_PRIVILEGED_SESSIONS"/> claim.
    /// 
    /// Important: Do not apply this policy to the settings page, as users need access to manage and revoke their sessions there.
    /// </summary>
    public const string PRIVILEGED_ACCESS = nameof(PRIVILEGED_ACCESS);

    /// <summary>
    /// Enables the user to open the management pages and to execute potentially harmful operations, like account deletion.
    /// This limited-time policy is activated upon successful verification via a secure 6-digit code or a passkey,
    /// and by a sign-in that proved as much.
    /// The elevated window is stored as the expiry timestamp in the <see cref="AppClaimTypes.ELEVATED_SESSION"/> claim and
    /// checked against the current time, so it survives refresh token calls (e.g. tenant switches) until it naturally expires.
    /// </summary>
    public const string ELEVATED_ACCESS = nameof(ELEVATED_ACCESS);

    /// <summary>
    /// <see cref="ELEVATED_ACCESS"/> for a session of the app itself, and nothing more of a connected application's token
    /// (<see cref="AppClaimTypes.OAUTH_CLIENT_ID"/>): the user confirmed it's them when they approved the application, and
    /// nobody is there to ask while it works.
    /// </summary>
    public const string ELEVATED_OR_OAUTH_TOKEN = nameof(ELEVATED_OR_OAUTH_TOKEN);

    /// <summary>
    /// This session completed a two-factor sign-in, which the <c>amr=mfa</c> claim of RFC 8176 says. Unlike
    /// <see cref="ELEVATED_ACCESS"/> it does not expire, so it suits a capability a caller holds open for a long time.
    /// Combine it with a feature policy to keep that capability away from power users who have not turned 2FA on -
    /// policies named together on one endpoint must ALL pass.
    /// </summary>
    public const string TFA_ENABLED = nameof(TFA_ENABLED);

    /// <summary>
    /// Opens the App settings page to whoever may change something there: the settings, with
    /// <see cref="AppFeatures.Management.AppSettings_Manage"/>
    //#if (multitenant == true)
    /// , or the current tenant's brand, name and address, with <see cref="AppFeatures.Management.Tenant_Manage"/>
    //#endif
    /// .
    /// </summary>
    public const string APP_SETTINGS_PAGE = nameof(APP_SETTINGS_PAGE);

    //#if (multitenant == true)
    /// <summary>
    /// Determines whether the signed-in user currently selected a tenant,
    /// meaning the access token contains the <see cref="AppClaimTypes.TENANT_ID"/> claim.
    /// </summary>
    public const string TENANT_SELECTED = nameof(TENANT_SELECTED);
    //#endif
}
