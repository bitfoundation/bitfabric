using System.IO.Compression;
using System.Text.Json.Nodes;
using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.Audit.Dtos;

namespace Bit.Fabric.Tests.Features.Audit;

/// <summary>
/// The activity log's rows as a user's personal data (See bitfabric-internal/specs/audit-log.md): erasing an account keeps them without what
/// was the user's, and the user's export carries them.
/// </summary>
[TestClass]
public class ActivityLogPersonalDataTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AnAccountAnAdminErasesKeepsItsRowsWithoutItsDeviceIpNameOrValues()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var userClient = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(userClient, cancellationToken);

        var fullName = $"Erased {Guid.NewGuid():N}";
        await userClient.GetController<IUserController>().Update(new() { FullName = fullName }, cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        var audit = adminClient.GetController<IAuditController>();
        var hers = new ODataQuery { Filter = $"UserId eq {userId} or AboutUserId eq {userId}" }.ToString()!;

        var before = (await audit.WithQuery(hers).GetLog(cancellationToken)).Items!;
        Assert.AreEqual(fullName, Change(before.Single(row => row.Action is AuditAction.Updated && row.ItemType is AuditItemType.User), "FullName").After,
            "The control: her profile's change isn't recorded, so there is nothing of it to erase.");
        Assert.Contains(row => row.UserId == userId && row.Ip is not null, before, "The control: no row she wrote has an IP to erase.");

        await adminClient.GetController<IUserManagementController>().Delete(userId, cancellationToken);

        var after = (await audit.WithQuery(hers).GetLog(cancellationToken)).Items!;

        var byHer = after.Where(row => row.UserId == userId).ToArray();
        Assert.IsNotEmpty(byHer, "The rows she wrote went with her account.");
        Assert.DoesNotContain(row => row.Device is not null || row.Ip is not null, byHer, "A row she wrote still says where she was.");
        Assert.DoesNotContain(row => row.UserName is not null, byHer, "A row she wrote still names her.");

        Assert.DoesNotContain(row => row.AboutUserId == userId && (row.ItemTitle is not null || row.Changes.Count > 0), after, "A row about her account still holds her name or her values.");

        var erasure = after.Single(row => row.Action is AuditAction.Deleted && row.ItemType is AuditItemType.User);
        Assert.AreEqual(adminId, erasure.UserId, "The row doesn't say who erased the account.");
        Assert.IsNull(erasure.ItemTitle, "The row recording the erasure keeps the erased account's name.");
        Assert.IsEmpty(erasure.Changes, "The row recording the erasure keeps the erased profile's values.");
    }

    [TestMethod]
    public async Task AnAccountItsOwnerErasesWritesNoRowOfTheErasure()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        await client.GetController<IUserController>().Delete(cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries
            .Where(e => e.UserId == userId || e.AboutUserId == userId)
            .ToArrayAsync(cancellationToken);

        Assert.Contains(row => row.Action is AuditAction.SignedIn, rows, "The control: her sign-in's row went with her account.");
        Assert.DoesNotContain(row => row.Action is AuditAction.Deleted && row.ItemType is AuditItemType.User, rows, "Erasing her own account wrote a row of it.");
    }

    [TestMethod]
    public async Task APersonalDataExportIncludesTheUsersActivity()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        // A sign-in with a one-time code is a stepped-up one, which the export asks for.
        await using var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        using var export = await client.HttpClient.GetAsync(IUserController.ExportPersonalDataUri, cancellationToken);
        export.EnsureSuccessStatusCode();

        using var archive = new ZipArchive(new MemoryStream(await export.Content.ReadAsByteArrayAsync(cancellationToken)), ZipArchiveMode.Read);
        using var dataReader = new StreamReader(archive.GetEntry("data.json")!.Open());
        var activity = JsonNode.Parse(await dataReader.ReadToEndAsync(cancellationToken))!["sections"]!["activity"]?["data"]?.AsArray();

        Assert.IsNotNull(activity, "The export has no activity section.");
        Assert.Contains(row => row!["action"]?.GetValue<string>() == nameof(AuditAction.SignedIn) && row["byYou"]?.GetValue<bool>() is true, activity,
            "Her own sign-in isn't in her export.");
        Assert.Contains(row => row!["action"]?.GetValue<string>() == nameof(AuditAction.PersonalDataExported), activity,
            "The export she asked for isn't in it.");
    }

    private static AuditChangeDto Change(AuditEntryDto row, string field)
    {
        var change = row.Changes.FirstOrDefault(change => change.Field == field);
        Assert.IsNotNull(change, $"The {row.Action} row has no {field}.");
        return change;
    }
}
