using System.Text.Json;
using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.Audit.Dtos;
using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Projects;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// The activity log of a team's own items (bitfabric-internal/specs/audit-log.md, What is recorded), and its MCP tool,
/// GetActivity.
/// </summary>
public partial class ProjectMonitoringTests
{
    [TestMethod]
    public async Task RenamingAProject_AndChangingAWebhook_Should_WriteRows_WithoutTheWebhooksAddress()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var environment = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        await client.GetController<IProjectsController>().Rename(new() { Id = environment.ProjectId, Name = "Contoso" }, TestContext.CancellationToken);

        var incidents = client.GetController<IProjectIncidentsController>();
        var settings = await incidents.GetAlertSettings(environment.Id, TestContext.CancellationToken);
        settings.Routes = [.. settings.Routes, new() { Step = 0, Channel = ProjectAlertChannel.Webhook, WebhookFormat = ProjectWebhookFormat.Slack, Address = $"{FakeCustomerApp.WebhookOrigin}/services/T000" }];
        settings = await incidents.SaveAlertSettings(settings, TestContext.CancellationToken);
        var webhookRoute = settings.Routes.Single(route => route.Channel is ProjectAlertChannel.Webhook);
        webhookRoute.Address = $"{FakeCustomerApp.WebhookOrigin}/services/T001";
        await incidents.SaveAlertSettings(settings, TestContext.CancellationToken);

        var mine = (await client.GetController<IAuditController>().WithQuery(new ODataQuery { OrderBy = "At desc" }.ToString()!).GetMine(TestContext.CancellationToken)).Items!;

        Assert.Contains(row => row.ItemType is AuditItemType.Project && row.Action is AuditAction.Created, mine, "Connecting the app wrote no row for the project it made.");

        var rename = mine.Single(row => row.ItemType is AuditItemType.Project && row.Action is AuditAction.Updated);
        Assert.AreEqual(environment.ProjectId.ToString(), rename.ItemId);
        Assert.AreEqual("Contoso", rename.ItemTitle);
        var name = rename.Changes.Single();
        Assert.AreEqual(("Name", "Customer app", "Contoso"), (name.Field, name.Before, name.After));

        Assert.DoesNotContain(row => row.ItemType is AuditItemType.AlertRoute && row.Action is not AuditAction.Created && row.ItemId != webhookRoute.Id.ToString(), mine, "A route nobody touched wrote a row past its creation.");

        var webhook = mine.Where(row => row.ItemType is AuditItemType.AlertRoute && row.ItemId == webhookRoute.Id.ToString()).ToArray();
        Assert.AreSequenceEqual(new[] { AuditAction.Updated, AuditAction.Created }, webhook.Select(row => row.Action).ToArray());
        var address = webhook[0].Changes.Single();
        Assert.AreEqual(("Address", "••••••", "••••••"), (address.Field, address.Before, address.After), "A webhook's address is a secret.");
        Assert.IsTrue(webhook.All(row => row.ItemTitle == "Contoso"), "A route is known by its environment's name.");
        Assert.DoesNotContain(row => row.Changes.Any(change => change.Before?.Contains("/services/") is true || change.After?.Contains("/services/") is true), mine);

        Assert.DoesNotContain(row => row.ItemType is AuditItemType.Monitoring && row.Action is AuditAction.Updated, mine, "A round of checks wrote a row.");
    }

    /// <summary>Whoever reconnects an app becomes the one whose approval bit Fabric uses, though the app stayed connected all along.</summary>
    [TestMethod]
    public async Task Disconnecting_AndEachReconnecting_Should_WriteARow()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var monitorings = client.GetController<IMonitoringsController>();
        var environment = await Connect(monitorings, customerApp, "customer.example");

        await monitorings.Disconnect(environment.Id, TestContext.CancellationToken);
        await Connect(monitorings, customerApp, "customer.example");
        await Connect(monitorings, customerApp, "customer.example");

        var mine = (await client.GetController<IAuditController>().WithQuery(new ODataQuery { OrderBy = "At asc" }.ToString()!).GetMine(TestContext.CancellationToken)).Items!;
        var rows = mine.Where(row => row.ItemType is AuditItemType.Monitoring && row.Action is AuditAction.Updated && row.ItemId == environment.Id.ToString()).ToArray();
        Assert.AreSequenceEqual(new[] { "ConnectionStatus: Disconnected", "ConnectionStatus: Connected", "ConnectionStatus: Connected" },
            rows.Select(row => $"{row.Changes.Single().Field}: {row.Changes.Single().After}").ToArray());
    }

    [TestMethod]
    public async Task GetActivity_Should_GiveATeamAdminTheTeamsRows_AndRefuseAMemberWithoutAuditView()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var owner = await SignInWithATeamOfTheirOwn(server);
        var team = (await owner.GetController<ILicenseController>().GetTeams(null, TestContext.CancellationToken)).Single().Id;
        var environment = await Connect(owner.GetController<IMonitoringsController>(), customerApp, "customer.example");
        await owner.GetController<IProjectsController>().Rename(new() { Id = environment.ProjectId, Name = "Contoso" }, TestContext.CancellationToken);

        // The owner signed in with a password, which isn't the confirmation the Activity log page asks for.
        await using (var unconfirmedMcp = await ConnectToMcp(server, await AccessTokenOf(owner)))
        {
            var unconfirmed = await Call(unconfirmedMcp, "GetActivity");
            Assert.IsTrue(unconfirmed.TryGetProperty("message", out _), "The app's own session read the activity log without a recent confirmation.");
            Assert.IsFalse(unconfirmed.TryGetProperty("rows", out _));
        }

        await TestAccountUtils.Elevate(owner, IAuthTokenProvider.ParseAccessToken(await AccessTokenOf(owner), validateExpiry: false).GetEmail()!, TestContext.CancellationToken);
        await using var mcp = await ConnectToMcp(server, await AccessTokenOf(owner));

        var everything = await Call(mcp, "GetActivity");
        Assert.AreEqual("Test team", everything.GetProperty("team").GetString());
        var rows = everything.GetProperty("rows").EnumerateArray().ToArray();
        Assert.AreEqual(rows.Length, everything.GetProperty("total").GetInt32());
        var times = rows.Select(row => row.GetProperty("at").GetDateTimeOffset()).ToArray();
        Assert.AreSequenceEqual(times.OrderDescending().ToArray(), times, "Newest first.");
        Assert.Contains(row => row.GetProperty("itemType").GetString() == "Monitoring" && row.GetProperty("action").GetString() == "Created", rows);

        var renamed = await Call(mcp, "GetActivity", new() { ["itemType"] = "Project", ["action"] = "Updated" });
        var rename = renamed.GetProperty("rows").EnumerateArray().Single();
        Assert.AreEqual("Contoso", rename.GetProperty("item").GetString());
        var change = rename.GetProperty("changes").EnumerateArray().Single();
        Assert.AreEqual(("Name", "Customer app", "Contoso"), (change.GetProperty("field").GetString(), change.GetProperty("before").GetString(), change.GetProperty("after").GetString()));

        var ownerEmail = rename.GetProperty("whoEmail").GetString();
        Assert.AreEqual(rows.Length, (await Call(mcp, "GetActivity", new() { ["person"] = ownerEmail })).GetProperty("total").GetInt32(), "Everything in the log was the owner's doing.");
        Assert.IsTrue((await Call(mcp, "GetActivity", new() { ["person"] = "nobody-on-this-team" })).TryGetProperty("message", out _), "A person who did nothing in the team isn't found.");

        var firstPage = await Call(mcp, "GetActivity", new() { ["take"] = 1 });
        Assert.HasCount(1, firstPage.GetProperty("rows").EnumerateArray().ToArray());
        Assert.IsTrue(firstPage.GetProperty("hasMore").GetBoolean());

        var lastYear = await Call(mcp, "GetActivity", new() { ["from"] = DateTimeOffset.UtcNow.AddYears(-1), ["to"] = DateTimeOffset.UtcNow.AddDays(-1) });
        Assert.AreEqual(0, lastYear.GetProperty("total").GetInt32(), "A period before the team existed has no rows.");

        // A member without Audit_View, as accepting an invitation makes one.
        var memberEmail = await TestUsers.SignUp(server, TestContext.CancellationToken);
        await JoinTeam(server, memberEmail, team);
        await using var member = server.CreateAppClient();
        await member.AuthManager.SignIn(new() { Email = memberEmail, Password = TestUsers.Password }, TestContext.CancellationToken);
        Assert.IsTrue(await member.AuthManager.SwitchTenant(team, TestContext.CancellationToken));
        await using var memberMcp = await ConnectToMcp(server, await AccessTokenOf(member));

        var refused = await Call(memberMcp, "GetActivity");
        Assert.IsTrue(refused.TryGetProperty("message", out _), "A member without Audit_View read the activity log.");
        Assert.IsFalse(refused.TryGetProperty("rows", out _));
    }
}
