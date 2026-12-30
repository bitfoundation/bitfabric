using System.Text.Json.Nodes;
using Hangfire;
using Hangfire.States;
using ModelContextProtocol.Client;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Server.Api.Infrastructure.Services;

namespace Boilerplate.Tests.Features.DevMcp;

/// <summary>What /dev-mcp answers an AI agent is short, and says what it means without the app's source code next to it.</summary>
[TestClass]
public class DevMcpAnswersReadAsMeantTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task DevMcpAnswers_Should_BeShortAndReadAsMeant()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, globalAdminGrant) = await DevMcpTestUtils.SignInAsGlobalAdmin(client, cancellationToken);
        await using var _ = globalAdminGrant;

        await using var mcp = await DevMcpTestUtils.Connect(server, await DevMcpTestUtils.AccessToken(client), "dev-mcp", cancellationToken);

        // ---- An enum is its name, and a filter takes that name back ----
        await client.GetController<IUserController>().Update(new() { FullName = "مایا", Gender = Gender.Female }, cancellationToken);

        var user = await Call(mcp, "QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "FullName", "Gender" }, ["filter"] = $"Email == \"{email}\" && Gender == \"{nameof(Gender.Female)}\"" });
        Assert.Contains($"\"{nameof(Gender.Female)}\"", user.ToJsonString(), "A number says nothing of what it stands for.");

        Assert.Contains("\"مایا\"", await DevMcpTestUtils.CallText(mcp, "QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "FullName" }, ["filter"] = $"Email == \"{email}\"" }, cancellationToken), "A letter as a code costs three times its size.");

        // ---- A page says whether more rows follow ----
        List<string> roles = [];
        for (var (skip, more) = (0, true); more; skip++)
        {
            var page = await Call(mcp, "QueryEntity", new() { ["entity"] = "Role", ["select"] = new[] { "Id" }, ["orderBy"] = "Name desc", ["skip"] = skip, ["take"] = 1 });
            roles.Add(page["rows"]!.AsArray().Single()!["id"]!.ToString());
            more = page["truncated"]!.GetValue<bool>();
        }
        Assert.HasCount((await Call(mcp, "AggregateEntity", new() { ["entity"] = "Role" }))["matchingRows"]!.GetValue<int>(), roles.Distinct());

        // ---- A linked entity's column is read like the entity's own ----
        var session = await Call(mcp, "QueryEntity", new() { ["entity"] = "UserSession", ["select"] = new[] { "Id", "User.Email" }, ["filter"] = $"User.Email == \"{email}\"", ["take"] = 1 });
        Assert.Contains($"\"user_Email\":\"{email}\"", session.ToJsonString());
        var perUser = await Call(mcp, "AggregateEntity", new() { ["entity"] = "UserSession", ["groupBy"] = new[] { "User.Email" }, ["filter"] = $"User.Email == \"{email}\"" });
        Assert.Contains($"\"user_Email\":\"{email}\"", perUser.ToJsonString());

        // ---- The tables' names come without their columns, and one entity's description with them ----
        var names = await DevMcpTestUtils.CallText(mcp, "GetDatabaseSchema", [], cancellationToken);
        Assert.IsLessThan(8 * 1024, names.Length, "Looking up a table's name costs the whole model.");
        Assert.DoesNotContain("\n", names, "Only an AI reads it, and pays for the line breaks and the spaces.");
        Assert.Contains(entity => entity!["entity"]!.GetValue<string>() is "User" && entity["table"] is not null, JsonNode.Parse(names)!["entities"]!.AsArray());

        var description = await DevMcpTestUtils.CallText(mcp, "GetDatabaseSchema", new() { ["entityName"] = "User" }, cancellationToken);
        Assert.Contains($"\"clrType\":\"{nameof(Gender)}\"", description, "A type that may be empty is named like any other.");

        // ---- A filter finds a part of a text, and only of a column that may be read ----
        foreach (var filter in new[] { $"Email.Contains(\"{email[2..^2]}\")", $"it.Email.StartsWith(\"{email[..^2]}\")", $"Email.EndsWith(\"{email[2..]}\")" })
        {
            var found = await Call(mcp, "QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "Email" }, ["filter"] = filter });
            Assert.IsNull(found["error"], $"{filter}: {found}");
            Assert.AreEqual(1, found["count"]!.GetValue<int>(), $"{filter}: {found}");
        }

        foreach (var filter in new[] { "PasswordHash.Contains(\"A\")", "it.PasswordHash.StartsWith(\"A\")", "Email.Contains(PasswordHash)", "Email.ToLower() == \"a\"" })
        {
            Assert.IsNotNull((await Call(mcp, "QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "Email" }, ["filter"] = filter }))["error"], $"{filter} was run.");
        }

        // ---- A list of jobs leaves out what each of them carries, and one job shows it ----
        var recipient = $"dev-mcp-{Guid.NewGuid():N}@example.com";
        var hangfire = server.ApiApp.Services.GetRequiredService<IBackgroundJobClient>();
        var jobId = hangfire.Schedule<EmailServiceJobsRunner>(runner => runner.SendEmailJob(recipient, "Maya", "Your sign-in code", "Your code is 482910", null!, default), TimeSpan.FromDays(1));

        var listed = await Call(mcp, "ListHangfireJobs", new() { ["state"] = "any", ["argumentContains"] = recipient });
        Assert.AreEqual(jobId, listed["jobs"]!.AsArray().Single()!["id"]!.GetValue<string>());
        Assert.IsGreaterThan(DateTimeOffset.UtcNow.AddHours(23), listed["jobs"]![0]!["at"]!.GetValue<DateTimeOffset>(), "A scheduled job's time is when it runs.");
        Assert.DoesNotContain("482910", listed.ToJsonString());
        Assert.Contains("482910", (await Call(mcp, "GetHangfireJob", new() { ["jobId"] = jobId })).ToJsonString());

        // ---- No job is listed as waiting that isn't, on a storage in a database too ----
        for (var i = 0; i < 3; i++)
        {
            hangfire.Create<EmailServiceJobsRunner>(runner => runner.SendEmailJob(recipient, "Maya", "Hello", "Hello", null!, default), new EnqueuedState("nobody"));
        }

        var monitoring = server.ApiApp.Services.GetRequiredService<JobStorage>().GetMonitoringApi();

        foreach (var job in (await Call(mcp, "ListHangfireJobs", new() { ["state"] = "enqueued", ["queue"] = "nobody" }))["jobs"]!.AsArray())
        {
            Assert.AreEqual(EnqueuedState.StateName, monitoring.JobDetails(job!["id"]!.GetValue<string>()).History[0].StateName, $"It says that a job waits which doesn't: {job}");
        }
    }

    private async Task<JsonNode> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
        => JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, tool, arguments, TestContext.CancellationToken))!;
}
