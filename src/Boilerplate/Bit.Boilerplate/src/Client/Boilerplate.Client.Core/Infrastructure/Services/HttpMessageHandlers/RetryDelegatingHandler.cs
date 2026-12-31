namespace Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

public partial class RetryDelegatingHandler(HttpMessageHandler handler)
    : DelegatingHandler(handler)
{
    private const int maxAttempts = 3;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await base.SendAsync(request, cancellationToken);
            }
            catch (Exception exp) when (attempt < maxAttempts && CanRetry(request, exp))
            {
                var logScopeData = (Dictionary<string, object?>)request.Options.GetValueOrDefault(RequestOptionNames.LogScopeData)!;
                logScopeData["RetryCount"] = attempt;

                // About 2 seconds, then about 4: the random part keeps the apps a server lost at once from coming back at once.
                await Task.Delay(TimeSpan.FromSeconds(2 * attempt * (0.75 + Random.Shared.NextDouble() / 2)), cancellationToken);
            }
        }
    }

    private static bool CanRetry(HttpRequestMessage request, Exception exp)
    {
        if (AppEnvironment.IsDevelopment())
            return false;

        if (AppPlatform.IsBlazorHybridOrBrowser is false)
            return false; // Pre-rendering and Blazor Server.

        // A POST, PUT, PATCH or DELETE may fail after the server did its work, so only a read is sent again.
        if (request.Method != HttpMethod.Get && request.Method != HttpMethod.Head && request.Method != HttpMethod.Options)
            return false;

        // What our own server answered, an unexpected error of its included, it would answer again. A proxy or a CDN in front of
        // it answers with a status alone. A timeout carries no inner exception (See ExceptionDelegatingHandler), and
        // HttpClient's own limit leaves no time for another try.
        return exp is TransientException { InnerException: not null } or HttpRequestException { StatusCode: >= System.Net.HttpStatusCode.InternalServerError };
    }
}
