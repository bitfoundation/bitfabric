using System.Reflection;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.OutputCaching;
using Boilerplate.Server.Shared.Infrastructure.Services;

namespace Boilerplate.Tests.Features.Caching;

/// <summary>
/// The output cache may live in Redis, which a deployment doesn't empty, so a new version must not serve what the last one
/// rendered: each entry's key holds the version that made it.
/// </summary>
[TestClass]
public class ADeploymentDoesntServeTheLastOnesPagesTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ADeploymentDoesntServeTheLastOnesPages()
    {
        var store = new KeptEntries();

        await using var server = new AppTestServer();
        await server.Build(
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IOutputCacheStore>(store)),
            configureTestConfiguration: configuration => configuration["ResponseCaching:EnableOutputCaching"] = "true").Start(TestContext.CancellationToken);

        using var httpClient = new HttpClient();
        (await httpClient.GetAsync(new Uri(server.WebAppAddress, PageUrls.Terms), TestContext.CancellationToken)).EnsureSuccessStatusCode();

        var version = typeof(AppResponseCachePolicy).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var key = store.Entries.Keys.Single(key => key.Contains(PageUrls.Terms, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(version, key, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class KeptEntries : IOutputCacheStore
    {
        public ConcurrentDictionary<string, byte[]> Entries { get; } = [];

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult(Entries.GetValueOrDefault(key));

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken)
        {
            Entries[key] = value;
            return ValueTask.CompletedTask;
        }

        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
