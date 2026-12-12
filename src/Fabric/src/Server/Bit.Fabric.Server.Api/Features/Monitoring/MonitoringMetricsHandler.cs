using System.Net.Http.Metrics;
using Bit.Fabric.Shared.Infrastructure.Services;

namespace Bit.Fabric.Server.Api.Features.Monitoring;

/// <summary>
/// Keeps the requests to customers' apps out of http.client.request.duration, which would hold a series for every address
/// monitoring watches: each round's timings are kept in the database.
/// </summary>
public sealed class MonitoringMetricsHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpMetricsEnrichmentContext.AddCallback(request, static context => context.AddCustomTag(AppBelemetryProcessor.NotExportedAttribute, true));
        return base.SendAsync(request, cancellationToken);
    }
}
