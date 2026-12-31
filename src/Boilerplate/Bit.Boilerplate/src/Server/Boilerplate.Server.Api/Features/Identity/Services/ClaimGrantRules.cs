//+:cnd:noEmit
//#if (signalR == true)
using Boilerplate.Server.Api.Features.Chatbot.VoiceCall;
//#endif

namespace Boilerplate.Server.Api.Features.Identity.Services;

/// <summary>
/// What may be given to a user group (<see cref="RoleManagementController"/>) or to one user (<see cref="UserManagementController"/>):
/// features and quotas only, and nothing more than the caller has.
/// </summary>
public partial class ClaimGrantRules
{
    [AutoInject] private ServerApiSettings settings = default!;

    [AutoInject] private AppDbContext dbContext = default!;

    [AutoInject] private UserClaimsService userClaimsService = default!;
    //#if (multitenant == true)

    [AutoInject] private IHttpContextAccessor httpContextAccessor = default!;
    //#endif

    /// <summary>
    /// An allow-list rather than a block-list: these claims are copied verbatim into the access token
    /// (AppUserClaimsPrincipalFactory.GenerateClaims), so a caller who could set ClaimType = ClaimTypes.Role,
    /// ClaimValue = "g-admin" would be granted every feature at token-read time (See AppJwtSecureDataFormat.Unprotect).
    /// </summary>
    public static string[] GrantableClaimTypes { get; } = [AppClaimTypes.FEATURES, .. AppQuotas.All.Select(q => q.ClaimType)];

    /// <summary>
    /// A user or a group holds at most one number per quota, so UpdateClaims replaces it by type rather than by
    /// (type, value). <see cref="AppClaimTypes.FEATURES"/> is absent: there is one row per feature.
    /// </summary>
    public static bool IsSingleValued(string? claimType) => AppQuotas.Find(claimType) is not null;

    public int GetDefault(AppQuota quota)
    {
        return quota.ClaimType switch
        {
            AppClaimTypes.MAX_PRIVILEGED_SESSIONS => settings.Identity.MaxPrivilegedSessionsCount,
            //#if (signalR == true)
            AppClaimTypes.MAX_VOICE_CALL_MINUTES => (int)Math.Ceiling(VoiceCallRunner.GetDefaultMaxCallDuration(settings).TotalMinutes),
            //#endif
            //#if (multitenant == true)
            AppClaimTypes.MAX_TENANTS => settings.Identity.MaxTenantsCount,
            AppClaimTypes.MAX_INVITATIONS_PER_DAY => settings.Identity.MaxInvitationsPerDay,
            //#endif
            _ => throw new InvalidOperationException($"The quota '{quota.ClaimType}' has no default.")
        };
    }

    /// <summary>
    /// The caller with the access that is stored for them now. Their token still names what was taken from them a few minutes ago,
    /// which is long enough to give it back to themselves.
    /// </summary>
    private async Task<ClaimsPrincipal> WithStoredAccess(ClaimsPrincipal caller, CancellationToken cancellationToken)
    {
        var userId = caller.GetUserId();

        // Only the token has what Keycloak gives.
        if (await dbContext.UserLogins.AnyAsync(login => login.UserId == userId && login.LoginProvider == "Keycloak", cancellationToken))
            return caller;

        //#if (multitenant == true)
        httpContextAccessor.HttpContext!.Items[AppClaimTypes.TENANT_ID] = caller.GetTenantId() ?? Guid.Empty;
        //#endif
        var claims = await userClaimsService.GetClaims(userId, cancellationToken);

        var impliedFeatures = AppFeatures.GetRoleImpliedFeatures(role => claims.Any(claim => claim.Type is ClaimTypes.Role && claim.Value == role))
            .Select(feature => new Claim(AppClaimTypes.FEATURES, feature.Value));

        return new(new ClaimsIdentity([.. claims, .. impliedFeatures]));
    }

    public async Task EnsureCallerCanGrant(ClaimsPrincipal caller, IEnumerable<ClaimDto> claims, CancellationToken cancellationToken)
    {
        caller = await WithStoredAccess(caller, cancellationToken);

        if (caller.HasFeature(AppFeatures.Management.Roles_Manage) is false)
            throw new UnauthorizedException().WithData("Reason", "The caller doesn't manage the access of others any more.");

        EnsureCallerHolds(caller, claims);
    }

    /// <summary>
    /// The caller has all of this, by their token. It is what emptying or deleting a user group and taking someone out of it
    /// need, since the caller couldn't give back what they don't have.
    /// </summary>
    public void EnsureCallerHolds(ClaimsPrincipal caller, IEnumerable<ClaimDto> claims)
    {
        foreach (var claim in claims)
        {
            if (GrantableClaimTypes.Contains(claim.ClaimType) is false || claim.ClaimValue is null)
                throw new UnauthorizedException().WithData("Reason", $"The claim type '{claim.ClaimType}' cannot be granted.");

            if (claim.ClaimType is AppClaimTypes.FEATURES)
            {
                if (caller.HasFeature(claim.ClaimValue) is false)
                    throw new UnauthorizedException().WithData("Reason", $"Caller does not have the feature claim '{claim.ClaimValue}' and cannot grant it.");

                continue;
            }

            var quota = AppQuotas.Find(claim.ClaimType)!;

            if (quota.RequiredFeature is not null && caller.HasFeature(quota.RequiredFeature) is false)
                throw new UnauthorizedException().WithData("Reason", $"Only the holders of '{quota.RequiredFeature}' may set '{quota.ClaimType}'.");

            if (int.TryParse(claim.ClaimValue, CultureInfo.InvariantCulture, out var value) is false
                || (value is AppQuotas.UNLIMITED ? quota.AllowsUnlimited is false : value < quota.Min || value > quota.MaxIn(settings)))
                throw new BadRequestException().WithData("Reason", $"The claim '{quota.ClaimType}' must be from {quota.Min} to {quota.MaxIn(settings)?.ToString(CultureInfo.InvariantCulture) ?? "any number"}{(quota.AllowsUnlimited ? $", or {AppQuotas.UNLIMITED} (unlimited)" : "")}.");

            // A global admin holds every feature, and the quotas go with them. A quota only a feature's holders set is
            // theirs to give in any amount.
            if (caller.IsInRole(AppRoles.GlobalAdmin) || quota.RequiredFeature is not null)
                continue;

            var callersValue = caller.GetQuota(quota) ?? GetDefault(quota);

            if (callersValue is not AppQuotas.UNLIMITED && (value is AppQuotas.UNLIMITED || value > callersValue))
                throw new UnauthorizedException().WithData("Reason", $"Caller cannot grant a '{quota.ClaimType}' value higher than their own.");
        }
    }

    /// <summary>
    /// Taking a claim away follows the same allow-list and needs what giving it does: the feature itself, and for a quota,
    /// since its holder then gets the default back, a number of the caller's own at least as high as the default.
    /// </summary>
    public void EnsureCallerCanRevoke(ClaimsPrincipal caller, IEnumerable<ClaimDto> claims)
    {
        foreach (var claim in claims)
        {
            if (GrantableClaimTypes.Contains(claim.ClaimType) is false || claim.ClaimValue is null)
                throw new BadRequestException().WithData("Reason", $"'{claim.ClaimType}' is not a claim type this endpoint manages.");

            if (claim.ClaimType is AppClaimTypes.FEATURES)
            {
                if (caller.HasFeature(claim.ClaimValue) is false)
                    throw new UnauthorizedException().WithData("Reason", $"Caller does not have the feature claim '{claim.ClaimValue}' and cannot remove it.");

                continue;
            }

            var quota = AppQuotas.Find(claim.ClaimType)!;

            if (quota.RequiredFeature is not null)
            {
                if (caller.HasFeature(quota.RequiredFeature) is false)
                    throw new UnauthorizedException().WithData("Reason", $"Only the holders of '{quota.RequiredFeature}' may remove '{quota.ClaimType}'.");

                continue;
            }

            if (caller.IsInRole(AppRoles.GlobalAdmin))
                continue;

            var defaultValue = GetDefault(quota);
            var callersValue = caller.GetQuota(quota) ?? defaultValue;

            if (callersValue is not AppQuotas.UNLIMITED && (defaultValue is AppQuotas.UNLIMITED || callersValue < defaultValue))
                throw new UnauthorizedException().WithData("Reason", $"Removing '{quota.ClaimType}' gives back the default, which is higher than the caller's own.");
        }
    }

    //#if (multitenant == true)
    /// <summary>
    /// A quota only a feature's holders set limits something beyond one tenant, so a user's own number of it is stored
    /// without a tenant and holds in every tenant they sign into.
    /// </summary>
    public static bool HoldsInEveryTenant(string? claimType) => AppQuotas.Find(claimType)?.RequiredFeature is not null;
    //#endif

    /// <summary>
    /// One request may not carry the same quota twice - otherwise which of the two values ends up stored is decided by
    /// the order they happen to appear in.
    /// </summary>
    public static void EnsureSingleValuedClaimsAreNotRepeated(List<ClaimDto> claims)
    {
        if (claims.Where(c => IsSingleValued(c.ClaimType)).GroupBy(c => c.ClaimType).FirstOrDefault(g => g.Count() > 1) is { } repeated)
            throw new BadRequestException().WithData("Reason", $"'{repeated.Key}' may only be sent once - it holds a single value.");
    }

    /// <summary>
    /// What is left to store of the claims to give. A quota that is stored with another number is refused, because two rows of
    /// it would leave open which one counts.
    /// </summary>
    public static List<ClaimDto> ExceptStored(List<ClaimDto> claims, List<ClaimDto> stored)
    {
        EnsureSingleValuedClaimsAreNotRepeated(claims);

        var missing = claims.ExceptBy(stored.Select(c => (c.ClaimType, c.ClaimValue)), c => (c.ClaimType, c.ClaimValue)).ToList();

        if (missing.Find(c => IsSingleValued(c.ClaimType) && stored.Any(s => s.ClaimType == c.ClaimType)) is { } second)
            throw new BadRequestException().WithData("Reason", $"There is a '{second.ClaimType}' claim already. Use UpdateClaims to change its value.");

        return missing;
    }

    /// <summary>
    /// The features and quotas a role gives its members, including the ones its name implies. A stored feature the app no
    /// longer has gives nothing, and a stored number above the most the settings allow now counts as that.
    /// </summary>
    public IEnumerable<ClaimDto> ImpliedBy(string? roleName, IEnumerable<ClaimDto> roleClaims)
    {
        var impliedFeatures = AppFeatures.GetRoleImpliedFeatures(name => name == roleName)
            .Select(feature => new ClaimDto { ClaimType = AppClaimTypes.FEATURES, ClaimValue = feature.Value });

        var impliedQuotas = AppQuotas.GetRoleImpliedQuotas(name => name == roleName, settings)
            .Select(implied => new ClaimDto { ClaimType = implied.Quota.ClaimType, ClaimValue = implied.Value.ToString(CultureInfo.InvariantCulture) });

        return [.. roleClaims.Select(InEffect).OfType<ClaimDto>(), .. impliedFeatures, .. impliedQuotas];
    }

    private ClaimDto? InEffect(ClaimDto stored)
    {
        if (stored.ClaimType is AppClaimTypes.FEATURES)
            return AppFeatures.GetGlobalAdminFeatures().Any(f => f.Value == stored.ClaimValue) ? stored : null;

        if (AppQuotas.Find(stored.ClaimType) is not { } quota)
            return null;

        return quota.MaxIn(settings) is { } max && int.TryParse(stored.ClaimValue, CultureInfo.InvariantCulture, out var value) && value > max
            ? new() { ClaimType = stored.ClaimType, ClaimValue = max.ToString(CultureInfo.InvariantCulture) }
            : stored;
    }
}
