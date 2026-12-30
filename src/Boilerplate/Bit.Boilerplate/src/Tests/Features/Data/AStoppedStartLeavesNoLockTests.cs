using Microsoft.Data.Sqlite;

namespace Boilerplate.Tests.Features.Data;

[TestClass]
public class AStoppedStartLeavesNoLockTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>Someone stops a new project's first start while it sets up the tables, and starts it again.</summary>
    [TestMethod]
    public async Task TheNextStart_Should_NotWaitForAStoppedOnesLock()
    {
        var file = Path.Combine(TestContext.TestRunDirectory!, $"{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={file};Pooling=false";

        await using (var connection = new SqliteConnection(connectionString))
        {
            await connection.OpenAsync(TestContext.CancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE "__EFMigrationsLock" ("Id" INTEGER NOT NULL PRIMARY KEY, "Timestamp" TEXT NOT NULL);
                INSERT INTO "__EFMigrationsLock" VALUES (1, '2026-12-30 08:00:00');
                """;
            await command.ExecuteNonQueryAsync(TestContext.CancellationToken);
        }

        await Server.Api.Program.Main([$"--environment={Environments.Development}", "--MigrateDatabaseAndExit=true", $"--ConnectionStrings:sqlite={connectionString}"])
            .WaitAsync(TimeSpan.FromSeconds(60), TestContext.CancellationToken);
    }
}
