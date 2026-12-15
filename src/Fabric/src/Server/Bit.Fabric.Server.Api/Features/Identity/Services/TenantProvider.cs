using Bit.Fabric.Server.Api.Features.Tenants;

namespace Bit.Fabric.Server.Api.Features.Identity.Services;

/// <summary>
/// This singleton service resolves the tenant of the current request: the <see cref="AppClaimTypes.TENANT_ID"/> claim of the
/// signed-in user, else the default tenant created by <see cref="TenantConfiguration"/>. A team answers on no host of its own
/// (bitfabric-internal/specs/teams.md), so the request's host picks none.
/// </summary>
public partial class TenantProvider
{
    [AutoInject] private IHttpContextAccessor httpContextAccessor = default!;

    public Guid GetCurrentTenantId()
    {
        var httpContext = httpContextAccessor.HttpContext;

        // Background jobs have no HttpContext, so there's no tenant to resolve: fail closed instead of silently
        // serving the fallback tenant's data. Such jobs have to use IgnoreQueryFilters and scope the query by tenant themselves.
        if (httpContext is null)
            throw new InvalidOperationException("TenantProvider doesn't function inside background jobs, use IgnoreQueryFilters to prevent it from being called.");

        var user = httpContext.User;

        // The claim is server-issued, so it can be trusted.
        if (user.IsAuthenticated() && user.GetTenantId() is Guid claimTenantId)
            return claimTenantId;

        // Protecting endpoints by AuthPolicies.TENANT_SELECTED guarantees the claim, so they never get here.
        return TenantConfiguration.FallbackTenantId;
    }
}
