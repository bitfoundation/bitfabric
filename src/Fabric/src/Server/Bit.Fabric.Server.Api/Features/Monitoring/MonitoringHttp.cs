using System.Net;
using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Server.Api.Features.Monitoring.Services.Scanners;

namespace Bit.Fabric.Server.Api.Features.Monitoring;

public static class MonitoringHttp
{
    /// <summary>The one http client every request to a customer's app goes through (See PublicAddressGuard).</summary>
    public const string ClientName = "Monitoring";

    public static IServiceCollection AddMonitoring(this IServiceCollection services)
    {
        services.AddScoped<ProjectAddressProbe>();
        services.AddScoped<ProjectIcons>();
        services.AddScoped<MonitoringOAuthClient>();
        services.AddScoped<ProjectProber>();
        services.AddSingleton<ProjectLandings>();
        services.AddScoped<ProjectTexts>();
        services.AddScoped<ProjectIncidentTracker>();
        services.AddScoped<ProjectAlerter>();
        services.AddScoped<StatusPageService>();
        services.AddScoped<CloudflareCustomHostnames>();
        services.AddScoped<StatusPageHostNames>();
        services.AddScoped<ProjectProbeJobRunner>();
        services.AddScoped<ProjectProbesRetentionJobRunner>();
        services.AddScoped<ProjectEscalationJobRunner>();
        services.AddScoped<ProjectSlaReports>();
        services.AddScoped<MonitoringsService>();
        services.AddScoped<ProjectTroubleshootPrompts>();
        services.AddScoped<Projects.ProjectsService>();
        services.AddScoped<Projects.ProjectLinker>();
        services.AddScoped<Projects.TeamDeparture>();
        services.AddScoped<ProjectIncidentsService>();
        services.AddScoped<ProjectHistoryExport>();

        // The scanners, each read through the guarded client below; the TLS handshake and RDAP are behind
        // interfaces the tests replace.
        services.AddScoped<ScanHttp>();
        services.AddScoped<SitemapReader>();
        services.AddScoped<IProjectScanner, SecurityScanner>();
        services.AddScoped<IProjectScanner, SeoScanner>();
        services.AddScoped<IProjectScanner, DomainAndCertificateScanner>();
        // The browser scans, run by bit Fabric's Lighthouse service when Monitoring:LighthouseUrl names it.
        services.AddScoped<LighthouseClient>();
        services.AddScoped<IProjectScanner, PerformanceScanner>();
        services.AddScoped<IProjectScanner, AccessibilityScanner>();
        services.AddScoped<ICertificateInspector, TlsCertificateInspector>();
        services.AddScoped<IDomainRegistrationLookup, RdapDomainRegistrationLookup>();
        services.AddScoped<ProjectScanScheduler>();
        services.AddScoped<ProjectScanReader>();
        services.AddScoped<ProjectScanJobRunner>();
        services.AddScoped<ProjectScanWeeklyJobRunner>();
        services.AddScoped<ProjectScansEmailJobRunner>();
        services.AddScoped<ProjectScansMcpTools>();

        // RDAP's servers are on the public internet, never a customer's address, so they get a client of their own that
        // follows a registry's redirect; its connections still go through the guard.
        services.AddHttpClient(RdapDomainRegistrationLookup.ClientName, (serviceProvider, httpClient) =>
        {
            httpClient.Timeout = serviceProvider.GetRequiredService<IOptions<ServerApiSettings>>().Value.Monitoring.ScanRequestTimeout;
            httpClient.MaxResponseContentBufferSize = 1024 * 1024;
            httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/rdap+json, application/json");
            httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("bitFabric-Monitoring/1.0 (+https://bitfabric.co)");
        })
        .UseSocketsHttpHandler((handler, _) =>
        {
            handler.MaxAutomaticRedirections = 3;
            handler.ConnectCallback = (context, cancellationToken) => PublicAddressGuard.Connect(context, allowLocalAddresses: false, cancellationToken);
        });

#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers is still marked experimental.
        // bit Fabric's own Lighthouse service on a network of its own, never a customer's address: no public-address guard,
        // and no retries or attempt timeouts, since a page's run takes a minute and running it twice costs a Chrome.
        services.AddHttpClient(LighthouseClient.ClientName, (serviceProvider, httpClient) =>
        {
            var settings = serviceProvider.GetRequiredService<IOptions<ServerApiSettings>>().Value;
            if (string.IsNullOrWhiteSpace(settings.Monitoring.LighthouseUrl) is false)
            {
                httpClient.BaseAddress = new Uri($"{settings.Monitoring.LighthouseUrl.TrimEnd('/')}/");
            }
            httpClient.Timeout = settings.Monitoring.LighthouseRequestTimeout;
            httpClient.MaxResponseContentBufferSize = 4 * 1024 * 1024;
        })
        .RemoveAllResilienceHandlers();

        services.AddHttpClient(ClientName, (serviceProvider, httpClient) =>
        {
            var settings = serviceProvider.GetRequiredService<IOptions<ServerApiSettings>>().Value;
            httpClient.Timeout = settings.Monitoring.RequestTimeout;
            // A report is a few KB and an app's icon far less than this; anything bigger is neither.
            httpClient.MaxResponseContentBufferSize = 1024 * 1024;
            httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("bitFabric-Monitoring/1.0 (+https://bitfabric.co)");
        })
        // Configuring the shared handler rather than replacing it keeps ConfigureHttpClientDefaults' TLS floor here.
        .UseSocketsHttpHandler((handler, serviceProvider) =>
        {
            var allowLocalAddresses = serviceProvider.GetRequiredService<IOptions<ServerApiSettings>>().Value.Monitoring.AllowLocalAddresses;

            // A redirect would arrive somewhere the guard never saw; the app's own address must answer.
            handler.AllowAutoRedirect = false;
            handler.ConnectCallback = (context, cancellationToken) => PublicAddressGuard.Connect(context, allowLocalAddresses, cancellationToken);
            // A round reuses the connection the one before it left open, so it times the app's server and the way to it,
            // not DNS, TCP and TLS every minute: an idle connection outlives the minute between rounds, and the handler is
            // kept for good below. Every connection still ends after 15 minutes, so a changed DNS record is followed, and
            // the guard sees each new connection's address.
            handler.PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5);
            handler.PooledConnectionLifetime = TimeSpan.FromMinutes(15);
        })
        .AddHttpMessageHandler(() => new MonitoringMetricsHandler())
        .SetHandlerLifetime(Timeout.InfiniteTimeSpan)
        // No retries and no circuit breaker: a round measures one attempt, as a visitor makes it, and one client name
        // serves every customer's app, so a breaker opened by one app that doesn't answer would fail all the others.
        .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001

        return services;
    }

    /// <summary>How many redirects within the app a request follows: the template's <c>/</c> to <c>/en-US/</c> takes one.</summary>
    public const int MaxRedirects = 3;

    /// <summary>
    /// A GET that follows redirects within the same origin, as a visitor's browser would: an app made from the template
    /// sends <c>/</c> to <c>/en-US/</c>. One to another origin isn't followed, since the guard approved only this one,
    /// and the response that asks for it is returned instead. Each answer is read whole, so the client's limits on time
    /// and size hold for its body too.
    /// </summary>
    public static async Task<HttpResponseMessage> GetFollowingSameOriginRedirects(this HttpClient http, string url, CancellationToken cancellationToken, int maxRedirects = MaxRedirects)
    {
        var uri = new Uri(url);

        for (var redirects = 0; ; redirects++)
        {
            var response = await http.GetAsync(uri, HttpCompletionOption.ResponseContentRead, cancellationToken);

            if (redirects == maxRedirects || SameOriginRedirect(uri, response) is not { } next)
                return response;

            response.Dispose();
            uri = next;
        }
    }

    /// <summary>Nothing is there: a 404, or the redirect to its not-found page an app of one deployment answers instead.</summary>
    public static bool IsGone(HttpStatusCode? status) => status is HttpStatusCode.NotFound || (int?)status is >= 300 and < 400;

    /// <summary>Where <paramref name="response"/> to <paramref name="asked"/> sends the client within the same origin, if it does.</summary>
    public static Uri? SameOriginRedirect(Uri asked, HttpResponseMessage response)
        => Redirect(asked, response) is { } next && IsSameOrigin(asked, next) ? next : null;

    /// <summary>Where <paramref name="response"/> to <paramref name="asked"/> sends the client on another origin, if it does.</summary>
    public static Uri? OtherOriginRedirect(Uri asked, HttpResponseMessage response)
        => Redirect(asked, response) is { } next && IsSameOrigin(asked, next) is false ? next : null;

    private static Uri? Redirect(Uri asked, HttpResponseMessage response)
        => (int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } location ? new Uri(asked, location) : null;

    private static bool IsSameOrigin(Uri one, Uri other)
        => string.Equals(one.GetLeftPart(UriPartial.Authority), other.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
}
