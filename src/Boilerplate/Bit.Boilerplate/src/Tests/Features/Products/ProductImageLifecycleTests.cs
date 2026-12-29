//+:cnd:noEmit
using Bit.Bmage;
using FluentStorage.Storage;
using System.Collections.Concurrent;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.OutputCaching;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Shared.Features.Attachments;
using Boilerplate.Server.Api.Features.Products;
using Boilerplate.Server.Api.Features.Attachments;
using Boilerplate.Server.Api.Infrastructure.Services;
using Boilerplate.Server.Shared.Infrastructure.Services;

namespace Boilerplate.Tests.Features.Products;

/// <summary>
/// <c>DoNotParallelize</c>: products are created through the real <c>ProductController.Create</c>, whose ShortId follows
/// the highest one on a provider without its sequence, so two creates at the same moment collide, and the sweep of the
/// unused pictures is global.
/// </summary>
[TestClass, DoNotParallelize]
public class ProductImageLifecycleTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A product's pictures follow its form: those uploaded before the product exists end up on it in the form's order, the
    /// first as the main one; a save that changes them purges what shoppers' caches hold and refuses a form opened before
    /// it; and the file of one no product has any more goes with the retention job, with what a CDN keeps of it, or it is
    /// served forever at an address the shop already handed out.
    /// </summary>
    [TestMethod]
    public async Task ProductImageLifecycle()
    {
        var cancellationToken = TestContext.CancellationToken;
        var recorder = new RecordingOutputCacheStore();

        await using var server = await StartServer(recorder);
        await using var client = await SignInAdmin(server);

        var products = client.GetController<IProductController>();
        var httpClient = client.HttpClient;

        var (front, side, detail) = (Guid.CreateSequentialGuid(), Guid.CreateSequentialGuid(), Guid.CreateSequentialGuid());
        await UploadImage(httpClient, front, TestImageFactory.Red);
        await UploadImage(httpClient, side, TestImageFactory.Blue);
        await UploadImage(httpClient, detail, TestImageFactory.Green);

        var product = await products.Create(await NewProduct(client, [new() { Id = side, AltText = "The side" }, new() { Id = front, AltText = "The front" }]), cancellationToken);

        try
        {
            Assert.AreSequenceEqual(new[] { (side, "The side"), (front, "The front") }, product.Images.Select(image => (image.Id, image.AltText!)), "The pictures of the new-product form aren't on the product as the form had them.");

            // What a shopper holds, and the tags a CDN stored it under. Anonymous: a member's answers are kept off the edge.
            using var visitor = server.CreateRawHttpClient();
            var productTag = ProductCache.CreateTags([product.ShortId])[^1];
            var sideTag = await CacheTag(visitor, ImageUrl(side));

            var formBeforeTheChange = await products.Get(product.Id, cancellationToken);

            product.Images = [new() { Id = front, AltText = "The front" }, new() { Id = detail, AltText = "A detail" }];
            var updated = await products.Update(product, cancellationToken);

            Assert.AreSequenceEqual(new[] { (front, "The front"), (detail, "A detail") }, updated.Images.Select(image => (image.Id, image.AltText!)), "The product doesn't have the pictures it was saved with, in their order.");
            Assert.Contains(productTag, await PendingPurges(server), "Shoppers keep seeing the old pictures from the cache: no purge waits for the next batch.");

            formBeforeTheChange.Price = 51_000M;
            await Assert.ThrowsExactlyAsync<ConflictException>(() => products.Update(formBeforeTheChange, cancellationToken), "A form opened before the pictures changed overwrites them.");

            updated.Price = 51_000M;
            updated = await products.Update(updated, cancellationToken);
            Assert.HasCount(2, updated.Images, "Saving another field drops the pictures.");

            // ---- A picture no product has stays while a form could still be open, then goes with its files ----
            await server.RunRecurringJobNow(AttachmentsRetentionJobRunner.RecurringJobId, cancellationToken);
            Assert.HasCount(3, await StoredPaths(server, side), "A picture is deleted under the form that has just uploaded it.");

            await MakeOld(server, [front, side, detail]);
            var sidePaths = await StoredPaths(server, side);

            recorder.Reset();
            await server.RunRecurringJobNow(AttachmentsRetentionJobRunner.RecurringJobId, cancellationToken);

            Assert.IsEmpty(await StoredPaths(server, side), "The picture the form removed stays.");
            Assert.IsFalse(await AnyFileExists(server, sidePaths), "The removed picture's row is gone and its files stay, where nothing can name them again.");
            Assert.Contains(sideTag, recorder.EvictedTags, "A CDN keeps serving the removed picture.");
            Assert.HasCount(3, await StoredPaths(server, front), "A picture the product shows is deleted.");
            Assert.HasCount(3, await StoredPaths(server, detail), "A picture the product shows is deleted.");

            await products.Delete(updated.Id, updated.Version, cancellationToken);
            await server.RunRecurringJobNow(AttachmentsRetentionJobRunner.RecurringJobId, cancellationToken);

            Assert.IsEmpty(await StoredPaths(server, front), "A deleted product's picture stays.");
            await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => httpClient.GetByteArrayAsync($"{ImageUrl(front)}?v={Guid.NewGuid():N}", cancellationToken),
                "A deleted product's picture is still served to anyone at its address.");
        }
        finally
        {
            await DeleteProducts(server, [product.Id]);
        }
    }

    /// <summary>
    /// The picture's id comes from the client: it can neither overwrite a picture that is there, nor put on a product one
    /// that was never uploaded or that another product shows.
    /// </summary>
    [TestMethod]
    public async Task AProductTakesOnlyAPictureUploadedForIt()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = await StartServer(new());
        await using var client = await SignInAdmin(server);

        var products = client.GetController<IProductController>();

        var picture = Guid.CreateSequentialGuid();
        await UploadImage(client.HttpClient, picture, TestImageFactory.Red);

        var owner = await products.Create(await NewProduct(client, [new() { Id = picture, AltText = "The front" }]), cancellationToken);

        try
        {
            var before = await client.HttpClient.GetByteArrayAsync(ImageUrl(picture), cancellationToken);

            await Assert.ThrowsExactlyAsync<BadRequestException>(() => UploadImage(client.HttpClient, picture, TestImageFactory.Blue), "An upload naming a stored picture's id overwrites it.");
            Assert.AreSequenceEqual(before, await client.HttpClient.GetByteArrayAsync($"{ImageUrl(picture)}?v=2", cancellationToken), "The refused upload changed the picture.");

            var another = await NewProduct(client, [new() { Id = picture }]);
            await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => products.Create(another, cancellationToken), "A product takes another product's picture.");

            another.Images = [new() { Id = Guid.CreateSequentialGuid() }];
            await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => products.Create(another, cancellationToken), "A product takes a picture nobody uploaded, and shows a broken one.");

            Assert.AreEqual(picture, (await products.Get(owner.Id, cancellationToken)).Images.Single().Id, "The product lost its picture.");
        }
        finally
        {
            await DeleteProducts(server, [owner.Id]);
        }
    }

    /// <summary>
    /// A product's page gets a photo in a size and a compression made for looking at, and the photo itself stays as it was
    /// uploaded, for a size or a format a later version needs.
    /// </summary>
    [TestMethod]
    public async Task ALargePhotoIsShownSmallerAndKeptWhole()
    {
        await using var server = await StartServer(new());
        await using var client = await SignInAdmin(server);

        var picture = Guid.CreateSequentialGuid();
        await UploadImage(client.HttpClient, picture, TestImageFactory.Green, 3000, 1500);

        var shown = await client.HttpClient.GetByteArrayAsync(ImageUrl(picture, AttachmentKind.ProductImageLarge), TestContext.CancellationToken);
        var shownInfo = TestImageFactory.Identify(shown);
        Assert.AreEqual((2048, 1024), (shownInfo.Width, shownInfo.Height), "A product's page gets the photo larger than it shows it.");
        Assert.IsTrue(shown.AsSpan(12, 4).SequenceEqual("VP8 "u8), "A product's page gets the photo without loss, at several times its size.");

        var kept = await client.HttpClient.GetByteArrayAsync(ImageUrl(picture, AttachmentKind.ProductImageOriginal), TestContext.CancellationToken);
        var keptInfo = TestImageFactory.Identify(kept);
        Assert.AreEqual((3000, 1500), (keptInfo.Width, keptInfo.Height), "The uploaded photo is kept smaller than it was.");
        Assert.IsTrue(kept.AsSpan(12, 4).SequenceEqual("VP8L"u8), "The uploaded photo lost detail.");
    }

    private async Task<string?[]> PendingPurges(AppTestServer server)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().PendingCachePurges.Select(purge => purge.Tag).ToArrayAsync(TestContext.CancellationToken);
    }

    private async Task<AppTestServer> StartServer(RecordingOutputCacheStore recorder)
    {
        var server = new AppTestServer();

        await server.Build(
            configureTestApiAppServices: services =>
            {
                services.RemoveAll<IOutputCacheStore>();
                services.AddSingleton<IOutputCacheStore>(recorder);
            },
            configureTestConfiguration: configuration =>
            {
                // With a chat key the image analysis refuses a solid colour square as no product.
                configuration["AI:OpenAI:ChatApiKey"] = null;
                // The Cache-Tag a purge is compared with is only written for a response the edge may keep.
                configuration["ResponseCaching:EnableCdnEdgeCaching"] = "true";
            }).Start(TestContext.CancellationToken);

        return server;
    }

    private async Task<AppClient> SignInAdmin(AppTestServer server)
    {
        var client = server.CreateAppClient();
        string email = TestData.DefaultTestEmail, password = TestData.DefaultTestPassword;
        //#if (multitenant == true)
        // The seeded admin of the default store: a privileged session, a selected store and ProductCatalog_Manage.
        (email, password) = ("willow-admin@bitfabric.co", "12345678");
        //#endif
        Assert.IsFalse(await client.AuthManager.SignIn(new() { Email = email, Password = password }, TestContext.CancellationToken), "The admin is asked for a second factor.");

        return client;
    }

    private async Task<ProductDto> NewProduct(AppClient client, List<ProductImageDto> images) => new()
    {
        Id = Guid.CreateSequentialGuid(),
        Name = $"image-lifecycle-{Guid.NewGuid():N}",
        Price = 12_345M,
        IsPublished = true,
        CategoryId = (await client.GetController<ICategoryController>().Get(TestContext.CancellationToken)).First().Id,
        DescriptionText = "description",
        DescriptionHTML = "<p>description</p>",
        Images = images
    };

    /// <summary>A solid colour, at the 512 pixels the medium kind needs at least.</summary>
    private async Task UploadImage(HttpClient httpClient, Guid imageId, BmageRgba32 color, int width = 512, int height = 512)
    {
        using var form = new MultipartFormDataContent();
        using var fileContent = new ByteArrayContent(TestImageFactory.Solid(color, width, height));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(fileContent, "file", "product.png");

        using var response = await httpClient.PostAsync($"api/v1/Attachment/UploadProductImage/{imageId}", form, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private static string ImageUrl(Guid imageId, AttachmentKind kind = AttachmentKind.ProductImageMedium) => $"api/v1/Attachment/GetAttachment/{imageId}/{kind}";

    private async Task<string> CacheTag(HttpClient visitor, string url)
    {
        using var response = await visitor.GetAsync(url, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();
        Assert.IsTrue(response.Headers.TryGetValues(AppResponseCachePolicy.CacheTagHeaderName, out var tags), $"What a CDN keeps of {url} names no tag to purge it by.");

        return string.Concat(tags).Split(',')[0];
    }

    private async Task<string[]> StoredPaths(AppTestServer server, Guid imageId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Attachments.Where(attachment => attachment.Id == imageId).Select(attachment => attachment.Path!).ToArrayAsync(TestContext.CancellationToken);
    }

    private async Task<bool> AnyFileExists(AppTestServer server, string[] paths)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IStore>();

        foreach (var path in paths)
        {
            if (await store.ObjectExists(path, TestContext.CancellationToken))
                return true;
        }

        return false;
    }

    private async Task MakeOld(AppTestServer server, Guid[] imageIds)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var twoDaysAgo = DateTimeOffset.UtcNow.AddDays(-2);

        // One by one: MySQL's provider can map neither a collection parameter nor an inlined constant list.
        foreach (var imageId in imageIds)
        {
            await dbContext.Attachments.Where(attachment => attachment.Id == imageId).ExecuteUpdateAsync(setters => setters.SetProperty(attachment => attachment.CreatedOn, twoDaysAgo), TestContext.CancellationToken);
        }
    }

    private static async Task DeleteProducts(AppTestServer server, Guid[] productIds)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        foreach (var productId in productIds)
        {
            await dbContext.Products.IgnoreQueryFilters().Where(product => product.Id == productId).ExecuteDeleteAsync(CancellationToken.None);
        }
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
