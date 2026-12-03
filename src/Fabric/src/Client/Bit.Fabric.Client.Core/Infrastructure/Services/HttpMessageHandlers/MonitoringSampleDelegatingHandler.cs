using System.Net;
using System.Net.Http.Headers;
using Bit.Fabric.Shared.Features.Monitoring;

namespace Bit.Fabric.Client.Core.Infrastructure.Services.HttpMessageHandlers;

/// <summary>
/// Answers the files the projects pages download by address rather than through a controller, a history or an SLA
/// export, from the sample project while it answers (See <see cref="MonitoringSample"/>). Every other request goes on.
/// </summary>
internal class MonitoringSampleDelegatingHandler(IServiceProvider serviceProvider, HttpMessageHandler handler) : DelegatingHandler(handler)
{
    private static readonly string[] exports = [IMonitoringsController.ExportHistoryUri, IProjectSlaController.ExportCsvUri, IProjectSlaController.ExportPdfUri];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Get && request.RequestUri?.AbsolutePath is { } path
            && exports.Any(export => path.TrimStart('/').StartsWith(export, StringComparison.OrdinalIgnoreCase))
            && serviceProvider.GetRequiredService<MonitoringSample>() is var sample && await sample.Answers()
            && await sample.Export(path) is { } file)
        {
            var content = new ByteArrayContent(file.Content);
            content.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
            content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileNameStar = file.FileName };

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content, RequestMessage = request };
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
