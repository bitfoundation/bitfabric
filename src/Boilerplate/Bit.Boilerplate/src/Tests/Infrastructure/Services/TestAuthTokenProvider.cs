namespace Boilerplate.Tests.Infrastructure.Services;

/// <summary>The token <see cref="AuthManager"/> stored, or on a page the test server renders, the request's cookie, as ServerSideAuthTokenProvider reads it.</summary>
public class TestAuthTokenProvider(IStorageService storageService, IHttpContextAccessor? httpContextAccessor = null) : IAuthTokenProvider
{
    public async Task<string?> GetAccessToken()
    {
        return await storageService.GetItem("access_token") ?? httpContextAccessor?.HttpContext?.Request.Cookies["access_token"];
    }
}
