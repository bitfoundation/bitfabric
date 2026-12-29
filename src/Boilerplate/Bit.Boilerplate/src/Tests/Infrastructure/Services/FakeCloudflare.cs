using System.Text.Json.Nodes;
using Boilerplate.Server.Api.Infrastructure.Services;

namespace Boilerplate.Tests.Infrastructure.Services;

/// <summary>Answers a cache purge as Cloudflare does, and keeps the tags of each.</summary>
public sealed class FakeCloudflare : HttpMessageHandler
{
    private readonly Lock requestsLock = new();
    private readonly List<string[]> requests = [];

    /// <summary>The tags of each request, oldest first.</summary>
    public string[][] Requests { get { lock (requestsLock) return [.. requests]; } }

    /// <summary>The request, counted from 1, that is refused for coming too soon, with every one after it.</summary>
    public int? RefusesFrom { get; set; }

    public void Forget() { lock (requestsLock) requests.Clear(); }

    /// <summary>For <see cref="AppTestServer.Build"/>: the app purges through this instead of the real one.</summary>
    public void Use(IServiceCollection services) => services.AddHttpClient<ResponseCacheService>().ConfigurePrimaryHttpMessageHandler(() => this);

    /// <summary>For <see cref="AppTestServer.Build"/>: without a token and a zone the app sends no purge.</summary>
    public static void Configure(ConfigurationManager configuration)
    {
        configuration["Cloudflare:ApiToken"] = "a-test-token";
        configuration["Cloudflare:ZoneIds:0"] = "a-test-zone";
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;

        bool refused;
        lock (requestsLock)
        {
            requests.Add([.. body["tags"]!.AsArray().Select(tag => tag!.GetValue<string>())]);
            refused = requests.Count >= RefusesFrom;
        }

        return new(refused ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { success = refused is false })
        };
    }
}
