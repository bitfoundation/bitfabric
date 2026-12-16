//+:cnd:noEmit
using Bit.Bmage;
using System.Collections.Concurrent;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.OutputCaching;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Shared.Features.Attachments;
using Boilerplate.Server.Api.Infrastructure.Services;
using Boilerplate.Server.Shared.Infrastructure.Services;

namespace Boilerplate.Tests.Features.Products;

/// <summary>
/// <c>DoNotParallelize</c>: products are created through the real <c>ProductController.Create</c>, whose ShortId comes
/// from a coarse clock reading on a provider without its sequence, so two creates close together collide.
/// </summary>
[TestClass, DoNotParallelize]
public class ProductImageLifecycleTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A product's picture follows it: the picture uploaded on the new-product form, before the product exists, ends up on
    /// it; a picture changed while the form is open moves the product's version, so the form's stale save is refused
    /// rather than overwriting, and saves once re-read; a replaced or removed picture is purged from the caches that serve
    /// it, or shoppers keep seeing it; and deleting the product deletes its picture, which nothing else would, so it isn't
    /// served forever at an address the shop already handed out.
    /// </summary>
    [TestMethod]
    public async Task ProductImageLifecycle()
    {
        var recorder = new RecordingOutputCacheStore();

        await using var server = new AppTestServer();
        await server.Build(
            configureTestApiAppServices: services =>
            {
                services.RemoveAll<IOutputCacheStore>();
                services.AddSingleton<IOutputCacheStore>(recorder);
            },
            configureTestConfiguration: configuration =>
            {
                // With a chat key the image analysis refuses a solid colour square as no car.
                configuration["AI:OpenAI:ChatApiKey"] = null;
                // The Cache-Tag a purge is compared with is only written for a response the edge may keep.
                configuration["ResponseCaching:EnableCdnEdgeCaching"] = "true";
            }).Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        string email = TestData.DefaultTestEmail, password = TestData.DefaultTestPassword;
        //#if (multitenant == true)
        // The seeded store admin of the default store: a privileged session, a selected store and ProductCatalog_Manage.
        (email, password) = ("store-admin@bitfabric.co", "12345678");
        //#endif
        Assert.IsFalse(await client.AuthManager.SignIn(new() { Email = email, Password = password }, TestContext.CancellationToken), "The admin is asked for a second factor.");

        var products = client.GetController<IProductController>();
        var httpClient = client.HttpClient;
        var categoryId = (await client.GetController<ICategoryController>().Get(TestContext.CancellationToken)).First().Id;

        // As the new-product form does it: the id minted on the client, the picture uploaded before the product exists.
        var productId = Guid.CreateSequentialGuid();
        await UploadImage(httpClient, productId, TestImageFactory.Red);

        var product = await products.Create(new ProductDto
        {
            Id = productId,
            Name = $"image-lifecycle-{Guid.NewGuid():N}",
            Price = 12_345M,
            CategoryId = categoryId,
            DescriptionText = "description",
            DescriptionHTML = "<p>description</p>"
        }, TestContext.CancellationToken);

        try
        {
            Assert.IsTrue(product.HasPrimaryImage, "The picture uploaded on the new-product form isn't on the product, which shows a placeholder forever.");

            var imageUrl = $"api/v1/Attachment/GetAttachment/{productId}/{AttachmentKind.ProductPrimaryImageMedium}";

            // What a shopper holds, and the tag a CDN stored it under. Anonymous: a member's answers are kept off the edge.
            using var visitor = server.CreateRawHttpClient();
            using var before = await visitor.GetAsync($"{imageUrl}?v={product.Version}", TestContext.CancellationToken);
            before.EnsureSuccessStatusCode();
            Assert.IsTrue(before.Headers.TryGetValues(AppResponseCachePolicy.CacheTagHeaderName, out var servedTag), "A product picture a CDN keeps names no tag to purge it by.");

            var formBeforeTheUpload = await products.Get(productId, TestContext.CancellationToken);

            recorder.Reset();
            await UploadImage(httpClient, productId, TestImageFactory.Blue);

            Assert.Contains(string.Concat(servedTag).Split(',')[0], recorder.EvictedTags, $"Shoppers keep seeing the replaced picture from the cache. Purged: [{string.Join(", ", recorder.EvictedTags)}]");

            using (var after = await visitor.GetAsync($"{imageUrl}?cb={Guid.NewGuid():N}", TestContext.CancellationToken))
            {
                Assert.AreNotSequenceEqual(await before.Content.ReadAsByteArrayAsync(TestContext.CancellationToken), await after.Content.ReadAsByteArrayAsync(TestContext.CancellationToken),
                    "The replaced picture is still the one served.");
            }

            formBeforeTheUpload.Price = 51_000M;
            await Assert.ThrowsExactlyAsync<ConflictException>(() => products.Update(formBeforeTheUpload, TestContext.CancellationToken),
                "A form opened before the picture changed overwrites the product.");

            var reread = await products.Get(productId, TestContext.CancellationToken);
            reread.Price = 51_000M;
            var updated = await products.Update(reread, TestContext.CancellationToken);
            Assert.AreEqual(51_000M, updated.Price, "Once re-read, the same edit is still refused.");
            Assert.IsTrue(updated.HasPrimaryImage, "Saving another field drops the picture.");

            recorder.Reset();
            await client.GetController<IAttachmentController>().DeleteProductPrimaryImage(productId, TestContext.CancellationToken);
            Assert.Contains(string.Concat(servedTag).Split(',')[0], recorder.EvictedTags, "Shoppers keep seeing the removed picture from the cache.");

            await UploadImage(httpClient, productId, TestImageFactory.Green);
            Assert.AreEqual(2, await CountAttachments(server, productId), "The product has no picture, so deleting it proves nothing.");

            product = await products.Get(productId, TestContext.CancellationToken);
            await products.Delete(productId, product.Version, TestContext.CancellationToken);

            Assert.AreEqual(0, await CountAttachments(server, productId), "A deleted product's picture stays.");
            await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => httpClient.GetByteArrayAsync(imageUrl, TestContext.CancellationToken),
                "A deleted product's picture is still served to anyone at its address.");
        }
        finally
        {
            try
            {
                var leftover = await products.Get(productId, CancellationToken.None);
                await products.Delete(leftover.Id, leftover.Version, CancellationToken.None);
            }
            catch (Exception) { }
        }
    }

    /// <summary>A solid colour, at the 512 pixels the medium kind needs at least.</summary>
    private async Task UploadImage(HttpClient httpClient, Guid productId, BmageRgba32 color)
    {
        using var form = new MultipartFormDataContent();
        using var fileContent = new ByteArrayContent(TestImageFactory.Solid(color, 512, 512));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(fileContent, "file", "product.png");

        using var response = await httpClient.PostAsync($"api/v1/Attachment/UploadProductPrimaryImage/{productId}", form, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task<int> CountAttachments(AppTestServer server, Guid productId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Attachments.CountAsync(attachment => attachment.Id == productId, TestContext.CancellationToken);
    }

    /// <summary>Records the tags evicted, which are the ones sent to the CDN too, and stores nothing.</summary>
    private sealed class RecordingOutputCacheStore : IOutputCacheStore
    {
        private readonly ConcurrentBag<string> evictedTags = [];

        public string[] EvictedTags => [.. evictedTags];

        public void Reset() => evictedTags.Clear();

        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken)
        {
            evictedTags.Add(tag);
            return ValueTask.CompletedTask;
        }

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
