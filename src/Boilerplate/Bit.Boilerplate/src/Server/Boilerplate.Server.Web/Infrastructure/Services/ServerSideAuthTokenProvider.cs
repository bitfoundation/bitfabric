//-:cnd:noEmit
using Boilerplate.Client.Core.Infrastructure.Services.Contracts;
using Microsoft.JSInterop;

namespace Boilerplate.Server.Web.Infrastructure.Services;

/// <summary>
/// The <see cref="ClientSideAuthTokenProvider"/> reads the token from the local storage,
/// but during prerendering, there is no access to localStorage or the stored cookies.
/// However, the cookies are sent automatically in http request and The <see cref="ServerSideAuthTokenProvider"/> provides that token to the application.
/// </summary>
public partial class ServerSideAuthTokenProvider : IAuthTokenProvider
{
    [AutoInject] private IJSRuntime jsRuntime = default!;
    [AutoInject] private IStorageService storageService = default!;
    [AutoInject] private IHttpContextAccessor httpContextAccessor = default!;

    public async Task<string?> GetAccessToken()
    {
        if (jsRuntime.IsInitialized())
        {
            return await storageService.GetItem("access_token");
        }

        // In the browser the app takes its access token as it is, since the api checks it on every call. While prerendering, the
        // server can check it right here, so only a token it accepts gives the page a user. The response cache goes by the same
        // check, so a page kept for everyone is never rendered for one person.
        return httpContextAccessor.HttpContext is { } httpContext && httpContext.User.IsAuthenticated() ? httpContext.GetAccessToken() : null;
    }
}
