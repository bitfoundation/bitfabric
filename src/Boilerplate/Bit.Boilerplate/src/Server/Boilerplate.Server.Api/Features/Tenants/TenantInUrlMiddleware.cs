namespace Boilerplate.Server.Api.Features.Tenants;

/// <summary>
/// The CDN edge keeps a response to a url naming a tenant (See <see cref="AppResponseCacheAttribute.TenantQueryParameterName"/>)
/// for everyone who asks for that url, so only that tenant's own signed-in members may have it answered. Anyone else, an
/// expired token included, gets a 401, and the app refreshes its token and asks again (See AuthDelegatingHandler).
/// </summary>
public class TenantInUrlMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Query.TryGetValue(AppResponseCacheAttribute.TenantQueryParameterName, out var tenantInUrl)
            && (Guid.TryParse(tenantInUrl, out var tenantId) is false || context.User.GetTenantId() != tenantId))
        {
            throw new UnauthorizedException().WithData("Reason", "The tenant in the url is not the one of the access token.");
        }

        await next(context);
    }
}
