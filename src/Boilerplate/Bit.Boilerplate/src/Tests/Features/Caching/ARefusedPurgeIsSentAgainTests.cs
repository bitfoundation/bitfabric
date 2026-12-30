using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Boilerplate.Server.Api.Features.Caching;

namespace Boilerplate.Tests.Features.Caching;

/// <summary>
/// <c>DoNotParallelize</c>: a run takes every pending purge of the database, those of a concurrent test's changes too.
/// </summary>
[TestClass, DoNotParallelize]
public class ARefusedPurgeIsSentAgainTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A new profile picture takes the old one's place on the CDN at once. When the app's own cache doesn't answer, or the
    /// CDN refuses the purge, such as with an expired token, the upload still succeeds and every run tries again, until no
    /// cache holds the old picture.
    /// </summary>
    [TestMethod]
    public async Task ARefusedPurge_Should_BeSentAgain_UntilItIsConfirmed()
    {
        var cancellationToken = TestContext.CancellationToken;
        var cloudflare = new FakeCloudflare();
        var ownCache = new OwnCache();

        await using var server = new AppTestServer();
        await server.Build(
            configureTestApiAppServices: services =>
            {
                cloudflare.Use(services);
                services.Replace(ServiceDescriptor.Singleton<IOutputCacheStore>(ownCache));
            },
            configureTestConfiguration: FakeCloudflare.Configure).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var tag = $"attachment-{userId}";

        await UploadPicture(client.HttpClient);
        Assert.IsFalse(await IsPending(), "A first picture, which no cache holds, spends one of the CDN's purges.");

        await UploadPicture(client.HttpClient);
        await WaitUntilPurged();
        Assert.AreEqual(1, TimesSent(), "The CDN isn't asked to drop the old picture as soon as there is a new one.");

        ownCache.Answers = false;
        await UploadPicture(client.HttpClient);
        Assert.IsTrue(await IsPending());

        ownCache.Answers = true;
        cloudflare.RefusesFrom = 1;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => server.RunRecurringJobNow(CachePurgeJobRunner.RecurringJobId, cancellationToken));
        Assert.AreEqual(2, TimesSent());
        Assert.IsTrue(await IsPending(), "A purge the CDN refused is forgotten.");

        cloudflare.RefusesFrom = null;
        await server.RunRecurringJobNow(CachePurgeJobRunner.RecurringJobId, cancellationToken);
        Assert.AreEqual(3, TimesSent());
        Assert.IsFalse(await IsPending(), "A purge the CDN confirmed is sent again and again.");

        int TimesSent() => cloudflare.Requests.Count(tags => tags.Contains(tag));

        async Task<bool> IsPending()
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();

            return await scope.ServiceProvider.GetRequiredService<AppDbContext>().PendingCachePurges.AnyAsync(purge => purge.Tag == tag, cancellationToken);
        }

        async Task WaitUntilPurged()
        {
            var run = await server.WaitForBackgroundJob<CachePurgeJobRunner>(predicate: null, cancellationToken);
            await server.WaitForBackgroundJobToSucceed(run.Id, cancellationToken);
            Assert.IsFalse(await IsPending());
        }
    }

    private async Task UploadPicture(HttpClient httpClient)
    {
        using var form = new MultipartFormDataContent();
        using var picture = new ByteArrayContent(TestImageFactory.Solid(TestImageFactory.Teal, 512, 512));
        picture.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(picture, "file", "picture.png");

        using var response = await httpClient.PostAsync("api/v1/Attachment/UploadUserProfileImage", form, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Keeps nothing, and doesn't answer a purge while it is told not to, as Redis when it is down.</summary>
    private sealed class OwnCache : IOutputCacheStore
    {
        public bool Answers { get; set; } = true;

        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken) => Answers ? ValueTask.CompletedTask : throw new TimeoutException();

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
