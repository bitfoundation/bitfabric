//+:cnd:noEmit
using System.Net;
using System.Net.Sockets;

namespace Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

public partial class ExceptionDelegatingHandler(PubSubService pubSubService,
                                                IStringLocalizer<AppStrings> localizer,
                                                JsonSerializerOptions jsonSerializerOptions,
                                                ClientExceptionHandlerBase exceptionHandler,
                                                HttpMessageHandler handler) : DelegatingHandler(handler)
{
    /// <summary>
    /// Just under HttpClient's own 100 seconds, which cancel the request the way its caller does, so nobody could tell a server that never answers from a page that was left.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(95);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var logScopeData = (Dictionary<string, object?>)request.Options.GetValueOrDefault(RequestOptionNames.LogScopeData)!;

        bool serverCommunicationSuccess = false;
        var isInternalRequest = request.HasExternalApiAttribute() is false;

        string? requestIdValue = null;

        HttpResponseMessage? response = null;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        try
        {
            try
            {
                response = await base.SendAsync(request, timeout.Token);

                if (response.Headers.TryGetValues("Request-Id", out var requestId))
                {
                    requestIdValue = requestId.First();
                    logScopeData["RequestId"] = requestIdValue;
                }

                serverCommunicationSuccess = true;

                // The caller reads these responses itself, e.g. /bitfabric/v1/health's report that comes with a 503.
                if (request.Options.TryGetValue(new HttpRequestOptionsKey<HttpStatusCode[]>(RequestOptionNames.AllowedStatusCodes), out var allowedStatusCodes)
                    && allowedStatusCodes.Contains(response.StatusCode))
                {
                    return response;
                }

                if (isInternalRequest && /* The following exception handling mechanism applies exclusively to responses from our own server. */
                    response.IsSuccessStatusCode is false &&
                    string.IsNullOrWhiteSpace(requestIdValue) is false &&
                    response.Content.Headers.ContentType?.MediaType?.Contains("application/json", StringComparison.InvariantCultureIgnoreCase) is true)
                {
                    var problemDetails = (await response.Content.ReadFromJsonAsync(jsonSerializerOptions.GetTypeInfo<AppProblemDetails>(), timeout.Token))!;

                    throw problemDetails;
                }

                if (isInternalRequest &&
                    response.IsSuccessStatusCode is false &&
                    string.IsNullOrWhiteSpace(requestIdValue) is false && /* Written by our own server (See UseRequestIdHeader), not by IIS, a reverse proxy or a CDN in front of it. */
                    response.Content.Headers.ContentType?.MediaType is "text/plain")
                {
                    // A plain localized message, such as AttachmentController's image validation errors
                    throw new BadRequestException(await response.Content.ReadAsStringAsync(timeout.Token));
                }

                if (response.StatusCode is HttpStatusCode.Unauthorized)
                {
                    throw new UnauthorizedException(localizer[nameof(AppStrings.YouNeedToSignIn)]);
                }
                if (response.StatusCode is HttpStatusCode.Forbidden)
                {
                    throw new ForbiddenException(localizer[nameof(AppStrings.ForbiddenException)]);
                }
                if (response.StatusCode is HttpStatusCode.TooManyRequests)
                {
                    throw new TooManyRequestsException(localizer[nameof(AppStrings.TooManyRequestsException)]);
                }

                response.EnsureSuccessStatusCode();

                // The generated client reads the answer after this handler is done, where neither the time limit nor the errors below reach it.
                if (request.HasWholeAnswer())
                {
                    await response.Content.LoadIntoBufferAsync(timeout.Token);
                }

                request.Options.Set(new(RequestOptionNames.LogLevel), LogLevel.Information);

                return response;
            }
            catch (ClientNotSupportedException)
            {
                pubSubService.Publish(ClientAppMessages.FORCE_UPDATE, persistent: true);
                throw;
            }
            // What the caller cancelled stays a cancellation, which no page shows.
            catch (Exception exp) when (cancellationToken.IsCancellationRequested is false
                && (exceptionHandler.IsTransientException(exp) || (exp is HttpRequestException && serverCommunicationSuccess is false)))
            {
                serverCommunicationSuccess = false; // Let's treat the server communication as failed if an exception is caught here.
                // With the cancellation inside it, the error would be ignored (See IgnoreException).
                throw timeout.IsCancellationRequested
                    ? new TransientException(localizer[nameof(AppStrings.TransientException)])
                    : new TransientException(localizer[nameof(AppStrings.TransientException)], exp);
            }
            finally
            {
                // A request its caller cancelled says nothing about the server.
                if (isInternalRequest && cancellationToken.IsCancellationRequested is false)
                {
                    pubSubService.Publish(ClientAppMessages.IS_ONLINE_CHANGED, serverCommunicationSuccess);

                    if (serverCommunicationSuccess is false || (int?)response?.StatusCode >= 500)
                    {
                        pubSubService.Publish(ClientAppMessages.SERVER_REQUEST_FAILED);
                    }
                }
            }
        }
        catch (Exception exp)
        {
            response?.Dispose(); // Only ever reached on a failure; the success path returns from the inner try.
            exp.WithData("RequestId", requestIdValue ?? "?"); // Connect the exception to its corresponding request id, if one exists.
            throw;
        }
    }
}
