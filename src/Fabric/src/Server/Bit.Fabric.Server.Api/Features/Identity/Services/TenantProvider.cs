namespace Bit.Fabric.Server.Api.Features.Identity.Services;

/// <summary>
/// This singleton service resolves the tenant of the current request: the <see cref="AppClaimTypes.TENANT_ID"/> claim of the
/// signed-in user, else none. A team answers on no host of its own and there is no default team
/// (bitfabric-internal/specs/teams.md), so a visitor, or someone in no team yet, reads no team's rows and writes none.
/// </summary>
public partial class TenantProvider
{
    [AutoInject] private IHttpContextAccessor httpContextAccessor = default!;

    public Guid? GetCurrentTenantId()
    {
        var httpContext = httpContextAccessor.HttpContext;

        // Background jobs have no HttpContext, so there's no tenant to resolve: fail loudly instead of silently
        // reading no team's rows. Such jobs have to use IgnoreQueryFilters and scope the query by tenant themselves.
        if (httpContext is null)
            throw new InvalidOperationException("TenantProvider doesn't function inside background jobs, use IgnoreQueryFilters to prevent it from being called.");

        var user = httpContext.User;

        // The claim is server-issued, so it can be trusted. Protecting an endpoint by AuthPolicies.TENANT_SELECTED guarantees it.
        return user.IsAuthenticated() ? user.GetTenantId() : null;
    }
}
