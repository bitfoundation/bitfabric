//+:cnd:noEmit
using System.Text.Json;
using System.Text.Json.Nodes;
using Hangfire;
using ModelContextProtocol.Client;
using Boilerplate.Server.Api.Features.Audit;
using Boilerplate.Server.Api.Infrastructure.Services;
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.BackgroundJobs;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.DevMcp;

/// <summary>
/// What an AI reads through /dev-mcp is in the activity log by the time it has its answer: who read it, and what was read,
/// but never a value.
/// </summary>
[TestClass]
public class DevMcpReadsAreInTheActivityLogTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AReadOfATableNamesTheTableTheColumnsAndHowManyRows()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, globalAdminGrant) = await DevMcpTestUtils.SignInAsGlobalAdmin(client, cancellationToken);
        await using var _ = globalAdminGrant;
        var adminId = await TestAccountUtils.ReadUserId(server, email, cancellationToken);

        await using var mcp = await DevMcpTestUtils.Connect(server, await DevMcpTestUtils.AccessToken(client), "dev-mcp", cancellationToken);

        // ---- A query: the columns it returned, and the one it only filtered by ----
        var answer = await Call(mcp, "QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "Id", "FullName" }, ["filter"] = $"Email == \"{email}\"" });
        Assert.AreEqual(1, answer["count"]!.GetValue<int>());

        var query = (await ReadRows(server, adminId)).Single();
        Assert.AreEqual((AuditAction.DataRead, AuditItemType.Table), (query.Action, query.ItemType));
        Assert.AreEqual(await TableOf<User>(server), query.ItemTitle);
        Assert.AreEqual("Id, FullName, Email", ChangeOf(query, "Columns"));
        Assert.AreEqual("1", ChangeOf(query, "Rows"));
        AssertHoldsNone(query, email, adminId.ToString());
        //#if (multitenant == true)
        Assert.IsNull(query.TenantId, "The read spans every tenant: the row is in the whole app's log.");
        //#endif

        // ---- An aggregate: how many rows it counted, not how many groups came back ----
        await using var otherClient = server.CreateAppClient();
        var (otherEmail, _) = await TestAccountUtils.CreateAndSignIn(otherClient, cancellationToken);

        answer = await Call(mcp, "AggregateEntity", new()
        {
            ["entity"] = "User",
            ["groupBy"] = new[] { "EmailConfirmed" },
            ["aggregates"] = new[] { "CountDistinct(Id)" },
            ["filter"] = $"Email == \"{email}\" || Email == \"{otherEmail}\""
        });
        Assert.HasCount(1, answer["rows"]!.AsArray());

        var aggregate = (await ReadRows(server, adminId)).Single(row => row.Id != query.Id);
        Assert.AreEqual((AuditAction.DataRead, AuditItemType.Table), (aggregate.Action, aggregate.ItemType));
        Assert.AreEqual(query.ItemTitle, aggregate.ItemTitle);
        Assert.AreEqual("EmailConfirmed, Id, Email", ChangeOf(aggregate, "Columns"));
        Assert.AreEqual("2", ChangeOf(aggregate, "Rows"));
        AssertHoldsNone(aggregate, email, otherEmail);

        // ---- A refused one read nothing, so there is nothing to say ----
        foreach (var (tool, arguments) in new (string, Dictionary<string, object?>)[]
        {
            ("QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "Id", "PasswordHash" } }),
            ("QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "Id" }, ["filter"] = "SecurityStamp != null" }),
            ("QueryEntity", new() { ["entity"] = "NotAnEntity", ["select"] = new[] { "Id" } }),
            ("AggregateEntity", new() { ["entity"] = "User", ["aggregates"] = new[] { "Max(PasswordHash)" } })
        })
        {
            Assert.IsNotNull((await Call(mcp, tool, arguments))["error"], $"{tool} answered {JsonSerializer.Serialize(arguments)}.");
        }

        Assert.HasCount(2, await ReadRows(server, adminId));
    }

    [TestMethod]
    public async Task AReadOfJobsNamesTheJobs()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, globalAdminGrant) = await DevMcpTestUtils.SignInAsGlobalAdmin(client, cancellationToken);
        await using var _ = globalAdminGrant;
        var adminId = await TestAccountUtils.ReadUserId(server, email, cancellationToken);

        var recipient = $"dev-mcp-{Guid.NewGuid():N}@example.com";
        var hangfire = server.ApiApp.Services.GetRequiredService<IBackgroundJobClient>();
        string[] jobIds = [.. new[] { "482910", "113355" }.Select(code => hangfire.Schedule<EmailServiceJobsRunner>(runner =>
            runner.SendEmailJob(recipient, "Maya", "Your sign-in code", $"Your code is {code}", null!, default), TimeSpan.FromDays(1)))];

        await using var mcp = await DevMcpTestUtils.Connect(server, await DevMcpTestUtils.AccessToken(client), "dev-mcp", cancellationToken);

        // ---- One job: the row the Background jobs page writes for it ----
        await client.GetController<IBackgroundJobsController>().GetJob(jobIds[0], cancellationToken);
        var fromThePage = (await ReadRows(server, adminId)).Single();

        var one = await Call(mcp, "GetHangfireJob", new() { ["jobId"] = jobIds[0] });
        Assert.Contains(recipient, one["arguments"]!.ToJsonString());

        var read = (await ReadRows(server, adminId)).Single(row => row.Id != fromThePage.Id);
        Assert.AreEqual((AuditAction.Viewed, AuditItemType.BackgroundJob, jobIds[0]), (read.Action, read.ItemType, read.ItemId));
        Assert.AreEqual((fromThePage.Action, fromThePage.ItemType, fromThePage.ItemId, fromThePage.ItemTitle), (read.Action, read.ItemType, read.ItemId, read.ItemTitle));
        AssertHoldsNone(read, recipient, "482910");
        //#if (multitenant == true)
        Assert.IsNull(read.TenantId, "Jobs belong to no tenant: the row is in the whole app's log.");
        //#endif

        // ---- A list: one row for the call, with every job it returned ----
        var listed = await Call(mcp, "ListHangfireJobs", new() { ["state"] = "scheduled", ["argumentContains"] = recipient });
        string[] listedIds = [.. listed["jobs"]!.AsArray().Select(job => job!["id"]!.GetValue<string>())];
        Assert.AreSequenceEqual(jobIds.Order().ToArray(), listedIds.Order().ToArray());

        var list = (await ReadRows(server, adminId)).Single(row => row.Id != fromThePage.Id && row.Id != read.Id);
        Assert.AreEqual((AuditAction.Viewed, AuditItemType.BackgroundJob, fromThePage.ItemTitle), (list.Action, list.ItemType, list.ItemTitle));
        Assert.IsNull(list.ItemId);
        Assert.AreEqual(string.Join(", ", listedIds), ChangeOf(list, "Jobs"));
        AssertHoldsNone(list, recipient, "482910", "113355");
        //#if (multitenant == true)
        Assert.IsNull(list.TenantId);
        //#endif

        // ---- Nothing was read of a job that isn't there, or by a list with none ----
        Assert.IsFalse((await Call(mcp, "GetHangfireJob", new() { ["jobId"] = "987654321" }))["found"]!.GetValue<bool>());
        Assert.IsEmpty((await Call(mcp, "ListHangfireJobs", new() { ["state"] = "scheduled", ["argumentContains"] = $"nobody-{Guid.NewGuid():N}" }))["jobs"]!.AsArray());

        Assert.HasCount(3, await ReadRows(server, adminId));
    }
    //#if (multitenant == true)

    /// <summary>The reads span every tenant, so the admin of the one the global admin is signed into doesn't see them.</summary>
    [TestMethod]
    public async Task ATenantsAdminDoesNotSeeTheReads()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (ownerEmail, _) = await TestAccountUtils.CreateAndSignIn(ownerClient, cancellationToken);
        await TestAccountUtils.Elevate(ownerClient, ownerEmail, cancellationToken);
        var tenant = await ownerClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await ownerClient.AuthManager.SwitchTenant(tenant.Id, cancellationToken));

        await using var adminClient = server.CreateAppClient();
        var (email, globalAdminGrant) = await DevMcpTestUtils.SignInAsGlobalAdmin(adminClient, cancellationToken);
        await using var __ = globalAdminGrant;
        Assert.IsTrue(await adminClient.AuthManager.SwitchTenant(tenant.Id, cancellationToken));

        var jobId = server.ApiApp.Services.GetRequiredService<IBackgroundJobClient>().Schedule<EmailServiceJobsRunner>(runner =>
            runner.SendEmailJob("maya@example.com", "Maya", "Your sign-in code", "Your code is 482910", null!, default), TimeSpan.FromDays(1));

        await using (var mcp = await DevMcpTestUtils.Connect(server, await DevMcpTestUtils.AccessToken(adminClient), "dev-mcp", cancellationToken))
        {
            await Call(mcp, "QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "Id" }, ["take"] = 1 });
            await Call(mcp, "AggregateEntity", new() { ["entity"] = "User" });
            await Call(mcp, "GetHangfireJob", new() { ["jobId"] = jobId });
            await Call(mcp, "ListHangfireJobs", new() { ["state"] = "scheduled" });
        }

        Guid[] reads = [.. (await ReadRows(server, await TestAccountUtils.ReadUserId(server, email, cancellationToken))).Select(row => row.Id)];
        Assert.HasCount(4, reads);

        var theReads = new ODataQuery { Filter = $"Id in ({string.Join(", ", reads)})" }.ToString()!;

        Assert.IsNotEmpty((await ownerClient.GetController<IAuditController>().GetLog(cancellationToken)).Items!, "The control: the tenant's admin reads the tenant's log.");
        Assert.IsEmpty((await ownerClient.GetController<IAuditController>().WithQuery(theReads).GetLog(cancellationToken)).Items!, "A tenant's admin sees what was read of the whole app.");
        Assert.HasCount(4, (await adminClient.GetController<IAuditController>().WithQuery(theReads).GetLog(cancellationToken)).Items!, "A global admin doesn't see what was read.");
    }
    //#endif

    private async Task<JsonNode> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
        => JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, tool, arguments, TestContext.CancellationToken))!;

    /// <summary>The rows about what <paramref name="adminId"/> read, whichever tenant they would belong to.</summary>
    private async Task<AuditEntry[]> ReadRows(AppTestServer server, Guid adminId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.UserId == adminId && (row.ItemType == AuditItemType.Table || row.ItemType == AuditItemType.BackgroundJob))
            .ToArrayAsync(TestContext.CancellationToken);
    }

    private static async Task<string?> TableOf<TEntity>(AppTestServer server)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return scope.ServiceProvider.GetRequiredService<AppDbContext>().Model.FindEntityType(typeof(TEntity))!.GetTableName();
    }

    private static string? ChangeOf(AuditEntry row, string field) => row.Changes.Single(change => change.Field == field).After;

    private static void AssertHoldsNone(AuditEntry row, params string[] values)
    {
        var kept = $"{row.ItemId} {row.ItemTitle} {JsonSerializer.Serialize(row.Changes)}";

        foreach (var value in values)
        {
            Assert.DoesNotContain(value, kept, StringComparison.OrdinalIgnoreCase, "The row keeps a value that was read or filtered by.");
        }
    }
}
