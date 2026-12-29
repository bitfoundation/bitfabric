using Bit.Fabric.Server.Api.Features.Attachments;
using Bit.Fabric.Server.Api.Features.Caching;
using Bit.Fabric.Server.Shared.Infrastructure.Services;
using Microsoft.AspNetCore.OutputCaching;

namespace Bit.Fabric.Server.Api.Infrastructure.Services;

/// <summary>
///
/// The bit-bp project template sets up:
/// 1. `Static` file caching on browsers and CDN edge servers.
/// 2. Caching JSON and dynamic files responses on CDN edge servers and ASP.NET Core's Output Cache by using `AppResponseCache` attribute in controllers like `StatisticsController`, `AttachmentController` and minimal apis.
/// 3. Caching pre-rendered HTML results of Blazor pages on CDN edge servers and ASP.NET Core's Output by using `AppResponseCache` attribute in pages like HomePage.razor
///
/// - Note: Both the output cache and the CDN edge cache are purged by tag, and the tag is the request path alone
///   (See <see cref="AppResponseCachePolicy.CreateCacheTag(string)"/>). So the path passed to <see cref="PurgeCache(string[])"/>
///   must match the request path exactly, while its query string is irrelevant: every variant of the path is purged at once.
/// </summary>
public partial class ResponseCacheService
{
    /// <summary>The most tags Cloudflare takes in one purge request, on every plan.</summary>
    public const int MaxTagsPerRequest = 100;

    // Required by AddHttpClient<ResponseCacheService> even when no CDN is configured: the typed client factory only
    // knows how to build this service through a constructor that takes an HttpClient.
    [AutoInject] private HttpClient httpClient = default!;
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private IOutputCacheStore outputCacheStore = default!;
    [AutoInject] private ServerApiSettings serverApiSettings = default!;
    [AutoInject] private JsonSerializerOptions jsonSerializerOptions = default!;
    [AutoInject] private IBackgroundJobClientV2 backgroundJobClient = default!;
    [AutoInject] private ApiServerExceptionHandler serverExceptionHandler = default!;

    /// <summary>For responses tagged by their path, which is the default.</summary>
    public async Task PurgeCache(params string[] relativePaths)
    {
        await PurgeCacheTags([.. relativePaths.Select(AppResponseCachePolicy.CreateCacheTag)]);
    }

    /// <summary>
    /// For responses tagged by an <see cref="AppResponseCacheAttribute.CacheTagTemplate"/>. Both the output cache
    /// entry and the CDN edge entry are stored under the tag (See <see cref="AppResponseCachePolicy"/>).
    /// Call it once the change is saved, or save the tags with it (See <see cref="PendingCachePurgeExtensions.PurgeOnceSaved"/>).
    /// </summary>
    public async Task PurgeCacheTags(params string[] cacheTags)
    {
        await dbContext.PurgeOnceSaved(cacheTags, default);
        await dbContext.SaveChangesAsync();
        await PurgeNow(cacheTags);
    }

    /// <summary>Clears this app's own cache and starts a run of <see cref="CachePurgeJobRunner"/> for the CDN's.</summary>
    public async Task PurgeNow(string[] cacheTags)
    {
        try
        {
            await EvictFromOutputCache(cacheTags, default);

            backgroundJobClient.Enqueue<CachePurgeJobRunner>(runner => runner.PurgePending(CancellationToken.None));
        }
        catch (Exception exp)
        {
            // The change and its tags are saved, so the job's next run does it.
            serverExceptionHandler.Handle(exp, new() { { "Tags", string.Join(", ", cacheTags) } });
        }
    }

    /// <summary>For <see cref="CachePurgeJobRunner"/>, which keeps what is left to purge: throws unless every cache confirmed.</summary>
    public async Task PurgeAndWait(string[] cacheTags, CancellationToken cancellationToken)
    {
        await EvictFromOutputCache(cacheTags, cancellationToken);
        if (serverApiSettings.Cloudflare?.Configured is true)
        {
            await PurgeCloudflareTags(cacheTags, cancellationToken);
        }
    }

    private async Task EvictFromOutputCache(string[] tags, CancellationToken cancellationToken)
    {
        foreach (var tag in tags)
        {
            await outputCacheStore.EvictByTagAsync(tag, cancellationToken);
        }
    }

    /// <summary>
    /// The template <see cref="AttachmentController.GetAttachment"/> is tagged by: one tag per attachment rather than
    /// per url, so every kind and every <c>?v=</c> of it is purged together and the tag survives an api version bump.
    /// </summary>
    public const string AttachmentCacheTagTemplate = "Attachment-{attachmentId}";

    /// <summary>Every response of one attachment, product image and profile image alike.</summary>
    public async Task PurgeAttachmentCache(params Guid[] attachmentIds)
    {
        await PurgeCacheTags([.. attachmentIds.Select(attachmentId => AttachmentCacheTagTemplate.Replace("{attachmentId}", attachmentId.ToString()).ToLowerInvariant())]);
    }

    /// <summary>
    /// Purges the edge cache by cache-tag, the way the output cache is purged. <see cref="AppResponseCachePolicy"/>
    /// stamps every edge cacheable response with a <c>Cache-Tag</c> header carrying the same tag, so one call here
    /// invalidates the page under every query string it was cached with and on every hostname of the zone - neither of
    /// which a purge by URL could do, since the edge keeps a separate entry per full URL.
    /// Purge by tag is available on all Cloudflare plans, including the free one.
    /// Throws unless every zone confirms the purge. Also used by <see cref="CloudflareHealthCheck"/>.
    /// </summary>
    public virtual async Task PurgeCloudflareTags(string[] tags, CancellationToken cancellationToken)
    {
        var apiToken = serverApiSettings.Cloudflare!.ApiToken;

        foreach (var zoneId in serverApiSettings.Cloudflare.ZoneIds)
        {
            foreach (var tagsChunk in tags.Chunk(MaxTagsPerRequest))
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, $"{zoneId}/purge_cache");
                request.Headers.Add("Authorization", $"Bearer {apiToken}");
                request.Content = JsonContent.Create(new { tags = tagsChunk });
                using var response = await httpClient.SendAsync(request, cancellationToken);

                // The status code alone does not say whether the purge happened: Cloudflare reports that in the body's
                // `success` flag and gives the reason in `errors`. A purge that quietly did nothing is the worst
                // outcome here, since the stale page then sits on the edge until it expires on its own.
                if (response.IsSuccessStatusCode is false)
                    throw new InvalidOperationException($"Cloudflare cache purge of zone '{zoneId}' failed with {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(cancellationToken)}");

                var result = await response.Content.ReadFromJsonAsync(jsonSerializerOptions.GetTypeInfo<CloudflarePurgeResponse>(), cancellationToken);

                if (result?.Success is not true)
                {
                    var errors = result?.Errors?.Select(err => $"{err.Code}: {err.Message}") ?? [];
                    throw new InvalidOperationException($"Cloudflare cache purge of zone '{zoneId}' was rejected. {string.Join(" | ", errors)}".Trim());
                }
            }
        }
    }
}
