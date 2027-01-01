using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Bit.Fabric.Server.Api.Infrastructure.Services;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// The DNS a team adds its TXT records to, and Cloudflare for SaaS, which takes a verified host name pending and then
/// reports it active (See CloudflareCustomHostnames).
/// </summary>
public sealed class FakeCloudflare
{
    private readonly ConcurrentDictionary<string, ConcurrentBag<string>> txtRecords = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The host names bit Fabric handed Cloudflare, in order.</summary>
    public ConcurrentQueue<string> Created { get; } = new();

    /// <summary>The ids of the host names bit Fabric took back from Cloudflare, in order.</summary>
    public ConcurrentQueue<string> Deleted { get; } = new();

    public void Publish(string recordName, string value) => txtRecords.GetOrAdd(recordName, _ => []).Add(value);

    public sealed class Dns(FakeCloudflare cloudflare) : DomainVerification
    {
        public override Task<bool> IsVerified(string recordName, string token, CancellationToken cancellationToken)
            => Task.FromResult(cloudflare.txtRecords.TryGetValue(recordName, out var values) && values.Contains(token));
    }

    /// <summary>Answers Cloudflare's custom host names api, and passes every other request on.</summary>
    public sealed class Handler(FakeCloudflare cloudflare) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri is not { Host: "api.cloudflare.com" } uri || uri.AbsolutePath.Contains("/custom_hostnames") is false)
                return await base.SendAsync(request, cancellationToken);

            if (request.Method == HttpMethod.Delete)
            {
                cloudflare.Deleted.Enqueue(uri.Segments[^1]);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = Json("""{"success":true,"result":{"id":"gone"}}""") };
            }

            if (request.Method == HttpMethod.Post)
            {
                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                var hostname = System.Text.Json.JsonDocument.Parse(body).RootElement.GetProperty("hostname").GetString()!;
                cloudflare.Created.Enqueue(hostname);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = Json($$$$"""{"success":true,"result":{"id":"ch-{{{{hostname}}}}","status":"pending","ssl":{"status":"pending_validation"}}}""") };
            }

            var id = uri.Segments[^1];
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = Json($$$$"""{"success":true,"result":{"id":"{{{{id}}}}","status":"active","ssl":{"status":"active"}}}""") };
        }

        private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");
    }
}
