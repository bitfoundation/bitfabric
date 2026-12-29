//+:cnd:noEmit
using Boilerplate.Server.Api;
using Boilerplate.Server.Api.Features.Audit;
using Boilerplate.Server.Api.Features.Identity;
using Boilerplate.Server.Api.Features.Identity.OAuth;
using Boilerplate.Server.Api.Features.Identity.OAuth.Models;
using Boilerplate.Shared.Features.Audit;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants;
//#endif
//#if (notification == true)
using Boilerplate.Server.Api.Features.PushNotification;
using Boilerplate.Shared.Features.PushNotification;
//#endif
//#if (signalR == true || module == "Admin" || module == "Sales")
using Boilerplate.Server.Api.Features.Attachments;
//#endif
//#if (signalR == true)
using FluentStorage.Storage;
using Boilerplate.Shared.Features.Attachments;
//#endif
//#if (offlineDb == true)
using Boilerplate.Server.Api.Features.Todo;
using Boilerplate.Server.Api.Features.OfflineSync;
//#endif

namespace Boilerplate.Tests.Features.Jobs;

/// <summary>
/// <c>DoNotParallelize</c>: each sweep is global, so a concurrent test's fixture could be swept between being made and
/// being asserted on.
/// </summary>
[TestClass, DoNotParallelize]
public class RetentionJobsTests
{
    private const string RetentionTestClientId = "retention-test-client";

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The retention jobs are all that remove what the privacy notice promises not to keep - accounts nobody confirmed,
    /// spent OAuth codes, old sessions with their ip and city, the activity log's rows past their year, expired push
    /// subscriptions, the pictures sent to the chatbot, the photos no to-do item has any more - and a job that never runs, or deletes too much, shows nowhere.
    /// Every one is scheduled on the started host, and one run of each removes what expired and leaves what is still in use.
    /// </summary>
    [TestMethod]
    public async Task RetentionJobs()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        string[] retentionJobIds =
        [
            UserSessionsRetentionJobRunner.RecurringJobId,
            UnconfirmedUsersRetentionJobRunner.RecurringJobId,
            OAuthRetentionJobRunner.RecurringJobId,
            AuditEntriesRetentionJobRunner.RecurringJobId,
            //#if (notification == true)
            PushSubscriptionsRetentionJobRunner.RecurringJobId,
            //#endif
            //#if (signalR == true || module == "Admin" || module == "Sales")
            AttachmentsRetentionJobRunner.RecurringJobId,
            //#endif
            //#if (offlineDb == true)
            OfflineSyncRetentionJobRunner.RecurringJobId,
            //#endif
        ];

        var scheduled = server.GetRecurringJobs().Select(job => job.Id).ToArray();

        foreach (var recurringJobId in retentionJobIds)
        {
            Assert.Contains(recurringJobId, scheduled, $"'{recurringJobId}' isn't scheduled, so its retention is never enforced. Scheduled: {string.Join(", ", scheduled)}");
        }

        var settings = server.ApiApp.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ServerApiSettings>>().Value;
        var now = DateTimeOffset.UtcNow;

        // Accounts made for someone who never confirmed them go once their time is up; a real account never does.
        var unconfirmedRetention = settings.Identity.UnconfirmedUsersRetention;
        var expiredUnconfirmed = await CreateUser(server, createdOn: now - unconfirmedRetention - TimeSpan.FromMinutes(1), emailConfirmed: false);
        var recentUnconfirmed = await CreateUser(server, createdOn: now, emailConfirmed: false);
        var oldConfirmed = await CreateUser(server, createdOn: now - unconfirmedRetention - TimeSpan.FromDays(30), emailConfirmed: true);
        // An external sign-in is a confirmation of its own, with no e-mail or phone confirmed.
        var externalLoginUser = await CreateUser(server, createdOn: now - unconfirmedRetention - TimeSpan.FromMinutes(1), emailConfirmed: false, externalLogin: true);

        // A session the refresh token can no longer renew goes; one still in use stays, or its device is signed out.
        await using var expiringDevice = server.CreateAppClient();
        var (_, codeOwnerId) = await TestAccountUtils.CreateAndSignIn(expiringDevice, TestContext.CancellationToken);
        var expiringSessionId = await SessionIdOf(expiringDevice);

        await using var keptDevice = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(keptDevice, TestContext.CancellationToken);
        var keptSessionId = await SessionIdOf(keptDevice);

        var staleSessionTime = (now - settings.Identity.RefreshTokenExpiration - TimeSpan.FromDays(1)).ToUnixTimeSeconds();

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await dbContext.UserSessions.IgnoreQueryFilters().Where(session => session.Id == expiringSessionId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.StartedOn, staleSessionTime).SetProperty(session => session.RenewedOn, (long?)staleSessionTime), TestContext.CancellationToken);
        }

        // A spent OAuth code goes; one a client is about to exchange stays.
        var expiredCode = NewCode(codeOwnerId, expiresOn: now.AddDays(-2).ToUnixTimeSeconds());
        var liveCode = NewCode(codeOwnerId, expiresOn: now.AddMinutes(1).ToUnixTimeSeconds());

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.OAuthAuthorizationCodes.AddRangeAsync([expiredCode, liveCode], TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        // An activity log row goes once its retention is up; a younger one stays. Written straight to the database, since
        // nothing made through the endpoints can be made in the past.
        AuditEntry expiredAuditRow, keptAuditRow;

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var auditRetention = scope.ServiceProvider.GetRequiredService<ServerApiSettings>().AuditRetention;
            expiredAuditRow = NewAuditRow(at: now - auditRetention - TimeSpan.FromDays(1));
            keptAuditRow = NewAuditRow(at: now - auditRetention + TimeSpan.FromDays(1));

            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.AuditEntries.AddRangeAsync([expiredAuditRow, keptAuditRow], TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }
        //#if (notification == true)

        // A subscription nothing can send to any more doesn't keep the device's identifier and push keys; a live one stays,
        // or the device stops getting notifications.
        var expiredDeviceId = $"push-retention-expired-{Guid.NewGuid():N}";
        var liveDeviceId = $"push-retention-live-{Guid.NewGuid():N}";

        await using (var anonymousDevice = server.CreateAppClient())
        {
            var pushNotificationController = anonymousDevice.GetController<IPushNotificationController>();
            await pushNotificationController.Subscribe(new() { DeviceId = expiredDeviceId, Platform = "fcmV1", PushChannel = $"channel-{expiredDeviceId}" }, TestContext.CancellationToken);
            await pushNotificationController.Subscribe(new() { DeviceId = liveDeviceId, Platform = "fcmV1", PushChannel = $"channel-{liveDeviceId}" }, TestContext.CancellationToken);
        }

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().PushNotificationSubscriptions.Where(sub => sub.DeviceId == expiredDeviceId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(sub => sub.ExpirationTime, now.AddMinutes(-1).ToUnixTimeSeconds()), TestContext.CancellationToken);
        }
        //#endif
        //#if (signalR == true)

        // The pictures sent to the chatbot: nothing links one back to its sender, so this job is the only thing that ever
        // deletes one. The blob has to go with the row, or anyone holding the id still fetches it; a row whose blob is
        // already gone still goes, or every run retries it.
        var imageRetention = settings.AiChatImagesRetention;
        var (expiredImageId, expiredImagePath) = await StoreAiChatImage(server, createdOn: now - imageRetention - TimeSpan.FromMinutes(1));
        var (freshImageId, freshImagePath) = await StoreAiChatImage(server, createdOn: now);
        var (blobLessImageId, blobLessImagePath) = await StoreAiChatImage(server, createdOn: now - imageRetention - TimeSpan.FromMinutes(1));

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IStore>().DeleteObject(blobLessImagePath, TestContext.CancellationToken);
        }
        //#endif
        //#if (offlineDb == true)

        // A photo no item has any more goes once no offline device can bring it back; one an item has stays, however old it is.
        var (photoInUse, photoJustRemoved, photoRemovedLongAgo) = (NewSha256(), NewSha256(), NewSha256());

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var longAgo = now - OfflineSyncRetentionJobRunner.OfflineHorizon - TimeSpan.FromDays(1);
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await dbContext.SyncedFiles.AddRangeAsync([
                new() { UserId = codeOwnerId, Sha256 = photoInUse, Size = 1, LastUsedOn = longAgo },
                new() { UserId = codeOwnerId, Sha256 = photoJustRemoved, Size = 1, LastUsedOn = now },
                new() { UserId = codeOwnerId, Sha256 = photoRemovedLongAgo, Size = 1, LastUsedOn = longAgo }], TestContext.CancellationToken);

            await dbContext.TodoItems.AddAsync(new()
            {
                Id = Guid.NewGuid().ToString(),
                Title = "Buy milk",
                UserId = codeOwnerId,
                Photos = [new() { Id = photoInUse, Sha256 = photoInUse, Size = 1, ContentType = "image/webp", FileName = "photo.webp" }]
            }, TestContext.CancellationToken);

            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }
        //#endif

        try
        {
            foreach (var recurringJobId in retentionJobIds)
            {
                await server.RunRecurringJobNow(recurringJobId, TestContext.CancellationToken);
            }

            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            Assert.IsFalse(await dbContext.Users.IgnoreQueryFilters().AnyAsync(user => user.Id == expiredUnconfirmed, TestContext.CancellationToken), "An unconfirmed account past its retention is kept.");
            Assert.IsTrue(await dbContext.Users.IgnoreQueryFilters().AnyAsync(user => user.Id == recentUnconfirmed, TestContext.CancellationToken), "Someone still signing up is deleted under her.");
            Assert.IsTrue(await dbContext.Users.IgnoreQueryFilters().AnyAsync(user => user.Id == oldConfirmed, TestContext.CancellationToken), "An old, confirmed account is deleted.");
            Assert.IsTrue(await dbContext.Users.IgnoreQueryFilters().AnyAsync(user => user.Id == externalLoginUser, TestContext.CancellationToken), "An account signed in through an external provider is deleted as unconfirmed.");

            Assert.IsFalse(await dbContext.UserSessions.IgnoreQueryFilters().AnyAsync(session => session.Id == expiringSessionId, TestContext.CancellationToken), "A session past its refresh token's lifetime is kept.");
            Assert.IsTrue(await dbContext.UserSessions.IgnoreQueryFilters().AnyAsync(session => session.Id == keptSessionId, TestContext.CancellationToken), "A session in use is deleted, which signs its device out.");

            Assert.IsFalse(await dbContext.OAuthAuthorizationCodes.AnyAsync(code => code.Id == expiredCode.Id, TestContext.CancellationToken), "A spent OAuth code is kept forever.");
            Assert.IsTrue(await dbContext.OAuthAuthorizationCodes.AnyAsync(code => code.Id == liveCode.Id, TestContext.CancellationToken), "An OAuth code is swept before its client could exchange it.");

            Assert.IsFalse(await dbContext.AuditEntries.AnyAsync(entry => entry.Id == expiredAuditRow.Id, TestContext.CancellationToken), "An activity log row past its retention is kept.");
            Assert.IsTrue(await dbContext.AuditEntries.AnyAsync(entry => entry.Id == keptAuditRow.Id, TestContext.CancellationToken), "An activity log row inside its retention is deleted.");
            //#if (notification == true)

            Assert.IsFalse(await dbContext.PushNotificationSubscriptions.AnyAsync(sub => sub.DeviceId == expiredDeviceId, TestContext.CancellationToken), "An expired push subscription is kept.");
            Assert.IsTrue(await dbContext.PushNotificationSubscriptions.AnyAsync(sub => sub.DeviceId == liveDeviceId, TestContext.CancellationToken), "A live push subscription is deleted.");
            //#endif
            //#if (signalR == true)

            var store = scope.ServiceProvider.GetRequiredService<IStore>();

            Assert.IsFalse(await dbContext.Attachments.AnyAsync(attachment => attachment.Id == expiredImageId, TestContext.CancellationToken), "An expired chatbot picture is kept.");
            Assert.IsFalse(await store.ObjectExists(expiredImagePath, TestContext.CancellationToken), "An expired chatbot picture's row is gone and its blob stays, where nothing can name it again.");
            Assert.AreEqual(HttpStatusCode.NotFound, await AttachmentStatus(server, expiredImageId), "An expired chatbot picture is still served.");

            Assert.IsTrue(await dbContext.Attachments.AnyAsync(attachment => attachment.Id == freshImageId, TestContext.CancellationToken), "A chatbot picture is deleted before its time, mid-conversation.");
            Assert.AreEqual(HttpStatusCode.OK, await AttachmentStatus(server, freshImageId), "A chatbot picture inside its retention is no longer served.");

            Assert.IsFalse(await dbContext.Attachments.AnyAsync(attachment => attachment.Id == blobLessImageId, TestContext.CancellationToken), "A row whose blob was already gone is retried by every run.");
            //#endif
            //#if (offlineDb == true)

            Assert.AreSequenceEqual(new[] { photoInUse, photoJustRemoved }, await dbContext.SyncedFiles.Where(file => file.UserId == codeOwnerId).Select(file => file.Sha256).ToArrayAsync(TestContext.CancellationToken), SequenceOrder.InAnyOrder);
            //#endif
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // By client id: MySQL's provider can map neither a collection parameter nor an inlined constant list.
            await dbContext.OAuthAuthorizationCodes.Where(code => code.ClientId == RetentionTestClientId).ExecuteDeleteAsync(CancellationToken.None);
            await dbContext.AuditEntries.Where(entry => entry.Id == expiredAuditRow.Id || entry.Id == keptAuditRow.Id).ExecuteDeleteAsync(CancellationToken.None);

            foreach (var userId in new[] { recentUnconfirmed, oldConfirmed, externalLoginUser })
            {
                await dbContext.Users.IgnoreQueryFilters().Where(user => user.Id == userId).ExecuteDeleteAsync(CancellationToken.None);
            }
            //#if (notification == true)

            await dbContext.PushNotificationSubscriptions.Where(sub => sub.DeviceId == liveDeviceId).ExecuteDeleteAsync(CancellationToken.None);
            //#endif
            //#if (signalR == true)

            await dbContext.Attachments.Where(attachment => attachment.Id == freshImageId).ExecuteDeleteAsync(CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<IStore>().DeleteObject(freshImagePath, CancellationToken.None);
            //#endif
        }
    }

    //#if (multitenant == true)
    /// <summary>
    /// An invitation makes an account for an address that has none, which nobody confirms before its owner opens the message:
    /// someone invited on a Friday finds the invitation on Monday. One nobody answers goes too, with its address.
    /// </summary>
    [TestMethod]
    public async Task AnInvitation_Should_WaitForItsOwner()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, _) = await TestAccountUtils.CreateAndSignIn(adminClient, TestContext.CancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, TestContext.CancellationToken);
        var tenants = adminClient.GetController<ITenantController>();
        var tenant = await tenants.Create(new() { Name = $"t{Guid.NewGuid():N}" }, TestContext.CancellationToken);
        Assert.IsTrue(await adminClient.AuthManager.SwitchTenant(tenant.Id, TestContext.CancellationToken));

        var email = MagicLinkSignInUtils.NewTestEmail();
        await tenants.InviteUser(new() { Email = email }, TestContext.CancellationToken);
        var invitedId = await TestAccountUtils.ReadUserId(server, email, TestContext.CancellationToken);

        Assert.IsTrue(await IsStillInvitedAfter(TimeSpan.FromDays(3)), "The invitation is deleted before its owner opens the message.");
        Assert.IsFalse(await IsStillInvitedAfter(TimeSpan.FromDays(31)), "The address of someone who never answered is kept.");

        async Task<bool> IsStillInvitedAfter(TimeSpan age)
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Users.Where(user => user.Id == invitedId).ExecuteUpdateAsync(setters => setters.SetProperty(user => user.CreatedOn, DateTimeOffset.UtcNow - age), TestContext.CancellationToken);

            await server.RunRecurringJobNow(UnconfirmedUsersRetentionJobRunner.RecurringJobId, TestContext.CancellationToken);

            return await dbContext.TenantMemberships.IgnoreQueryFilters().AnyAsync(tm => tm.UserId == invitedId, TestContext.CancellationToken);
        }
    }

    //#endif
    /// <summary>However many unconfirmed accounts are due, one run removes them all.</summary>
    [TestMethod]
    public async Task EveryExpiredUnconfirmedAccountGoesInOneRun()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var prefix = $"backlog-{Guid.CreateVersion7():N}";

        await dbContext.Users.AddRangeAsync(Enumerable.Range(0, 501).Select(i => $"{prefix}-{i}").Select(name => new User
        {
            Id = Guid.CreateVersion7(),
            UserName = name,
            NormalizedUserName = name.ToUpperInvariant(),
            Email = $"{name}@example.com",
            NormalizedEmail = $"{name}@example.com".ToUpperInvariant(),
            LockoutEnabled = true,
            CreatedOn = DateTimeOffset.UtcNow.AddDays(-60)
        }), TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        await server.RunRecurringJobNow(UnconfirmedUsersRetentionJobRunner.RecurringJobId, TestContext.CancellationToken);

        Assert.AreEqual(0, await dbContext.Users.CountAsync(user => user.UserName!.StartsWith(prefix), TestContext.CancellationToken));
    }

    private static async Task<Guid> SessionIdOf(AppClient client)
    {
        var accessToken = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");

        return IAuthTokenProvider.ParseAccessToken(accessToken!, validateExpiry: false).GetSessionId();
    }

    /// <summary>Written straight to the database: nothing made through the endpoints can be made in the past.</summary>
    private async Task<Guid> CreateUser(AppTestServer server, DateTimeOffset createdOn, bool emailConfirmed, bool externalLogin = false)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var userName = $"retention-{Guid.CreateVersion7():N}";
        var email = $"{userName}@example.com";

        var user = new User
        {
            Id = Guid.CreateVersion7(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = emailConfirmed,
            LockoutEnabled = true,
            CreatedOn = createdOn
        };

        await dbContext.Set<User>().AddAsync(user, TestContext.CancellationToken);

        if (externalLogin)
        {
            await dbContext.Set<UserLogin>().AddAsync(new UserLogin { UserId = user.Id, LoginProvider = "Google", ProviderKey = Guid.CreateVersion7().ToString() }, TestContext.CancellationToken);
        }

        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return user.Id;
    }

    private static OAuthAuthorizationCode NewCode(Guid userId, long expiresOn) => new()
    {
        Id = Guid.CreateSequentialGuid(),
        CodeHash = Guid.NewGuid().ToString("N"),
        ClientId = RetentionTestClientId,
        RedirectUri = "http://127.0.0.1:1/callback",
        Resource = "http://127.0.0.1/dev-mcp",
        Scope = "dev-mcp",
        CodeChallenge = "retention-test-challenge",
        UserId = userId,
        ExpiresOn = expiresOn
    };

    //#if (offlineDb == true)

    private static string NewSha256() => Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
    //#endif

    private static AuditEntry NewAuditRow(DateTimeOffset at) => new()
    {
        Id = Guid.CreateVersion7(),
        At = at,
        Action = AuditAction.Updated,
        ItemType = AuditItemType.Setting,
        ItemId = "audit-retention-test",
        ItemTitle = "Audit retention test"
    };
    //#if (signalR == true)

    /// <summary>The row and the blob the way <c>UploadAiChatImage</c> writes them, aged as the test needs.</summary>
    private async Task<(Guid AttachmentId, string BlobPath)> StoreAiChatImage(AppTestServer server, DateTimeOffset createdOn)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        var attachmentId = Guid.CreateSequentialGuid();
        var blobPath = AttachmentController.GetFilePath(scope.ServiceProvider.GetRequiredService<ServerApiSettings>(), attachmentId, AttachmentKind.AiChatImage);

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Attachments.AddAsync(new Attachment { Id = attachmentId, Kind = AttachmentKind.AiChatImage, Path = blobPath, CreatedOn = createdOn }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        await scope.ServiceProvider.GetRequiredService<IStore>().SetBytes(blobPath, [1, 2, 3], cancellationToken: TestContext.CancellationToken);

        return (attachmentId, blobPath);
    }

    /// <summary>What anyone holding the id gets, past any cache of an earlier answer.</summary>
    private async Task<HttpStatusCode> AttachmentStatus(AppTestServer server, Guid attachmentId)
    {
        using var anonymous = server.CreateRawHttpClient();
        using var response = await anonymous.GetAsync($"api/v1/Attachment/GetAttachment/{attachmentId}/{AttachmentKind.AiChatImage}?v={Guid.NewGuid():N}", TestContext.CancellationToken);

        return response.StatusCode;
    }
    //#endif
}
