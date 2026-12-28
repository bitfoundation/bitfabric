//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;
using Boilerplate.Server.Api.Features.Identity.OAuth.Services;

namespace Boilerplate.Server.Api.Features.Identity.OAuth;

/// <summary>
/// What the consent page calls, as the signed-in user and on the app's ordinary access token - which is what lets the
/// consent screen be a normal page and inherit every existing way of signing in.
/// </summary>
[ApiVersion(1)]
[ApiController]
[Route("api/v{v:apiVersion}/[controller]/[action]")]
public partial class OAuthController : AppControllerBase, IOAuthController
{
    [AutoInject] private OAuthService oauthService = default!;
    [AutoInject] private IAuthorizationService authorizationService = default!;

    /// <summary>Says what would be granted, without granting it.</summary>
    [HttpPost]
    public async Task<OAuthConsentDto> Review(OAuthAuthorizeRequestDto request, CancellationToken cancellationToken)
    {
        var (validated, grantedScopes, deniedScopes) = await ValidateForUser(request, cancellationToken);

        var client = validated.Client!;
        var userId = User.GetUserId();

        //#if (multitenant == true)
        var tenantId = await ResolveTenantId(request.TenantId, cancellationToken);
        //#endif

        return new OAuthConsentDto
        {
            ClientName = client.ClientName,
            ClientOrigin = OAuthClient.OriginOf(client.ClientId),
            RedirectUri = request.RedirectUri,
            IsPreRegistered = client.IsPreRegistered,
            Resource = validated.Resource,
            Scopes = grantedScopes,
            DeniedScopes = deniedScopes,
            ElevatedAccessRequired = IsElevatedAccessRequired(validated),
            UserId = userId,
            // User.DisplayUserName, which EF can't translate.
            UserName = await DbContext.Users.Where(user => user.Id == userId)
                                            .Select(user => user.Email ?? user.PhoneNumber ?? user.UserName)
                                            .FirstOrDefaultAsync(cancellationToken),
            //#if (multitenant == true)
            TenantId = tenantId,
            // Resolved, not read: TenantNameOf queries by id alone, so the request's own value would let anyone learn a
            // workspace's name by putting its id in the query string.
            TenantName = await TenantNameOf(tenantId, cancellationToken)
            //#endif
        };
    }

    [HttpPost]
    public async Task<OAuthApprovalDto> Approve(OAuthAuthorizeRequestDto request, CancellationToken cancellationToken)
    {
        // The account the consent page showed: the browser's session can be another account's by the time Authorize is
        // pressed, signed in or switched to in another tab, and an approval never goes to an account the page didn't show.
        if (request.UserId is Guid shownUserId && shownUserId != User.GetUserId())
            throw new BadRequestException(Localizer[nameof(AppStrings.OAuthErrorAccountChanged)]);

        var (validated, grantedScopes, _) = await ValidateForUser(request, cancellationToken);

        if (IsElevatedAccessRequired(validated) && (await authorizationService.AuthorizeAsync(User, AuthPolicies.ELEVATED_ACCESS)).Succeeded is false)
            throw new ForbiddenException().WithData("Reason", "Approving an application for this resource requires elevated access.");

        Guid? tenantId = null;
        //#if (multitenant == true)
        tenantId = await ResolveTenantId(request.TenantId, cancellationToken);
        //#endif

        var redirectUrl = await oauthService.IssueCode(validated, request, grantedScopes, User, tenantId, cancellationToken);

        return new OAuthApprovalDto { RedirectUrl = redirectUrl };
    }

    [HttpPost]
    public async Task<OAuthApprovalDto> Deny(OAuthAuthorizeRequestDto request, CancellationToken cancellationToken)
    {
        var validated = await oauthService.Validate(request, cancellationToken);

        // A refusal still goes back to a client whose redirect uri checked out, or it waits on a tab that never returns.
        if (validated.CanRedirect is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.OAuthErrorClientNotIdentified)]);

        return new OAuthApprovalDto
        {
            RedirectUrl = oauthService.BuildErrorRedirectUrl(request.RedirectUri!, "access_denied", request.State)
        };
    }

    /// <summary>
    /// Re-validates on every call: the consent page holds the request in a query string the browser can edit, so scopes
    /// are recomputed from current claims rather than trusted from what Review returned.
    /// </summary>
    private async Task<(OAuthValidationResult Validated, string[] Granted, string[] Denied)> ValidateForUser(
        OAuthAuthorizeRequestDto request, CancellationToken cancellationToken)
    {
        var validated = await oauthService.Validate(request, cancellationToken);

        if (validated.IsValid is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.OAuthErrorInvalidRequestWithReason), validated.Error!]);

        var (granted, denied) = OAuthService.NarrowScopes(validated.Scopes, User);

        if (granted is { Length: 0 })
            throw new BadRequestException(Localizer[nameof(AppStrings.OAuthErrorInsufficientPermissions)]);

        // The resource endpoint's own policies, against the consenting session: a grant carries only what that session
        // has - its amr, for one - so failing them here would otherwise mean a token the resource silently 403s. Plus
        // what the resource asks of a grant alone: /bitfabric takes two factor here, but not from the page.
        foreach (var policy in OAuthResources.GrantPoliciesFor(validated.Resource))
        {
            // Nothing to refuse the request for: Review tells the page to collect the confirmation, which Approve checks.
            if (policy is AuthPolicies.ELEVATED_OR_OAUTH_TOKEN)
                continue;

            if ((await authorizationService.AuthorizeAsync(User, policy)).Succeeded)
                continue;

            throw new BadRequestException(policy is AuthPolicies.TFA_ENABLED
                ? Localizer[nameof(AppStrings.OAuthErrorTwoFactorRequired)]
                : Localizer[nameof(AppStrings.OAuthErrorInsufficientPermissions)]);
        }

        return (validated, granted, denied);
    }

    private static bool IsElevatedAccessRequired(OAuthValidationResult validated) => OAuthResources.GrantPoliciesFor(validated.Resource!).Contains(AuthPolicies.ELEVATED_OR_OAUTH_TOKEN);

    //#if (multitenant == true)
    /// <summary>
    /// A tenant is accepted only for an accepted member of an active one. A request naming none gets the tenant the
    /// approving session is in, which Review names on the consent page, so the user sees which one they grant: an MCP
    /// client such as grok.com knows nothing of tenants and never names one, and a token without one could read none of
    /// a tenant's data. A user with no tenant, or whose session's tenant they left, grants none.
    /// <see cref="Guid.Empty"/> asks for none: the consent page approves with the tenant Review named, none included, so
    /// a session that switched tenants since grants the one shown.
    /// </summary>
    private async Task<Guid?> ResolveTenantId(string? requestedTenantId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        // A malformed one never gets here - OAuthService.Validate turns it into invalid_request first.
        if (Guid.TryParse(requestedTenantId, out var tenantId) is false)
        {
            if (User.GetTenantId() is not Guid sessionTenantId)
                return null;

            return await IsActiveMember(userId, sessionTenantId, cancellationToken) ? sessionTenantId : null;
        }

        if (tenantId == Guid.Empty)
            return null;

        if (await IsActiveMember(userId, tenantId, cancellationToken) is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.OAuthErrorNotAMemberOfWorkspace)]);

        return tenantId;
    }

    private Task<bool> IsActiveMember(Guid userId, Guid tenantId, CancellationToken cancellationToken)
        => DbContext.TenantMemberships.AnyAsync(tm => tm.UserId == userId && tm.TenantId == tenantId && tm.AcceptedOn != null && tm.DisabledOn == null && tm.Tenant!.IsActive, cancellationToken);

    private async Task<string?> TenantNameOf(Guid? tenantId, CancellationToken cancellationToken)
    {
        if (tenantId is null)
            return null;

        return await DbContext.Tenants.Where(tenant => tenant.Id == tenantId)
                                      .Select(tenant => tenant.Name)
                                      .FirstOrDefaultAsync(cancellationToken);
    }
    //#endif
}
