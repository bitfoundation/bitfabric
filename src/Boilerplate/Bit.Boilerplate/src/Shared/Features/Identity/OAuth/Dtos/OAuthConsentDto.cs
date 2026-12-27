//+:cnd:noEmit
namespace Boilerplate.Shared.Features.Identity.OAuth.Dtos;

/// <summary>
/// What the consent screen shows. Everything here is server-resolved: presenting a client name the browser supplied
/// would make the request itself the phishing vector.
/// </summary>
public partial class OAuthConsentDto
{
    /// <summary>Untrusted text from a third party. Render as text, never as markup.</summary>
    public string? ClientName { get; set; }

    /// <summary>The host serving the client's metadata document - the part it cannot forge.</summary>
    public string? ClientOrigin { get; set; }

    /// <summary>Shown because a loopback address means "an app on this machine" and a remote one does not.</summary>
    public string? RedirectUri { get; set; }

    /// <summary>Whether an operator declared this client, rather than it describing itself.</summary>
    public bool IsPreRegistered { get; set; }

    public string? Resource { get; set; }

    /// <summary>What the token will really carry: requested scopes narrowed to the user's own features.</summary>
    public string[] Scopes { get; set; } = [];

    /// <summary>Scopes the user does not hold. The grant proceeds with what is left, unless nothing is.</summary>
    public string[] DeniedScopes { get; set; } = [];

    /// <summary>
    /// Whether approving takes a recent confirmation that it's the user (See <c>AuthPolicies.ELEVATED_ACCESS</c>). The
    /// consent page collects it when they approve, and Approve refuses a session without one.
    /// </summary>
    public bool ElevatedAccessRequired { get; set; }

    /// <summary>
    /// The account the grant will be for. The consent page sends it back with its approval, which Approve refuses once
    /// the session is another account's, so the user grants the account they saw.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>The account's e-mail, phone number or user name, which tell two accounts apart where a full name may not.</summary>
    public string? UserName { get; set; }

    //#if (multitenant == true)
    /// <summary>
    /// The tenant the grant will carry, which <see cref="TenantName"/> names. The consent page sends it back with its
    /// approval, <see cref="Guid.Empty"/> for none, so the user grants the tenant they saw even if the session has
    /// switched to another one since, in another tab for example.
    /// </summary>
    public Guid? TenantId { get; set; }

    public string? TenantName { get; set; }
    //#endif
}
