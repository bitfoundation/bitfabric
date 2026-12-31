//+:cnd:noEmit
using FluentStorage.Storage;
using System.IO.Compression;
using System.Text.Json.Nodes;
using Boilerplate.Server.Api.Features.PersonalData;
using Boilerplate.Server.Api.Features.Identity.OAuth.Models;
//#if (signalR == true)
using Boilerplate.Shared.Features.Chatbot;
//#endif
//#if (notification == true)
using Boilerplate.Shared.Features.PushNotification;
//#endif
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif
//#if (module == "Admin" || module == "Sales")
using Boilerplate.Server.Api.Features.Products;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A user downloads everything the app holds about her, after the step-up code: every store the app keeps her data in,
/// each saying why it is kept and for how long, her picture itself, the apps she gave access, and no credential. Deleting
/// her account then leaves none of it behind.
/// </summary>
[TestClass]
public class PersonalDataExportAndErasureTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task PersonalDataExportAndErasure()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["Identity:UnconfirmedUsersRetention"] = "5.00:00:00";
            configuration["Identity:RefreshTokenExpiration"] = "30.00:00:00";
            configuration["OAuth:RefreshTokenExpiration"] = "3.00:00:00";
        }).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var httpClient = client.HttpClient;

        // A stolen token can't download a copy of her whole identity: the export asks for the step-up code. A sign-in with a
        // one-time code starts with it, so she signs in with a password here.
        await TestAccountUtils.SetPassword(server, userId, cancellationToken);
        await client.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken);
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => httpClient.GetAsync(IUserController.ExportPersonalDataUri, cancellationToken));

        // Something in every store: her picture, an app she authorized, and what the project's options add.
        using (var uploaded = await Upload(httpClient, "UploadUserProfileImage")) { }

        var authorizedClientId = $"https://export-test.example/{Guid.NewGuid():N}";
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.UserSessions.AddAsync(new UserSession
            {
                Id = Guid.CreateSequentialGuid(),
                UserId = userId,
                StartedOn = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                OAuthGrant = new OAuthGrant
                {
                    ClientId = authorizedClientId,
                    ClientName = "Some MCP client",
                    Scope = "dev-mcp",
                    Resource = "https://export-test.example/dev-mcp",
                    RefreshTokenId = Guid.CreateVersion7()
                }
            }, cancellationToken);

            //#if (multitenant == true)
            var tenant = new Tenant { Id = Guid.NewGuid(), Name = $"t-{Guid.NewGuid():N}"[..12], Title = "Export test" };
            await dbContext.Tenants.AddAsync(tenant, cancellationToken);
            await dbContext.TenantMemberships.AddAsync(new TenantMembership { Id = Guid.NewGuid(), TenantId = tenant.Id, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, cancellationToken);
            //#endif

            //#if (module == "Admin" || module == "Sales")
            var product = await dbContext.Products.IgnoreQueryFilters()
                //#if (multitenant == true)
                .Where(product => product.TenantId == TenantConfiguration.FallbackTenantId)
                //#endif
                .OrderBy(product => product.ShortId).FirstAsync(cancellationToken);

            await dbContext.ProductRatings.AddAsync(new ProductRating
            {
                ProductId = product.Id,
                UserId = userId,
                RaterId = userId,
                Stars = 4,
                CreatedOn = DateTimeOffset.UtcNow,
                //#if (multitenant == true)
                TenantId = product.TenantId
                //#endif
            }, cancellationToken);
            await dbContext.ProductReviews.AddAsync(new ProductReview
            {
                ProductId = product.Id,
                UserId = userId,
                Rating = 4,
                Text = "Written by the export test.",
                CreatedOn = DateTimeOffset.UtcNow,
                //#if (multitenant == true)
                TenantId = product.TenantId
                //#endif
            }, cancellationToken);
            //#endif

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        //#if (signalR == true)
        var supportRequestCode = (await client.GetController<IChatbotController>().RequestHumanFollowUp(new() { ConversationSummary = "Asked by the export test." }, cancellationToken)).Code;

        // No column records who sent a picture to the chatbot, so it is outside her stores: the export names it as the
        // exception, and only the retention job deletes it.
        Guid aiChatImageId;
        using (var uploaded = await Upload(httpClient, "UploadAiChatImage"))
        {
            aiChatImageId = Guid.Parse((await uploaded.Content.ReadAsStringAsync(cancellationToken)).Trim('"'));
        }
        //#endif

        // Two-factor on, so there is an authenticator key to withhold and to erase. Signing in with both factors is the
        // step-up the export asks for.
        var authenticatorKey = await TestAccountUtils.EnableTwoFactorAndSignInWithIt(client, email, userId, cancellationToken);

        //#if (notification == true)
        // Her phone, subscribed from the session it is signed in with now: signing in again signed the earlier one out,
        // and the app subscribes a device again for the session that replaces it.
        var pushDeviceId = Guid.CreateVersion7().ToString();
        await client.GetController<IPushNotificationController>().Subscribe(new() { DeviceId = pushDeviceId, Platform = "fcmV1", PushChannel = Guid.CreateVersion7().ToString() }, cancellationToken);
        //#endif

        using var export = await httpClient.GetAsync(IUserController.ExportPersonalDataUri, cancellationToken);
        export.EnsureSuccessStatusCode();

        Assert.IsNotNull(export.Content.Headers.ContentType);
        Assert.AreEqual("application/zip", export.Content.Headers.ContentType.MediaType);
        Assert.IsNotNull(export.Headers.CacheControl);
        Assert.IsTrue(export.Headers.CacheControl.NoStore, "Something on the way back may keep a copy of her identity.");

        using var archive = new ZipArchive(new MemoryStream(await export.Content.ReadAsByteArrayAsync(cancellationToken)), ZipArchiveMode.Read);
        using var dataReader = new StreamReader(archive.GetEntry("data.json")!.Open());
        var dataJson = await dataReader.ReadToEndAsync(cancellationToken);
        var sections = JsonNode.Parse(dataJson)!["sections"]!.AsObject();

        // A section for every store the project keeps personal data in, each saying why, for how long, who else gets it,
        // and how a deletion reaches it.
        string[] sources;
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            sources = scope.ServiceProvider.GetServices<IPersonalDataSource>().OrderBy(source => source.Order).Select(source => source.Key).ToArray();
        }

        Assert.AreSequenceEqual(sources, sections.Select(section => section.Key));

        foreach (var (key, section) in sections)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(section!["purpose"]?.GetValue<string>()), $"'{key}' doesn't say why it is kept.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(section["retention"]?.GetValue<string>()), $"'{key}' doesn't say how long it is kept.");
            Assert.IsNotNull(section["recipients"]?.AsArray(), $"'{key}' doesn't say who else receives it.");
            Assert.IsNotNull(section["erasurePath"], $"'{key}' doesn't say how a deletion reaches it.");
        }

        // The periods the retention jobs follow, whatever they are set to.
        Assert.Contains(" 120 hours ", sections["account"]!["retention"]!.GetValue<string>());
        Assert.StartsWith("30 days after a session was last renewed - 3 for ", sections["sessions"]!["retention"]!.GetValue<string>());

        Assert.AreEqual(email, sections["account"]!["data"]!["email"]!.GetValue<string>(), ignoreCase: true);

        // Her picture itself, in both sizes, in the format it is stored in, not only a row describing it.
        foreach (var file in (string[])["files/attachments/UserProfileImageSmall.webp", "files/attachments/UserProfileImageOriginal.webp"])
        {
            Assert.IsGreaterThan(0, archive.GetEntry(file)?.Length ?? 0, $"{file} isn't in the export.");
        }

        // The app she authorized, by name and what it may do, apart from her own devices.
        var authorizedApp = sections["sessions"]!["data"]!.AsArray().SingleOrDefault(session => session!["authorizedApplication"]?.GetValue<string>() == authorizedClientId);
        Assert.IsNotNull(authorizedApp, "The app she authorized isn't in the export.");
        Assert.AreEqual("Some MCP client", authorizedApp["authorizedApplicationName"]!.GetValue<string>());
        Assert.AreEqual("dev-mcp", authorizedApp["authorizedScope"]!.GetValue<string>());

        //#if (module == "Admin" || module == "Sales")
        // The stars she gave a product and what she wrote about it.
        var productReviews = sections["productReviews"]!["data"]!;
        Assert.AreEqual(4, productReviews["ratings"]!.AsArray().Single()!["stars"]!.GetValue<int>());
        Assert.AreEqual("Written by the export test.", productReviews["reviews"]!.AsArray().Single()!["text"]!.GetValue<string>());
        //#endif

        //#if (signalR == true)
        // What she asked a person for in the AI chat.
        var supportRequest = sections["supportRequests"]!["data"]!.AsArray().Single()!;
        Assert.AreEqual(supportRequestCode, supportRequest["code"]!.GetValue<string>());
        Assert.AreEqual("Asked by the export test.", supportRequest["summary"]!.GetValue<string>());
        //#endif

        // Nothing she signs in with leaves in the export.
        foreach (var credential in (string[])["passwordHash", "securityStamp", "concurrencyStamp", "p256dh", authenticatorKey.Replace(" ", "")])
        {
            Assert.DoesNotContain(credential, dataJson, StringComparison.OrdinalIgnoreCase);
        }

        //#if (signalR == true)
        Assert.DoesNotContain(aiChatImageId.ToString(), dataJson);
        //#endif

        // Deleting the account leaves nothing of it behind: no row, no session, no picture anyone could fetch by her id,
        // no authenticator key, and no device that still receives pushes.
        string[] pictureBlobs;
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            pictureBlobs = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Attachments
                .Where(attachment => attachment.Id == userId && attachment.Path != null).Select(attachment => attachment.Path!).ToArrayAsync(cancellationToken);
        }

        Assert.IsNotEmpty(pictureBlobs);

        await client.GetController<IUserController>().Delete(cancellationToken);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var store = scope.ServiceProvider.GetRequiredService<IStore>();

            Assert.IsFalse(await dbContext.Users.IgnoreQueryFilters().AnyAsync(user => user.Id == userId, cancellationToken), "The account survived its deletion.");
            Assert.IsFalse(await dbContext.UserSessions.IgnoreQueryFilters().AnyAsync(session => session.UserId == userId, cancellationToken), "A session survived the deletion.");
            Assert.IsFalse(await dbContext.UserTokens.IgnoreQueryFilters().AnyAsync(token => token.UserId == userId, cancellationToken), "The authenticator key survived the deletion.");
            Assert.IsFalse(await dbContext.Attachments.IgnoreQueryFilters().AnyAsync(attachment => attachment.Id == userId, cancellationToken), "Her picture's rows survived the deletion.");

            foreach (var blob in pictureBlobs)
            {
                Assert.IsFalse(await store.ObjectExists(blob, cancellationToken), $"{blob} is still served to anyone who knows her id.");
            }

            //#if (notification == true)
            Assert.IsFalse(await dbContext.PushNotificationSubscriptions.IgnoreQueryFilters().AnyAsync(subscription => subscription.DeviceId == pushDeviceId, cancellationToken), "Her phone still receives pushes.");
            //#endif

            //#if (multitenant == true)
            Assert.IsFalse(await dbContext.TenantMemberships.IgnoreQueryFilters().AnyAsync(membership => membership.UserId == userId, cancellationToken), "Her tenant membership survived the deletion.");
            //#endif

            //#if (module == "Admin" || module == "Sales")
            Assert.IsFalse(await dbContext.ProductRatings.IgnoreQueryFilters().AnyAsync(rating => rating.UserId == userId, cancellationToken), "Her rating survived the deletion.");
            Assert.IsFalse(await dbContext.ProductReviews.IgnoreQueryFilters().AnyAsync(review => review.UserId == userId, cancellationToken), "Her review survived the deletion.");
            //#endif

            //#if (signalR == true)
            Assert.IsFalse(await dbContext.SupportRequests.IgnoreQueryFilters().AnyAsync(request => request.UserId == userId, cancellationToken), "Her support request survived the deletion.");
            Assert.IsTrue(await dbContext.Attachments.IgnoreQueryFilters().AnyAsync(attachment => attachment.Id == aiChatImageId, cancellationToken), "The chatbot picture, which nothing ties to her, was deleted with her.");
            //#endif
        }
    }

    private async Task<HttpResponseMessage> Upload(HttpClient httpClient, string action)
    {
        using var form = new MultipartFormDataContent();
        using var picture = new ByteArrayContent(TestImageFactory.Solid(TestImageFactory.Red, 512, 512));
        picture.Headers.ContentType = new("image/png");
        form.Add(picture, "file", "picture.png");

        var response = await httpClient.PostAsync($"api/v1/Attachment/{action}", form, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();

        return response;
    }
}
