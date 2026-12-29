namespace Boilerplate.Tests.Infrastructure.Services;

/// <summary>The token <see cref="AuthManager"/> stored, or on a page the test server renders, the signed-in request's, as ServerSideAuthTokenProvider reads it.</summary>
public class TestAuthTokenProvider(IStorageService storageService, IHttpContextAccessor? httpContextAccessor = null) : IAuthTokenProvider
{
    public async Task<string?> GetAccessToken()
    {
        return await storageService.GetItem("access_token")
            ?? (httpContextAccessor?.HttpContext is { } httpContext && httpContext.User.IsAuthenticated() ? httpContext.GetAccessToken() : null);
    }
}
