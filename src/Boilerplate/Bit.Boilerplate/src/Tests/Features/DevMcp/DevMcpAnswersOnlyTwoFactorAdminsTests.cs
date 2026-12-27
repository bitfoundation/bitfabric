//+:cnd:noEmit
using Hangfire;
using System.Text.Json.Nodes;
using Boilerplate.Server.Api.Infrastructure.Services;

namespace Boilerplate.Tests.Features.DevMcp;

[TestClass]
public class DevMcpAnswersOnlyTwoFactorAdminsTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// /dev-mcp lets a global admin's AI agent read the running deployment - which environment it is, every health check,
    /// the schema and the migrations, Hangfire's jobs - and lets in nobody else: not an anonymous caller, not a signed-in
    /// user, not a global admin without two-factor, not two-factor without the feature. Its tools and the chatbot's /mcp
    /// tools stay apart.
    /// </summary>
    [TestMethod]
    public async Task DevMcpAnswersOnlyTwoFactorAdmins()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        // ---- Nobody but a two-factor global admin gets in ----
        Assert.AreEqual(HttpStatusCode.Unauthorized, await DevMcpTestUtils.ProbeInitialize(server, "dev-mcp", accessToken: null, cancellationToken));

        await using (var userClient = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(userClient, cancellationToken);

            Assert.AreEqual(HttpStatusCode.Forbidden, await DevMcpTestUtils.ProbeInitialize(server, "dev-mcp", await DevMcpTestUtils.AccessToken(userClient), cancellationToken),
                "Anyone with an account could query the production database.");
        }

        await using (var featureOnlyClient = server.CreateAppClient())
        {
            var (_, userId) = await TestAccountUtils.CreateAndSignIn(featureOnlyClient, cancellationToken);
            await using var grant = await TestAccountUtils.MakeGlobalAdmin(featureOnlyClient, userId, cancellationToken);

            Assert.AreEqual(HttpStatusCode.Forbidden, await DevMcpTestUtils.ProbeInitialize(server, "dev-mcp", await DevMcpTestUtils.AccessToken(featureOnlyClient), cancellationToken),
                "A global admin without two-factor holds the feature and must still be refused.");
        }

        await using (var twoFactorOnlyClient = server.CreateAppClient())
        {
            var (email, userId) = await TestAccountUtils.CreateAndSignIn(twoFactorOnlyClient, cancellationToken);
            await DevMcpTestUtils.EnableTwoFactorAndSignInWithIt(twoFactorOnlyClient, email, userId, cancellationToken);

            Assert.AreEqual(HttpStatusCode.Forbidden, await DevMcpTestUtils.ProbeInitialize(server, "dev-mcp", await DevMcpTestUtils.AccessToken(twoFactorOnlyClient), cancellationToken),
                "Two-factor on its own grants nothing.");
        }

        await using var adminClient = server.CreateAppClient();
        await using var globalAdminGrant = (await DevMcpTestUtils.SignInAsGlobalAdmin(adminClient, cancellationToken)).Grant;
        var accessToken = await DevMcpTestUtils.AccessToken(adminClient);

        await using var mcp = await DevMcpTestUtils.Connect(server, accessToken, "dev-mcp", cancellationToken);

        // ---- The agent learns which deployment it is acting on: an agent can have Test's and Production's side by side ----
        Assert.IsNotNull(mcp.ServerInfo);
        Assert.Contains(AppEnvironment.Current, mcp.ServerInfo.Title ?? string.Empty);
        Assert.Contains(AppEnvironment.Current, mcp.ServerInstructions ?? string.Empty);

        // ---- Its tools aren't the chatbot's, and the chatbot's /mcp, open to every signed-in user, offers none of them ----
        var devTools = (await mcp.ListToolsAsync(cancellationToken: cancellationToken)).Select(tool => tool.Name).ToArray();

        Assert.Contains("QueryEntity", devTools);
        Assert.DoesNotContain("GetCurrentDateTime", devTools);

        //#if (signalR == true)
        await using (var chatbotMcp = await DevMcpTestUtils.Connect(server, accessToken, "mcp", cancellationToken))
        {
            var chatbotTools = (await chatbotMcp.ListToolsAsync(cancellationToken: cancellationToken)).Select(tool => tool.Name).ToArray();

            Assert.Contains("GetCurrentDateTime", chatbotTools);
            Assert.DoesNotContain("QueryEntity", chatbotTools);
            Assert.DoesNotContain("GetDeploymentInfo", chatbotTools);
            // It reports the caller's own request back to it, and the chatbot answers anonymous visitors.
            Assert.DoesNotContain("GetDiagnosticReport", chatbotTools);
        }
        //#endif

        // ---- Each health check, as /health runs them, and /health says the same in one word ----
        var healthJson = JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, "GetHealth", [], cancellationToken))!;
        var checks = healthJson["checks"]!.AsArray();

        foreach (var critical in new[] { "binStorage", "AppDbContext", "hangfire" })
        {
            var check = checks.SingleOrDefault(entry => string.Equals(entry!["name"]!.GetValue<string>(), critical, StringComparison.OrdinalIgnoreCase));

            Assert.IsNotNull(check, $"GetHealth has no '{critical}' check, which fails /health and takes the instance out of rotation.");
            Assert.AreEqual("Healthy", check["status"]!.GetValue<string>(), $"'{critical}' is {check["status"]}: {check["description"]}");
        }

        using (var httpClient = server.CreateRawHttpClient())
        {
            // Unhealthy is a 503 with the same one word in its body.
            using var response = await httpClient.GetAsync("health", cancellationToken);
            var publicStatus = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();

            Assert.AreEqual(healthJson["status"]!.GetValue<string>(), publicStatus, "The agent and the load balancer must be told the same.");
        }

        // ---- Its tools work on the admin's own session, which the second factor she just signed in with confirmed ----
        Assert.Contains("issuer", await DevMcpTestUtils.CallText(mcp, "GetDeploymentInfo", [], cancellationToken), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("rows", await DevMcpTestUtils.CallText(mcp, "QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "Id", "Email" }, ["take"] = 1 }, cancellationToken),
            StringComparison.OrdinalIgnoreCase);

        // ---- The schema it writes its queries against, with the filters QueryEntity bypasses, and Hangfire's tables marked ----
        var user = JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, "GetDatabaseSchema", new() { ["entityName"] = "User" }, cancellationToken))!["entities"]![0]!;

        Assert.AreEqual("User", user["entity"]!.GetValue<string>());
        Assert.Contains(property => property!["name"]!.GetValue<string>() == "Email", user["properties"]!.AsArray());
        Assert.IsNotNull(user["queryFilters"]);

        var unknown = JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, "GetDatabaseSchema", new() { ["entityName"] = "NotAnEntity" }, cancellationToken))!;
        Assert.IsNotNull(unknown["error"], "An unknown entity is an error the agent reads, not an empty schema.");

        var schema = JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, "GetDatabaseSchema", new() { ["entityName"] = (string?)null }, cancellationToken))!;
        Assert.Contains(entity => entity!["hangfireStorage"]?.GetValue<bool>() is true, schema["entities"]!.AsArray(),
            "Hangfire's tables are marked, so the agent reads jobs through the Hangfire tools.");

        // ---- Whether the deployment has a migration pending ----
        var migrations = JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, "GetAppliedMigrations", [], cancellationToken))!;

        Assert.IsNotNull(migrations["applied"]);
        Assert.IsNotNull(migrations["pending"]);
        Assert.IsTrue(migrations["canConnect"]!.GetValue<bool>());

        // ---- Why a user's e-mail never arrived: the job that sends it, found by its recipient ----
        var recipient = $"dev-mcp-{Guid.NewGuid():N}@example.com";
        var jobId = server.ApiApp.Services.GetRequiredService<IBackgroundJobClient>().Enqueue<EmailServiceJobsRunner>(runner =>
            runner.SendEmailJob(recipient, "Dev MCP", "Invitation", "<p>body</p>"));

        var stats = JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, "GetHangfireStats", [], cancellationToken))!;
        Assert.IsFalse(string.IsNullOrWhiteSpace(stats["jobExpiration"]?.GetValue<string>()));

        Assert.IsFalse(string.IsNullOrWhiteSpace(await DevMcpTestUtils.CallText(mcp, "ListHangfireRecurringJobs", [], cancellationToken)));

        var listed = JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, "ListHangfireJobs", new() { ["state"] = "any", ["argumentContains"] = recipient }, cancellationToken))!;
        Assert.IsNotNull(listed["jobs"]);

        var details = JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, "GetHangfireJob", new() { ["jobId"] = jobId }, cancellationToken))!;
        Assert.IsTrue(details["found"]!.GetValue<bool>());
        Assert.Contains(recipient, string.Join(" ", details["arguments"]!.AsArray().Select(argument => argument!.ToString())));
    }
}
