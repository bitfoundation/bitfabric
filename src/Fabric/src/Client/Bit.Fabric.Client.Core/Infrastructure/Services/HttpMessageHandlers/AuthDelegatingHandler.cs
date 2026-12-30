using System.Net.Http.Headers;

namespace Bit.Fabric.Client.Core.Infrastructure.Services.HttpMessageHandlers;

public partial class AuthDelegatingHandler(IJSRuntime jsRuntime,
                                           IStorageService storageService,
                                           IServiceProvider serviceProvider,
                                           IAuthTokenProvider tokenProvider,
                                           IStringLocalizer<AppStrings> localizer,
                                           HttpMessageHandler handler) : DelegatingHandler(handler)
{

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var logScopeData = (Dictionary<string, object?>)request.Options.GetValueOrDefault(RequestOptionNames.LogScopeData)!;
        var isInternalRequest = request.HasExternalApiAttribute() is false;

        try
        {
            if (isInternalRequest && /* The access token will be sent exclusively to the application's own server. */
                // SignalR repeats the token it connected with on every long poll, even after a sign-out or in another tenant.
                (request.Headers.Authorization is null || request.RequestUri?.AbsolutePath.EndsWith("/app-hub", StringComparison.Ordinal) is true))
            {
                var accessToken = await tokenProvider.GetAccessToken();
                if (string.IsNullOrWhiteSpace(accessToken) is false && request.HasAuthorizedApiAttribute())
                {
                    if (IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: true).IsAuthenticated() is false)
                    {
                        logScopeData["ClientSideAccessTokenValidationFailed"] = true;
                        throw new UnauthorizedException(localizer[nameof(AppStrings.YouNeedToSignIn)]);
                    }
                }
                request.Headers.Authorization = string.IsNullOrWhiteSpace(accessToken) ? null : new AuthenticationHeaderValue("Bearer", accessToken);
            }

            if (isInternalRequest)
            {
                SetTenantInUrl(request);
            }

            return await base.SendAsync(request, cancellationToken);
        }
        catch (KnownException _) when (_ is ForbiddenException or UnauthorizedException)
        {
            // Notes about ForbiddenException (403):
            // Let's update the access token by refreshing it when a refresh token is available.
            // Following this procedure, the newly acquired access token may now include the necessary roles or claims.

            if (isInternalRequest is false)
                throw;

            if (AppPlatform.IsBlazorHybrid is false && jsRuntime.IsInitialized() is false)
                throw; // The `refreshToken` is not accessible during the pre-rendering phase.

            // A refresh can't refresh itself, and a sign-in is refused for its own password or code: sent again, one mistake would count twice.
            if (request.Options.GetValueOrDefault(RequestOptionNames.IControllerType) as Type == typeof(IIdentityController))
                throw;

            var refreshToken = await storageService.GetItem("refresh_token");
            if (string.IsNullOrWhiteSpace(refreshToken)) throw;

            var requestSessionId = GetSessionId(request.Headers.Authorization?.Parameter);
            if (requestSessionId is not null && requestSessionId != GetSessionId(await tokenProvider.GetAccessToken())) throw;

            var authManager = serviceProvider.GetRequiredService<AuthManager>();

            logScopeData["RefreshTokenRequested"] = true;
            var accessToken = await authManager.RefreshToken(requestedBy: nameof(AuthDelegatingHandler), ignoreTransientException: true);

            // The renewal couldn't reach the server. Sent without a token now, the request would be a visitor's.
            if (accessToken is null && await storageService.GetItem("refresh_token") == refreshToken)
                throw new TransientException(localizer[nameof(AppStrings.TransientException)]);

            if (requestSessionId is not null && accessToken is not null && GetSessionId(accessToken) != requestSessionId) throw;

            request.Headers.Authorization = accessToken is null ? null : new AuthenticationHeaderValue("Bearer", accessToken);
            SetTenantInUrl(request); // The refreshed token may name another tenant, or none when the refresh failed.

            return await base.SendAsync(request, cancellationToken);
        }
    }

    private static string? GetSessionId(string? accessToken)
    {
        return IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).FindFirst(AppClaimTypes.SESSION_ID)?.Value;
    }


    /// <summary>
    /// The server answers a signed-in caller from the tenant in its token, and an anonymous caller of the very same url from
    /// no tenant (See TenantProvider). The CDN edge and the browser's http cache key on the url alone, so the anonymous
    /// answer they keep would be handed to this caller as its own.
    /// With its tenant in the url the caller never asks for a url an anonymous caller asks for, and the server turns the
    /// request away when that tenant is not its token's (See TenantInUrlMiddleware).
    /// </summary>
    private static void SetTenantInUrl(HttpRequestMessage request)
    {
        if (request.Method != HttpMethod.Get || request.RequestUri is not { IsAbsoluteUri: true } requestUri)
            return;

        var tenantParameterPrefix = $"{AppResponseCacheAttribute.TenantQueryParameterName}=";
        var parameters = requestUri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
        var otherParameters = parameters.Where(parameter => parameter.StartsWith(tenantParameterPrefix, StringComparison.Ordinal) is false).ToList();
        var tenantId = IAuthTokenProvider.ParseAccessToken(request.Headers.Authorization?.Parameter, validateExpiry: false).GetTenantId();

        if (tenantId is null && otherParameters.Count == parameters.Length)
            return;

        if (tenantId is not null)
        {
            otherParameters.Add(FormattableString.Invariant($"{tenantParameterPrefix}{tenantId}"));
        }

        request.RequestUri = new UriBuilder(requestUri) { Query = string.Join('&', otherParameters) }.Uri;
    }
}
