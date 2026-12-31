//+:cnd:noEmit
using Bit.Bsync;
using System.IO.Compression;
using FluentStorage.Storage;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Shared.Features.OfflineSync;
using Boilerplate.Server.Api.Features.OfflineSync;
using Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Todo;

/// <summary>
/// To-do items and their photos between the devices of a user, each an <see cref="AppClient"/> with the app's own
/// <see cref="OfflineDb"/>, kept in a temp folder of its own here, as on Blazor Server. <see cref="OfflineTodoSyncTests"/>
/// does it in a browser.
/// </summary>
[TestClass]
public class OfflineTodoDevicesTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task WhatADeviceChangesOffline_Should_ReachTheOtherDevices()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var phoneClient = server.CreateAppClient();
        var (email, userId) = await CreateUser(phoneClient);
        await using var laptopClient = server.CreateAppClient();
        await SignInAgain(laptopClient, email, userId);

        var phone = await Open(phoneClient);
        var laptop = await Open(laptopClient);

        // Added offline, with a photo: only the phone has it.
        phone.Pause();
        var milkPhoto = TestImageFactory.Solid(TestImageFactory.Red, 64, 64);
        var id = (await phone.TodoItems.SaveAsync(new() { Title = "Buy milk", Photos = [await Import(phone, milkPhoto)] }, TestContext.CancellationToken)).Id;

        await Sync(laptop);
        Assert.IsNull(await laptop.TodoItems.GetAsync(id, TestContext.CancellationToken), "The item left the phone while it was offline.");

        phone.Resume();
        await Sync(phone);
        await Sync(laptop);

        var onLaptop = (await laptop.TodoItems.GetAsync(id, TestContext.CancellationToken))!;
        Assert.AreEqual("Buy milk", onLaptop.Title);
        Assert.AreSequenceEqual(milkPhoto, (await laptop.ReadFile(onLaptop.Photos.Single(), TestContext.CancellationToken))!);

        // Different parts of it changed on both: everything stays, more photos than one device may add included, and nobody is asked.
        phone.Pause();
        laptop.Pause();
        var bluePhoto = TestImageFactory.Solid(TestImageFactory.Blue, 64, 64);
        List<BsyncBlobReference> laptopPhotos = [];
        while (laptopPhotos.Count < OfflineTodoItemDto.MaxPhotosCount - 1)
        {
            laptopPhotos.Add(await Import(laptop, bluePhoto));
        }
        await Change(phone, id, item => item.IsDone = true, await Import(phone, TestImageFactory.Solid(TestImageFactory.Green, 64, 64)));
        await Change(laptop, id, item => item.Title = "Buy oat milk", [.. laptopPhotos]);
        await SyncEach(laptop, phone, laptop);
        const int photosCount = OfflineTodoItemDto.MaxPhotosCount + 1;

        foreach (var device in new[] { phone, laptop })
        {
            var item = (await device.TodoItems.GetAsync(id, TestContext.CancellationToken))!;
            Assert.IsTrue(item.IsDone);
            Assert.AreEqual("Buy oat milk", item.Title);
            Assert.HasCount(photosCount, item.Photos);

            foreach (var photo in item.Photos)
            {
                Assert.IsNotNull(await device.ReadFile(photo, TestContext.CancellationToken), "A photo of the other device can't be downloaded.");
            }
        }

        // Renamed on both: the one that syncs last asks, and the title chosen there reaches the other one.
        phone.Pause();
        laptop.Pause();
        await Change(laptop, id, item => item.Title = "Buy bread");
        await Change(phone, id, item => item.Title = "Buy butter");
        await SyncEach(laptop, phone);

        var conflict = (await phone.TodoItems.GetConflictsAsync(cancellationToken: TestContext.CancellationToken)).Single();
        Assert.AreEqual("Buy butter", conflict.Local.Title);
        Assert.AreEqual("Buy bread", conflict.Server.Title);

        await phone.TodoItems.ResolveConflictAsync(id, OfflineTodoItemConflicts.Merge(conflict, conflict.Local.Title), conflict.Server.UpdatedAt, TestContext.CancellationToken);
        await SyncEach(phone, laptop);

        onLaptop = (await laptop.TodoItems.GetAsync(id, TestContext.CancellationToken))!;
        Assert.AreEqual("Buy butter", onLaptop.Title);
        Assert.HasCount(photosCount, onLaptop.Photos);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var item = await scope.ServiceProvider.GetRequiredService<AppDbContext>().TodoItems.IgnoreQueryFilters().Include(item => item.Photos).SingleAsync(item => item.Id == id, TestContext.CancellationToken);
            Assert.AreEqual(userId, item.UserId);
            Assert.AreEqual("Buy butter", item.Title);
            Assert.HasCount(photosCount, item.Photos);
        }

        await laptop.TodoItems.DeleteAsync(id, TestContext.CancellationToken);
        await SyncEach(laptop, phone);

        Assert.IsNull(await phone.TodoItems.GetAsync(id, TestContext.CancellationToken), "The deleted item is still on the other device.");

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            Assert.IsFalse(await scope.ServiceProvider.GetRequiredService<AppDbContext>().TodoItems.IgnoreQueryFilters().AnyAsync(item => item.Id == id, TestContext.CancellationToken));
        }
    }

    [TestMethod]
    public async Task ItemsAndPhotos_Should_BeOutOfOtherUsersReach()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var ownerClient = server.CreateAppClient();
        await CreateUser(ownerClient);
        var owner = await Open(ownerClient);

        var id = (await owner.TodoItems.SaveAsync(new() { Title = "Buy milk", Photos = [await Import(owner, TestImageFactory.Solid(TestImageFactory.Teal, 64, 64))] }, TestContext.CancellationToken)).Id;
        await Sync(owner);

        await using var otherClient = server.CreateAppClient();
        await CreateUser(otherClient);
        var other = await Open(otherClient);
        await Sync(other);

        Assert.IsEmpty(await other.GetTodoItems(TestContext.CancellationToken));

        var photo = (await owner.TodoItems.GetAsync(id, TestContext.CancellationToken))!.Photos.Single();
        using (await ownerClient.HttpClient.GetAsync($"{OfflineSyncRoutes.Files}/{photo.Sha256}", TestContext.CancellationToken)) { }
        var refusal = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => otherClient.HttpClient.GetAsync($"{OfflineSyncRoutes.Files}/{photo.Sha256}", TestContext.CancellationToken), "Knowing a photo's hash was enough to read it.");
        Assert.AreEqual(HttpStatusCode.NotFound, refusal.StatusCode);

        // An item saved under someone else's id is refused, stays on the device that made it, and changes nothing of theirs.
        await other.TodoItems.SaveAsync(new() { Id = id, Title = "Not yours" }, TestContext.CancellationToken);
        await Sync(other);

        Assert.AreEqual(BsyncItemState.Rejected, (await other.TodoItems.GetItemStatusAsync(id, TestContext.CancellationToken))!.State);
        Assert.AreEqual("Not yours", (await other.TodoItems.GetAsync(id, TestContext.CancellationToken))!.Title);

        await Sync(owner);
        Assert.AreEqual("Buy milk", (await owner.TodoItems.GetAsync(id, TestContext.CancellationToken))!.Title);

        await using var anonymous = server.CreateAppClient();
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => anonymous.HttpClient.GetAsync($"{OfflineSyncRoutes.Files}/{photo.Sha256}", TestContext.CancellationToken));
    }

    /// <summary>One address syncs every class of items, so each class asks for its feature itself.</summary>
    [TestMethod]
    public async Task AUserWithoutTheFeature_Should_SyncNothing()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await CreateUser(client);
        var device = await Open(client);

        var id = (await device.TodoItems.SaveAsync(new() { Title = "Buy milk" }, TestContext.CancellationToken)).Id;
        await Sync(device);

        await TestAccountUtils.LeaveTheMembersUserGroup(server, userId, TestContext.CancellationToken);
        await client.AuthManager.RefreshToken(requestedBy: nameof(AUserWithoutTheFeature_Should_SyncNothing));

        var refusedId = (await device.TodoItems.SaveAsync(new() { Title = "Buy bread" }, TestContext.CancellationToken)).Id;
        await Sync(device);

        Assert.AreEqual(BsyncItemState.Rejected, (await device.TodoItems.GetItemStatusAsync(refusedId, TestContext.CancellationToken))!.State);
        Assert.IsNull(await device.TodoItems.GetAsync(id, TestContext.CancellationToken), "The device kept an item its user may no longer read.");

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var titles = await scope.ServiceProvider.GetRequiredService<AppDbContext>().TodoItems.IgnoreQueryFilters().Where(item => item.UserId == userId).Select(item => item.Title).ToArrayAsync(TestContext.CancellationToken);
        Assert.AreSequenceEqual(new[] { "Buy milk" }, titles);
    }

    [TestMethod]
    public async Task AUserWhoseSpaceIsFull_Should_UploadNoMore()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await CreateUser(client);
        var device = await Open(client);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.SyncedFiles.AddAsync(new() { UserId = userId, Sha256 = new('0', 64), Size = SyncedFilesAccess.MaxSizePerUserBytes, LastUsedOn = DateTimeOffset.UtcNow }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        var id = (await device.TodoItems.SaveAsync(new() { Title = "Buy milk", Photos = [await Import(device, TestImageFactory.Solid(TestImageFactory.Red, 64, 64))] }, TestContext.CancellationToken)).Id;
        await device.TodoItems.SyncAsync(BsyncGoal.Complete, budget: TimeSpan.FromSeconds(5), cancellationToken: TestContext.CancellationToken);

        Assert.AreEqual(1, await dbContext.SyncedFiles.CountAsync(file => file.UserId == userId, TestContext.CancellationToken));
        Assert.IsNotNull(await device.TodoItems.GetAsync(id, TestContext.CancellationToken), "What the server had no room for left the device.");
    }

    /// <summary>The data export names a photo's file by its id.</summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow("019b4a8e0a5c7d2e", true)]
    [DataRow("a-B_1", true)]
    [DataRow("../../photo", false)]
    [DataRow("photo.png", false)]
    public void APhotosId_Should_BeLettersAndDigits(string id, bool isValid)
    {
        OfflineTodoItemDto item = new() { Title = "Buy milk", Photos = [new(id, new('0', 64), 1, "image/png", "photo.png")] };

        Assert.AreEqual(isValid, Validator.TryValidateObject(item, new ValidationContext(item), validationResults: null, validateAllProperties: true));
    }

    /// <summary>The restored database knows nothing of what the devices sent after the backup, and doesn't know that it lost it.</summary>
    [TestMethod, DoNotParallelize] // Every device of the database starts over.
    public async Task DevicesOfARestoredDatabase_Should_ShowWhatTheServerHas()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await CreateUser(client);
        var device = await Open(client);
        await device.TodoItems.SaveAsync(new() { Title = "Added after the backup" }, TestContext.CancellationToken);
        await Sync(device);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userScope = userId.ToString();
        var feeds = dbContext.Set<BsyncFeedRow>().Where(feed => feed.Scope == userScope);
        var feedId = (await feeds.SingleAsync(TestContext.CancellationToken)).FeedId;

        // The backup is older than all of the user's items.
        await dbContext.Set<BsyncDocumentRow>().Where(row => row.FeedId == feedId).ExecuteDeleteAsync(TestContext.CancellationToken);
        await dbContext.Set<BsyncReceiptRow>().Where(row => row.FeedId == feedId).ExecuteDeleteAsync(TestContext.CancellationToken);
        await feeds.ExecuteDeleteAsync(TestContext.CancellationToken);
        await dbContext.TodoItems.IgnoreQueryFilters().Where(item => item.UserId == userId).ExecuteDeleteAsync(TestContext.CancellationToken);

        // As deploy.agent.md says, by a container of its own beside the running server.
        await using (var migrations = new AppTestServer())
        {
            await migrations.Build().ApiApp.Services.BeginNewSyncEpoch(TestContext.CancellationToken);
        }

        await device.TodoItems.SaveAsync(new() { Title = "Added since" }, TestContext.CancellationToken);
        await Sync(device);

        var onServer = await dbContext.TodoItems.IgnoreQueryFilters().Where(item => item.UserId == userId).Select(item => item.Title).ToArrayAsync(TestContext.CancellationToken);
        Assert.AreSequenceEqual(new[] { "Added since" }, onServer);
        Assert.AreSequenceEqual(onServer, (await device.GetTodoItems(TestContext.CancellationToken)).Select(item => item.Title));
    }

    [TestMethod]
    public async Task TheMarkOfADeletedItem_Should_GoOnceNoOfflineDeviceNeedsIt()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await CreateUser(client);
        var device = await Open(client);
        var deletedId = (await device.TodoItems.SaveAsync(new() { Title = "Buy milk" }, TestContext.CancellationToken)).Id;
        var keptId = (await device.TodoItems.SaveAsync(new() { Title = "Buy bread" }, TestContext.CancellationToken)).Id;
        await Sync(device);
        await device.TodoItems.DeleteAsync(deletedId, TestContext.CancellationToken);
        await Sync(device);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userScope = userId.ToString();
        var feed = await dbContext.Set<BsyncFeedRow>().AsNoTracking().SingleAsync(feed => feed.Scope == userScope, TestContext.CancellationToken);
        var rows = dbContext.Set<BsyncDocumentRow>().Where(row => row.FeedId == feed.FeedId).Select(row => row.Id);

        await server.RunRecurringJobNow(OfflineSyncRetentionJobRunner.RecurringJobId, TestContext.CancellationToken);
        Assert.AreSequenceEqual(new[] { deletedId, keptId }, await rows.ToArrayAsync(TestContext.CancellationToken), SequenceOrder.InAnyOrder);

        // As if the run above had been that long ago.
        var longAgo = (DateTimeOffset.UtcNow - OfflineSyncRetentionJobRunner.OfflineHorizon - TimeSpan.FromDays(1)).ToUnixTimeMilliseconds();
        await dbContext.Set<BsyncHeadSampleRow>().Where(row => row.FeedId == feed.FeedId).ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RecordedAt, longAgo), TestContext.CancellationToken);
        await server.RunRecurringJobNow(OfflineSyncRetentionJobRunner.RecurringJobId, TestContext.CancellationToken);
        Assert.AreSequenceEqual(new[] { keptId }, await rows.ToArrayAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ThePhotos_Should_BeInTheExport_AndGoWithTheAccount()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        var (email, userId) = await CreateUser(client);
        var device = await Open(client);

        var picture = TestImageFactory.Solid(TestImageFactory.Blue, 48, 48);
        var removedPicture = TestImageFactory.Solid(TestImageFactory.Green, 48, 48);
        var photo = await Import(device, picture);
        var removedPhoto = await Import(device, removedPicture);

        var id = (await device.TodoItems.SaveAsync(new() { Title = "Buy milk", Photos = [photo, removedPhoto] }, TestContext.CancellationToken)).Id;
        await Sync(device);
        await Change(device, id, item => item.Photos.RemoveAll(p => p.Id == removedPhoto.Id));
        await Sync(device);

        await TestAccountUtils.Elevate(client, email, TestContext.CancellationToken);

        using (var export = await client.HttpClient.GetAsync(IUserController.ExportPersonalDataUri, TestContext.CancellationToken))
        {
            using var archive = new ZipArchive(new MemoryStream(await export.Content.ReadAsByteArrayAsync(TestContext.CancellationToken)), ZipArchiveMode.Read);

            Assert.AreSequenceEqual(picture, await Read(archive, $"files/todoItems/{photo.Id}.png"));
            Assert.AreSequenceEqual(removedPicture, await Read(archive, $"files/syncedFiles/{removedPhoto.Sha256}"));
        }

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userScope = userId.ToString();

        Assert.IsTrue(await dbContext.Set<BsyncFeedRow>().AnyAsync(feed => feed.Scope == userScope, TestContext.CancellationToken));

        await client.GetController<IUserController>().Delete(TestContext.CancellationToken);

        Assert.IsFalse(await dbContext.TodoItems.IgnoreQueryFilters().AnyAsync(item => item.UserId == userId, TestContext.CancellationToken), "An item survived the deletion.");
        Assert.IsFalse(await dbContext.SyncedFiles.AnyAsync(file => file.UserId == userId, TestContext.CancellationToken), "A photo's row survived the deletion.");
        Assert.IsFalse(await dbContext.Set<BsyncFeedRow>().AnyAsync(feed => feed.Scope == userScope, TestContext.CancellationToken), "What the devices pulled survived the deletion.");

        foreach (var sha256 in new[] { photo.Sha256, removedPhoto.Sha256 })
        {
            Assert.IsFalse(await scope.ServiceProvider.GetRequiredService<IBsyncBlobStore>().ExistsAsync(sha256, TestContext.CancellationToken), "A photo survived the deletion.");
        }
    }

    private async Task<(string Email, Guid UserId)> CreateUser(AppClient client)
    {
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);
        //#if (multitenant == true)
        // Someone new belongs to no tenant, so has no to-do feature.
        await using (var scope = client.Server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.TenantMemberships.AddAsync(new() { TenantId = TenantConfiguration.FallbackTenantId, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        Assert.IsTrue(await client.AuthManager.SwitchTenant(TenantConfiguration.FallbackTenantId, TestContext.CancellationToken));
        //#endif

        return (email, userId);
    }

    private async Task SignInAgain(AppClient client, string email, Guid userId)
    {
        await TestAccountUtils.SetPassword(client.Server, userId, TestContext.CancellationToken);
        await client.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, TestContext.CancellationToken);
        //#if (multitenant == true)
        Assert.IsTrue(await client.AuthManager.SwitchTenant(TenantConfiguration.FallbackTenantId, TestContext.CancellationToken));
        //#endif
    }

    private Task<OfflineAccount> Open(AppClient client) => client.Services.GetRequiredService<OfflineDb>().Open(TestContext.CancellationToken);

    private Task<BsyncBlobReference> Import(OfflineAccount device, byte[] picture) => device.Files.ImportAsync(new MemoryStream(picture), "photo.png", "image/png", TestContext.CancellationToken);

    private async Task Change(OfflineAccount device, string id, Action<OfflineTodoItemDto> change, params BsyncBlobReference[] photos)
    {
        var item = (await device.TodoItems.GetAsync(id, TestContext.CancellationToken))!;
        change(item);
        item.Photos.AddRange(photos);
        await device.TodoItems.SaveAsync(item, TestContext.CancellationToken);
    }

    private async Task SyncEach(params OfflineAccount[] devices)
    {
        foreach (var device in devices)
        {
            device.Resume();
            await Sync(device);
        }
    }

    private async Task Sync(OfflineAccount device)
    {
        var result = await device.TodoItems.SyncAsync(BsyncGoal.Complete, budget: TimeSpan.FromSeconds(20), cancellationToken: TestContext.CancellationToken);

        var status = device.TodoItems.Status;
        Assert.IsTrue(result.Reached || status.Pending <= status.Conflicts + status.Rejected, $"Some changes never reached the server: {status}");
    }

    private async Task<byte[]> Read(ZipArchive archive, string file)
    {
        await using var stream = (archive.GetEntry(file) ?? throw new AssertFailedException($"{file} isn't in the export. It has {string.Join(", ", archive.Entries.Select(entry => entry.FullName))}")).Open();
        using var content = new MemoryStream();
        await stream.CopyToAsync(content, TestContext.CancellationToken);
        return content.ToArray();
    }
}
