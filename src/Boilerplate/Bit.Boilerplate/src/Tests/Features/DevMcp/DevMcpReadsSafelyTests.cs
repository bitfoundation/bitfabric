//+:cnd:noEmit
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Storage;
using Boilerplate.Server.Api.Infrastructure.DevMcp;
//#if (multitenant == true)
//#if (module == "Admin" || module == "Sales")
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Server.Api.Features.Categories;
//#endif
//#endif

namespace Boilerplate.Tests.Features.DevMcp;

[TestClass]
public class DevMcpReadsSafelyTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// What an AI agent reads of the production database through /dev-mcp never holds a credential, however it names or
    /// reaches for one; its queries can't build huge values or run long; it reads every tenant's rows; and its reads work
    /// on the databases that retry on failure, where a slow one ends once rather than being tried again.
    /// </summary>
    [TestMethod]
    public async Task DevMcpReadsSafely()
    {
        var cancellationToken = TestContext.CancellationToken;

        // ---- Reads work under a retrying execution strategy, which SQL Server, PostgreSQL and MySQL all configure ----
        await using (var connection = new SqliteConnection("Data Source=:memory:"))
        {
            await connection.OpenAsync(cancellationToken);

            var options = new DbContextOptionsBuilder<ProbeDbContext>()
                .UseSqlite(connection, sqlite => sqlite.ExecutionStrategy(dependencies => new RetryingExecutionStrategy(dependencies)))
                .Options;

            await using var probe = new ProbeDbContext(options);

            Assert.IsTrue(probe.Database.CreateExecutionStrategy().RetriesOnFailure, "Only meaningful while the strategy really retries.");

            var read = await DevMcpReadOnly.ReadAsync(probe, async token =>
            {
                await probe.Database.ExecuteSqlRawAsync("SELECT 1", token);
                return "read";
            }, cancellationToken);

            Assert.AreEqual("read", read,
                "A transaction opened around the strategy rather than inside it fails every Dev MCP read on SQL Server, PostgreSQL and MySQL.");

            // ---- A read that takes too long ends once, and says so ----
            var runs = 0;
            var tooSlow = await Assert.ThrowsExactlyAsync<TimeoutException>(() => DevMcpReadOnly.ReadAsync(probe, async token =>
            {
                runs++;
                await Task.Delay(Timeout.Infinite, token);
                return "read";
            }, cancellationToken).WaitAsync(TimeSpan.FromSeconds(40), cancellationToken));

            Assert.Contains("longer than 15 seconds", tooSlow.Message, "The agent has to learn that its read was too slow.");
            Assert.AreEqual(1, runs, "A slow read tried again keeps the database busy for an answer that never comes.");
        }

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, globalAdminGrant) = await DevMcpTestUtils.SignInAsGlobalAdmin(client, cancellationToken);
        await using var _ = globalAdminGrant;

        await using var mcp = await DevMcpTestUtils.Connect(server, await DevMcpTestUtils.AccessToken(client), "dev-mcp", cancellationToken);

        // ---- Rows come back projected and capped, and a filter returns the one row it names ----
        var rows = await QueryEntity(mcp, "User", ["Id", "Email"], filter: "Email != null", take: 5);
        var payload = rows.ToJsonString().ToLowerInvariant();

        Assert.IsGreaterThan(0, rows["count"]!.GetValue<int>());
        Assert.DoesNotContain("passwordhash", payload);
        Assert.DoesNotContain("securitystamp", payload);

        Assert.IsLessThanOrEqualTo(100, (await QueryEntity(mcp, "User", ["Id"], take: 10_000))["take"]!.GetValue<int>(), "One call reads a bounded number of rows.");

        var one = await QueryEntity(mcp, "User", ["Email"], filter: $"Email == \"{email}\"");

        Assert.AreEqual(1, one["count"]!.GetValue<int>());
        Assert.AreEqual(email, (one["rows"]![0]!["Email"] ?? one["rows"]![0]!["email"])!.GetValue<string>());

        Assert.Contains("projection", await DevMcpTestUtils.CallText(mcp, "QueryEntity", new() { ["entity"] = "User", ["select"] = Array.Empty<string>() }, cancellationToken),
            StringComparison.OrdinalIgnoreCase, "A query has to name the columns it reads.");

        // ---- A credential column is refused whichever way it is reached for ----
        foreach (var (entity, key, column) in new[] { ("User", "Id", "PasswordHash"), ("User", "Id", "SecurityStamp"), ("User", "Id", "ConcurrencyStamp"), ("UserLogin", "UserId", "ProviderKey"),
            //#if (notification == true)
            // Marked [AuditSecret], as no name tells what they are.
            ("PushNotificationSubscription", "Id", "DeviceId"), ("PushNotificationSubscription", "Id", "PushChannel"), ("PushNotificationSubscription", "Id", "P256dh"),
            ("PushNotificationSubscription", "Id", "Auth"), ("PushNotificationSubscription", "Id", "Endpoint"),
            //#endif
        })
        {
            AssertRefused(await DevMcpTestUtils.CallText(mcp, "QueryEntity", new() { ["entity"] = entity, ["select"] = new[] { key, column } }, cancellationToken), $"selecting {entity}.{column}");
        }

        // Dynamic LINQ names the row itself "it", "this", "root" and "parent": the same column under another name.
        foreach (var path in new[] { "PasswordHash", "it.PasswordHash", "this.PasswordHash", "root.PasswordHash", "parent.PasswordHash", "it.it.PasswordHash" })
        {
            AssertRefused(await DevMcpTestUtils.CallText(mcp, "QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "Id", "Email" }, ["filter"] = $"{path} != null" }, cancellationToken),
                $"filtering on '{path}'");
        }

        // The hash would leak through the order of the rows.
        foreach (var key in new[] { "PasswordHash desc", "it.PasswordHash desc" })
        {
            AssertRefused(await DevMcpTestUtils.CallText(mcp, "QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "Id", "Email" }, ["orderBy"] = key }, cancellationToken),
                $"ordering by '{key}'");
        }

        foreach (var entity in new[] { "WebAuthnCredential", "UserToken", "DataProtectionKey" })
        {
            Assert.Contains("credential", await DevMcpTestUtils.CallText(mcp, "QueryEntity", new() { ["entity"] = entity, ["select"] = new[] { "Id" } }, cancellationToken),
                StringComparison.OrdinalIgnoreCase, $"{entity} holds nothing but credentials.");
        }

        // Ordinary columns that only look close to one are still readable.
        var ordinary = await QueryEntity(mcp, "User", ["Id", "Email", "UserName", "EmailTokenRequestedOn"], filter: $"Email == \"{email}\"");
        Assert.AreEqual(1, ordinary["count"]!.GetValue<int>(), $"Ordinary columns were refused: {ordinary}");

        // ---- Nor through a group or an aggregate, while the counts are right ----
        await using (var otherClient = server.CreateAppClient())
        {
            var (otherEmail, _) = await TestAccountUtils.CreateAndSignIn(otherClient, cancellationToken);

            var grouped = JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, "AggregateEntity", new()
            {
                ["entity"] = "User",
                ["groupBy"] = new[] { "TwoFactorEnabled" },
                ["aggregates"] = new[] { "CountDistinct(Id)" },
                ["filter"] = $"Email == \"{email}\" || Email == \"{otherEmail}\""
            }, cancellationToken))!;

            Assert.AreEqual(2, grouped["matchingRows"]!.GetValue<int>());
            // Only the admin signs in with two factors, so each user is a group of their own.
            Assert.HasCount(2, grouped["rows"]!.AsArray(), $"Result: {grouped}");
        }

        foreach (var arguments in new Dictionary<string, object?>[]
        {
            new() { ["entity"] = "User", ["groupBy"] = new[] { "PasswordHash" } },
            new() { ["entity"] = "User", ["aggregates"] = new[] { "Max(PasswordHash)" } },
            new() { ["entity"] = "User", ["filter"] = "PasswordHash != null" }
        })
        {
            AssertRefused(await DevMcpTestUtils.CallText(mcp, "AggregateEntity", arguments, cancellationToken), "an aggregate over the hash");
        }

        // ---- A query can't build huge values or run long against the production database ----
        foreach (var filter in new[] { "Email == string('a', 1000)", $"Email == \"{new string('a', 5000)}\"", $"Email == \"{new string('\\', 60)}" })
        {
            var result = await DevMcpTestUtils.CallText(mcp, "QueryEntity", new() { ["entity"] = "User", ["select"] = new[] { "Id", "Email" }, ["filter"] = filter }, cancellationToken);

            Assert.IsNull(TryParse(result)?["rows"], $"A filter of {filter.Length} characters was run: {result}");
        }

        //#if ((module == "Admin" || module == "Sales") && multitenant == true)
        // ---- It reads every tenant's rows: the global admin has no tenant selected, and hidden rows mislead the agent ----
        var hiddenName = $"hidden-{Guid.NewGuid():N}";
        var otherTenantId = Guid.CreateVersion7();

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Tenants.AddAsync(new Tenant { Id = otherTenantId, Name = $"t{Guid.NewGuid():N}"[..20], Title = "Other", IsActive = true }, cancellationToken);
            await dbContext.Categories.AddAsync(new Category { Id = Guid.CreateVersion7(), Name = hiddenName, Color = "#000000", TenantId = otherTenantId }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var otherTenantsRows = await DevMcpTestUtils.CallText(mcp, "QueryEntity", new()
        {
            ["entity"] = "Category",
            ["select"] = new[] { "Name", "TenantId" },
            ["filter"] = $"Name == \"{hiddenName}\""
        }, cancellationToken);

        Assert.Contains(hiddenName, otherTenantsRows);
        Assert.Contains(otherTenantId.ToString(), otherTenantsRows, StringComparison.OrdinalIgnoreCase, "Each row says which tenant it came from.");
        //#endif
    }

    /// <summary>What a developer calls a secret of the app's own keeps it from the AI, without <c>[AuditSecret]</c> too.</summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow("WebhookSecret")]
    [DataRow("ClientSecretValue")]
    [DataRow("StorageAccessKey")]
    [DataRow("SigningKey")]
    [DataRow("EncryptionKey")]
    [DataRow("SmtpPassword")]
    public void AColumnNamedAsASecret_Should_StayClosed(string column)
    {
        Assert.IsTrue(DevMcpForbiddenColumns.LooksLikeCredential("Shop", column));
        Assert.IsFalse(DevMcpForbiddenColumns.LooksLikeCredential("Shop", "Key"), "An ordinary key, such as a setting's name, is readable.");
    }

    private async Task<JsonNode> QueryEntity(ModelContextProtocol.Client.McpClient mcp, string entity, string[] select, string? filter = null, int? take = null)
    {
        Dictionary<string, object?> arguments = new() { ["entity"] = entity, ["select"] = select };

        if (filter is not null)
        {
            arguments["filter"] = filter;
        }

        if (take is not null)
        {
            arguments["take"] = take;
        }

        return JsonNode.Parse(await DevMcpTestUtils.CallText(mcp, "QueryEntity", arguments, TestContext.CancellationToken))!;
    }

    /// <summary>Refused as a credential: an error the agent reads, and no row of it.</summary>
    private static void AssertRefused(string result, string what)
    {
        Assert.Contains("forbidden", result, StringComparison.OrdinalIgnoreCase, $"The hash could be read by {what}. Result: {result}");
        Assert.IsNull(TryParse(result)?["rows"], $"Rows came back for {what}. Result: {result}");
    }

    private static JsonNode? TryParse(string text)
    {
        try
        {
            return JsonNode.Parse(text);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private sealed class ProbeDbContext(DbContextOptions<ProbeDbContext> options) : DbContext(options);

    private sealed class RetryingExecutionStrategy(ExecutionStrategyDependencies dependencies)
        : ExecutionStrategy(dependencies, maxRetryCount: 1, maxRetryDelay: TimeSpan.FromMilliseconds(1))
    {
        protected override bool ShouldRetryOn(Exception exception) => true;
    }
}
