using System.Net;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

/// <summary>
/// Sends bit Bsync's requests through the app's own <see cref="HttpClient"/>, so they carry the access token, refresh it and
/// report whether the app is online like every other request, and gives Bsync the server's answers instead of the exceptions
/// the app turns them into: Bsync decides by the answer whether to retry, to wait or to start over.
/// </summary>
public class OfflineSyncHttpHandler(HttpClient httpClient) : HttpMessageHandler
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
        // An HttpClient refuses a request another one already sent.
        var appRequest = new HttpRequestMessage(request.Method, request.RequestUri) { Content = request.Content };

        foreach (var (name, values) in request.Headers)
        {
            appRequest.Headers.TryAddWithoutValidation(name, values);
        }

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
}
