namespace Bit.Fabric.Shared.Infrastructure.Services;

public class AppClaimTypes
{
    public const string SESSION_ID = "s-id";

    /// <summary>
    /// Authentication Methods References (RFC 8176). ASP.NET Identity stamps the value <c>mfa</c> on a completed
    /// two-factor sign-in; this app carries it forward across refreshes (See IdentityController.Refresh).
    /// <inheritdoc cref="AuthPolicies.TFA_ENABLED"/>
    /// </summary>
    public const string AMR = "amr";

    /// <summary>
    /// true/false
    /// <inheritdoc cref="AuthPolicies.PRIVILEGED_ACCESS"/>
    /// </summary>
    public const string PRIVILEGED_SESSION = "p-s";

    /// <summary>
    /// Number: Maximum privileged sessions for the user.
    /// <inheritdoc cref="AuthPolicies.PRIVILEGED_ACCESS"/>
    /// </summary>
    public const string MAX_PRIVILEGED_SESSIONS = "mx-p-s";

    /// <summary>
    /// The <see cref="MAX_PRIVILEGED_SESSIONS"/> value meaning "no limit": every session of the user is privileged,
    /// no matter how many devices she signs in from. It is what the built-in admin roles carry.
    /// </summary>
    public const int UNLIMITED_PRIVILEGED_SESSIONS = AppQuotas.UNLIMITED;

    /// <summary>
    /// Number: The longest a voice call with the AI chatbot lasts for the user, in minutes (See <see cref="AppQuotas.MaxVoiceCallMinutes"/>).
    /// </summary>
    public const string MAX_VOICE_CALL_MINUTES = "mx-v-c";

    /// <summary>
    /// Number: How many teams the user can be the admin of (See <see cref="AppQuotas.MaxTenants"/>).
    /// </summary>
    public const string MAX_TENANTS = "mx-t";

    /// <summary>
    /// Number: How many invitations to a tenant the user can send in 24 hours (See <see cref="AppQuotas.MaxInvitationsPerDay"/>).
    /// </summary>
    public const string MAX_INVITATIONS_PER_DAY = "mx-i";

    /// <summary>
    /// Number: how many projects a User group's members get a free license for. Unlike <see cref="MAX_PRIVILEGED_SESSIONS"/>,
    /// it is the account's in every team, so the highest of all its groups' counts, whichever team holds the group.
    /// </summary>
    public const string MAX_FREE_LICENSES = "mx-f-l";

    /// <summary>The <see cref="MAX_FREE_LICENSES"/> value meaning "no limit".</summary>
    public const int UNLIMITED_FREE_LICENSES = AppQuotas.UNLIMITED;

    /// <summary>
    /// Unix time seconds: the moment until which the session stays elevated (stored like the JWT's exp claim).
    /// The session is considered elevated as long as the current time hasn't passed this value, so a stale
    /// (already-passed) value is harmless and can be safely carried across refresh token calls.
    /// <inheritdoc cref="AuthPolicies.ELEVATED_ACCESS"/>
    /// </summary>
    public const string ELEVATED_SESSION = "e-s";

    /// <summary>
    /// Array: The list of Bit.Fabric app features (claims) assigned to the user.
    /// <see cref="AppFeatures"/>
    /// </summary>
    public const string FEATURES = "features";

    /// <summary>
    /// The OAuth client a token was delegated to. Only the authorization server's tokens carry it, so its presence is
    /// how server code knows it is acting for somebody else's app - a different question from which scopes were granted.
    /// </summary>
    public const string OAUTH_CLIENT_ID = "client_id";

    /// <summary>
    /// The method used for user authentication.
    /// External (Social), Sms (Web-OTP), Email (Magic Link or 6 digit code), Push notification (6 digit code), WebAuthn (Face-Id, Fingerprint etc), Password.
    /// </summary>
    public const string METHOD = "method";

    /// <summary>
    /// Guid: The id of the tenant the user is currently signed into (if any).
    /// </summary>
    public const string TENANT_ID = "t-id";
}
