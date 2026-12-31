//+:cnd:noEmit
using System.Net;
using System.Net.Http.Headers;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

/// <summary>
/// Sends bit Bsync's requests through the app's own <see cref="HttpClient"/>, so they carry the access token, refresh it and
/// report whether the app is online like every other request, and gives Bsync the server's answers instead of the exceptions
/// the app turns them into: Bsync decides by the answer whether to retry, to wait or to start over.
/// The access token is taken here rather than as the request leaves, as the server saves what it brings for the token's user,
/// who may be another one by then.
/// </summary>
public class OfflineSyncHttpHandler(Guid userId, HttpClient httpClient, IAuthTokenProvider tokenProvider
    //#if (multitenant == true)
    , IStorageService storageService
    //#endif
    ) : HttpMessageHandler
{
    private static readonly HttpStatusCode[] answersBsyncReads =
    [
        HttpStatusCode.NotFound,
        HttpStatusCode.Conflict,
        HttpStatusCode.RequestEntityTooLarge,
        HttpStatusCode.UnprocessableEntity,
        HttpStatusCode.TooManyRequests,
        HttpStatusCode.ServiceUnavailable
    ];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var accessToken = await tokenProvider.GetAccessToken();
        var user = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false);

        if (user.IsAuthenticated() is false || user.GetUserId() != userId)
            return new(HttpStatusCode.Unauthorized) { RequestMessage = request };

        //#if (multitenant == true)
        if (await HasToWaitForAnotherTenant(user))
            throw new HttpRequestException(HttpRequestError.ConnectionError, "The user's current tenant doesn't have the feature.");
        //#endif

        // An HttpClient refuses a request another one already sent.
        var appRequest = new HttpRequestMessage(request.Method, request.RequestUri) { Content = request.Content };

        foreach (var (name, values) in request.Headers)
        {
            appRequest.Headers.TryAddWithoutValidation(name, values);
        }

        appRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        if (appRequest.Content is not null)
        {
            await appRequest.Content.LoadIntoBufferAsync(cancellationToken); // It's sent again when the access token had to be refreshed.
        }

        appRequest.Options.Set(new HttpRequestOptionsKey<HttpStatusCode[]>(RequestOptionNames.AllowedStatusCodes), answersBsyncReads);

        try
        {
            return await httpClient.SendAsync(appRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (TransientException exp)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new HttpRequestException(HttpRequestError.ConnectionError, exp.Message, exp);
        }
        catch (KnownException exp)
        {
            return new((exp as RestException)?.StatusCode ?? HttpStatusCode.InternalServerError) { RequestMessage = request };
        }
        catch (HttpRequestException exp) when (exp.StatusCode is not null)
        {
            return new(exp.StatusCode.Value) { RequestMessage = request };
        }
    }

    //#if (multitenant == true)
    /// <summary>The tenant the user's data was last synced in.</summary>
    public static string TenantKey(Guid userId) => $"offline_tenant_{userId}";

    /// <summary>
    /// The items are the user's own in every tenant, but the feature comes from the one they are in. Without it the server refuses
    /// what waits here and has the device drop the rest, which is meant for a user who loses the feature, not for one who switches
    /// to a tenant that never gave it. So there the sync waits, as it does without a connection.
    /// </summary>
    private async Task<bool> HasToWaitForAnotherTenant(ClaimsPrincipal user)
    {
        var tenantId = user.GetTenantId()?.ToString();
        var isLastTenant = tenantId == await storageService.GetItem(TenantKey(userId));

        if (user.HasFeature(AppFeatures.Todo.Todo_Manage_Self) is false)
            return isLastTenant is false;

        if (isLastTenant is false)
        {
            await storageService.SetItem(TenantKey(userId), tenantId);
        }

        return false;
    }
    //#endif
}
