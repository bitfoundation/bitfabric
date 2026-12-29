using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace Boilerplate.Server.Web.Infrastructure.Services;

/// <summary>
/// In the interactive modes with pre-rendering off, nothing of the page is produced on the server, so there is nothing to
/// protect and the client shows its own sign-in. Asked at each request, since the App settings page turns pre-rendering on and off.
/// </summary>
public class PageAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler fallback = new();

    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        var webAppRender = context.RequestServices.GetRequiredService<ServerWebSettings>().WebAppRender;

        return context.IsBlazorPageContext() && webAppRender.RenderMode is not null && webAppRender.PrerenderEnabled is false
            ? next(context)
            : fallback.HandleAsync(next, context, policy, authorizeResult);
    }
}
