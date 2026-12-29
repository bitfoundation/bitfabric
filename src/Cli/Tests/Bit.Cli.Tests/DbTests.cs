using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class DbTests
{
    [TestMethod]
    public void HashOf_Should_BeWhatAspireNamesTheAppHostsVolumesWith()
    {
        // A volume Aspire 13.6 made for this AppHost: bit.fabric.server.apphost-2d0846bc33-postgresserver-data
        Assert.AreEqual("2d0846bc33", ProjectDatabase.HashOf(@"D:\Sources\bitfabric.Worktrees\137-dev-blazor-server\src\Fabric\src\Server\Bit.Fabric.Server.AppHost\Bit.Fabric.Server.AppHost.csproj"));
    }

    [TestMethod]
    public async Task Reset_Should_DeleteOnlyThisAppHostsDatabaseContainerAndVolume()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProject(host, """builder.AddPostgres("postgresserver").WithDbGate().WithDataVolume();""");
        var hash = ProjectDatabase.HashOf(AppHost(project));
        var ours = $"contoso.server.apphost-{hash}-postgresserver-data";
        host.Runner.On("aspire", "ps", 0, "[]");
        host.Runner.On("docker", "version", 0, "28.5.1");
        host.Runner.On("docker", "volume ls", 0, $"{ours}\ncontoso.server.apphost-0123456789-postgresserver-data\ncontoso.server.apphost-{hash}-keycloak-data\n");
        host.Runner.On("docker", $"ps -a --filter volume={ours}", 0, $"postgresserver-{hash[..8]}\n");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("db", "reset", "--project", project, "--yes"), host.Output);

        var docker = host.Runner.Calls.Where(c => c.FileName is "docker").Select(c => string.Join(' ', c.Arguments)).ToList();
        CollectionAssert.Contains(docker, $"rm --force postgresserver-{hash[..8]}");
        CollectionAssert.Contains(docker, $"volume rm --force {ours}");
        Assert.AreEqual(1, docker.Count(c => c.StartsWith("volume rm", StringComparison.Ordinal)), "Another worktree's database and the AppHost's other volumes stay.");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "aspire" && c.Arguments[0] is "stop"));
    }

    [TestMethod]
    public async Task Reset_Should_FindADataVolumeWhoseNameGoesOnAfterData()
    {
        // bit Fabric's AppHost keeps each PostgreSQL major's data apart: bit.fabric.server.apphost-<hash>-postgresserver-data-pg19,
        // beside the previous major's -data, which this AppHost's reset deletes too.
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProject(host, """builder.AddPostgres("postgresserver").WithDbGate().WithV18PlusDataVolume();""");
        var hash = ProjectDatabase.HashOf(AppHost(project));
        var pg19 = $"contoso.server.apphost-{hash}-postgresserver-data-pg19";
        var pg18 = $"contoso.server.apphost-{hash}-postgresserver-data";
        host.Runner.On("aspire", "ps", 0, "[]");
        host.Runner.On("docker", "version", 0, "28.5.1");
        host.Runner.On("docker", "volume ls", 0, string.Join('\n',
            pg19,
            pg18,
            "contoso.server.apphost-0123456789-postgresserver-data-pg19",
            $"contoso.server.apphost-{hash}-postgresserver-replica-data",
            $"contoso.server.apphost-{hash}-postgresserver-datastore",
            $"contoso.server.apphost-{hash}-dbgate-data") + "\n");
        host.Runner.On("docker", $"ps -a --filter volume={pg19}", 0, $"postgresserver-{hash[..8]}\n");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("db", "reset", "--project", project, "--yes"), host.Output);

        var removed = host.Runner.Calls.Where(c => c.FileName is "docker" && c.Arguments is ["volume", "rm", ..]).Select(c => c.Arguments[^1]).ToList();
        CollectionAssert.AreEquivalent(new[] { pg19, pg18 }, removed, "Another worktree's volume, another resource's and DbGate's stay.");
        Assert.IsTrue(host.Runner.Calls.Any(c => c.FileName is "docker" && string.Join(' ', c.Arguments) == $"rm --force postgresserver-{hash[..8]}"));
    }

    [TestMethod]
    public async Task Reset_Should_StopTheRunningAppAndDeleteTheSqliteFile()
    {
        var temp = Directory.CreateTempSubdirectory("bit-cli-db-").FullName;

        try
        {
            using var host = new TestHost(HostOs.Linux, variables: new Dictionary<string, string> { ["TMPDIR"] = temp });
            var project = CreateProject(host, """builder.AddSqlite("sqlite", databasePath, "ContosoDb.db");""");
            File.WriteAllText(Path.Combine(temp, "ContosoDb.db"), "data");
            File.WriteAllText(Path.Combine(temp, "ContosoDb.db-wal"), "data");
            host.Runner.On("aspire", "ps", 0, $$"""[{"appHostPath":"{{Path.GetDirectoryName(AppHost(project))!.Replace("\\", "\\\\")}}"}]""");

            Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("db", "reset", "--project", project, "--yes"), host.Output);

            Assert.IsTrue(host.Runner.Calls.Any(c => c.FileName is "aspire" && c.Arguments[0] is "stop"));
            Assert.IsFalse(File.Exists(Path.Combine(temp, "ContosoDb.db")));
            Assert.IsFalse(File.Exists(Path.Combine(temp, "ContosoDb.db-wal")));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [TestMethod]
    public async Task Reset_Should_NeedYesWithoutATerminal()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProject(host, """builder.AddPostgres("postgresserver");""");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("db", "reset", "--project", project), host.Output);

        StringAssert.Contains(host.FlatOutput, "--yes");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "docker"));
    }

    [TestMethod]
    public async Task ResetWithoutAspire_Should_RestoreAProjectThatWasNeverRestoredBeforeEfCoreDropsTheDatabase()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        var api = Path.Combine(project, "src", "Server", "Contoso.Server.Api");
        Write(Path.Combine(project, "Contoso.slnx"), "<Solution />");
        Write(Path.Combine(api, "Contoso.Server.Api.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk.Web\" />");
        Write(Path.Combine(api, "Infrastructure", "Data", "AppDbContext.cs"), "public partial class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options);");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("db", "reset", "--project", project, "--yes"), host.Output);

        var calls = host.Runner.Calls.Select(c => string.Join(' ', c.Arguments)).ToList();
        Assert.HasCount(2, calls);
        Assert.AreEqual("restore src/Server/Contoso.Server.Api", calls[0]);
        StringAssert.StartsWith(calls[1], "dnx dotnet-ef -- database drop --force --context AppDbContext");
    }

    [TestMethod]
    public async Task Open_Should_StartDbGateNextToTheRunningAppAndGiveItsAddress()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProject(host, """builder.AddPostgres("postgresserver").WithDbGate();""");
        host.Runner.On("aspire", "ps", 0, $$"""[{"appHostPath":"{{Path.GetDirectoryName(AppHost(project))!.Replace("\\", "\\\\")}}"}]""");
        host.Runner.On("aspire", "describe dbgate", 0, """{"resources":[{"name":"dbgate","urls":[{"url":"http://localhost:49152","isInternal":false}]}]}""");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("db", "open", "--project", project, "--no-open"), host.Output);

        Assert.IsTrue(host.Runner.Calls.Any(c => c.FileName is "aspire" && string.Join(' ', c.Arguments).StartsWith("resource dbgate start", StringComparison.Ordinal)));
        StringAssert.Contains(host.FlatOutput, "http://localhost:49152");
    }

    [TestMethod]
    public async Task Open_Should_AskForTheAppFirst()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProject(host, """builder.AddPostgres("postgresserver").WithDbGate();""");
        host.Runner.On("aspire", "ps", 0, "[]");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("db", "open", "--project", project), host.Output);

        StringAssert.Contains(host.FlatOutput, "bit run");
    }

    [TestMethod]
    public async Task ResetWithoutAspire_Should_DeleteTheSqliteFileTheAppUses()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProjectWithoutAspire(host, "Data Source=App_Data/ContosoDb.db;");
        var database = Path.Combine(project, "src", "Server", "Contoso.Server.Web", "App_Data", "ContosoDb.db");
        Write(database, "data");
        Write($"{database}-wal", "data");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("db", "reset", "--project", project), host.Output);
        StringAssert.Contains(host.FlatOutput, "ContosoDb.db");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("db", "reset", "--project", project, "--yes"), host.Output);

        Assert.IsFalse(File.Exists(database), host.Output);
        Assert.IsFalse(File.Exists($"{database}-wal"));
        StringAssert.Contains(host.FlatOutput, "The database is reset");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ResetWithoutAspire_Should_NameTheDatabaseItDropsButNotItsPassword(bool yes)
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProjectWithoutAspire(host, "Server=db.contoso.com;Database=Shop;User Id=sa;Password=P@ssw0rd!;TrustServerCertificate=True");

        await host.RunAsync(["db", "reset", "--project", project, .. yes ? ["--yes"] : Array.Empty<string>()]);

        StringAssert.Contains(host.FlatOutput, "Shop");
        StringAssert.Contains(host.FlatOutput, "db.contoso.com");
        Assert.DoesNotContain("P@ssw0rd!", host.FlatOutput);
    }

    [TestMethod]
    public async Task ResetWithoutAspire_Should_DropTheDevelopmentDatabase_WhateverTheShellIsSetTo()
    {
        using var host = new TestHost(HostOs.Linux, variables: new Dictionary<string, string> { ["ASPNETCORE_ENVIRONMENT"] = "Production", ["DOTNET_ENVIRONMENT"] = "Production" });
        var project = CreateProjectWithoutAspire(host, "Server=localhost;Database=Shop");

        await host.RunAsync("db", "reset", "--project", project, "--yes");

        var drop = host.Runner.Calls.Single(call => call.Arguments.Contains("drop"));
        Assert.AreEqual("Development", drop.Environment?["ASPNETCORE_ENVIRONMENT"]);
        Assert.AreEqual("Development", drop.Environment?["DOTNET_ENVIRONMENT"]);
    }

    [TestMethod]
    public async Task Reset_Should_NotSayItReset_WhenThereWasNothing()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProject(host, """builder.AddPostgres("postgresserver").WithDataVolume();""");
        host.Runner.On("aspire", "ps", 0, "[]");
        host.Runner.On("docker", "version", 0, "28.5.1");
        host.Runner.On("docker", "volume ls", 0, "another-volume\n");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("db", "reset", "--project", project, "--yes"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Nothing to reset");
        Assert.DoesNotContain("The database is reset", host.FlatOutput);
    }

    [TestMethod]
    public async Task ResetWithoutAspire_Should_NotSayItReset_WhenEfCoreFoundNoDatabase()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProjectWithoutAspire(host, "Server=localhost;Database=Shop");
        host.Runner.On("dotnet", "dnx dotnet-ef -- database drop", 0, "info:    Dropping database 'Shop' on server 'localhost'.\ninfo:    Database 'Shop' did not exist, no action was taken.");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("db", "reset", "--project", project, "--yes"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Nothing to reset");
        Assert.DoesNotContain("The database is reset", host.FlatOutput);
    }

    [TestMethod]
    public async Task Reset_Should_SayThatEveryCloneUsesTheSqliteFile()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProject(host, """builder.AddSqlite("sqlite", databasePath, "ContosoDb.db");""");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("db", "reset", "--project", project), host.Output);

        StringAssert.Contains(host.FlatOutput, "ContosoDb.db");
        StringAssert.Contains(host.FlatOutput, "every clone and worktree");
    }

    [TestMethod]
    public async Task Reset_Should_NameTheContainerWithoutATerminal()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProject(host, """builder.AddPostgres("postgresserver");""");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("db", "reset", "--project", project), host.Output);

        StringAssert.Contains(host.FlatOutput, "postgresserver container");
    }

    [TestMethod]
    public async Task Reset_Should_FindAnAppHostWithAnotherName()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProjectWithoutAspire(host, "Host=db.contoso.com;Database=Shop");
        var appHost = Path.Combine(project, "src", "Shop.AppHost");
        Write(Path.Combine(project, "Contoso.slnx"), """<Solution><Project Path="src/Shop.AppHost/Shop.AppHost.csproj" /></Solution>""");
        Write(Path.Combine(appHost, "Shop.AppHost.csproj"), "<Project />");
        Write(Path.Combine(appHost, "Program.cs"), """builder.AddPostgres("postgresserver").WithDataVolume();""");
        host.Runner.On("aspire", "ps", 0, "[]");
        host.Runner.On("docker", "version", 0, "28.5.1");

        await host.RunAsync("db", "reset", "--project", project, "--yes");

        Assert.IsFalse(host.Runner.Calls.Any(call => call.Arguments.Contains("drop")), host.Output);
        Assert.IsTrue(host.Runner.Calls.Any(call => call.Arguments is ["volume", "ls", ..]), host.Output);
    }

    [TestMethod]
    public async Task Reset_Should_LeaveTheAppRunning_WhenItFindsNoDatabase()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProject(host, "// the database is a cloud one");
        host.Runner.On("aspire", "ps", 0, $$"""[{"appHostPath":"{{AppHost(project).Replace("\\", "\\\\")}}"}]""");

        Assert.AreNotEqual(CliApp.ExitOk, await host.RunAsync("db", "reset", "--project", project, "--yes"), host.Output);

        Assert.IsFalse(host.Runner.Calls.Any(call => call.Arguments is ["stop", ..]), host.Output);
    }

    [TestMethod]
    public async Task Reset_Should_NotTakeAnotherAppHostForThisOne()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProject(host, """builder.AddPostgres("postgresserver");""");
        host.Runner.On("aspire", "ps", 0, $$"""[{"appHostPath":"{{(Path.GetDirectoryName(AppHost(project)) + "2").Replace("\\", "\\\\")}}"}]""");
        host.Runner.On("docker", "version", 0, "28.5.1");

        await host.RunAsync("db", "reset", "--project", project, "--yes");

        Assert.IsFalse(host.Runner.Calls.Any(call => call.Arguments is ["stop", ..]), host.Output);
    }

    [TestMethod]
    public async Task Open_Should_SayWhereToStartDbGate_WhenItDidntStart()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProject(host, """builder.AddPostgres("postgresserver").WithDbGate();""");
        host.Runner.On("aspire", "ps", 0, $$"""[{"appHostPath":"{{Path.GetDirectoryName(AppHost(project))!.Replace("\\", "\\\\")}}"}]""");
        host.Runner.On("aspire", "wait", 1, "Timed out");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("db", "open", "--project", project, "--no-open"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Start DbGate from the Aspire dashboard.");
    }

    [TestMethod]
    public async Task Open_Should_GiveAConnectionStringAToolReads()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateProjectWithoutAspire(host, @"Server=(localdb)\\MSSQLLocalDB;Database=Shop");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("db", "open", "--project", project), host.Output);

        StringAssert.Contains(host.FlatOutput, @"Server=(localdb)\MSSQLLocalDB;Database=Shop");
    }

    [TestMethod]
    public async Task Open_Should_GiveTheSqliteFilesWholePath()
    {
        using var host = new TestHost();
        var project = CreateProjectWithoutAspire(host, "Data Source=App_Data/ContosoDb.db;");
        Write(Path.Combine(project, "src", "Server", "Contoso.Server.Web", "App_Data", "ContosoDb.db"), "data");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("db", "open", "--project", project), host.Output);

        StringAssert.Contains(host.Output.ReplaceLineEndings(""), Path.Combine("Contoso.Server.Web", "App_Data", "ContosoDb.db"));
    }

    /// <param name="connectionString">As it is written in the settings' JSON.</param>
    private static string CreateProjectWithoutAspire(TestHost host, string connectionString)
    {
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        var api = Path.Combine(project, "src", "Server", "Contoso.Server.Api");
        Write(Path.Combine(project, "Contoso.slnx"), "<Solution />");
        Write(Path.Combine(api, "Contoso.Server.Api.csproj"), $$"""<Project Sdk="Microsoft.NET.Sdk.Web"><ItemGroup><PackageReference Include="Microsoft.EntityFrameworkCore.{{(connectionString.StartsWith("Data Source", StringComparison.Ordinal) ? "Sqlite" : "SqlServer")}}" /></ItemGroup></Project>""");
        Write(Path.Combine(api, "obj", "project.assets.json"), "{}");
        Write(Path.Combine(api, "Infrastructure", "Data", "AppDbContext.cs"), "public partial class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options);");
        Write(Path.Combine(api, "appsettings.json"), $$"""{ "ConnectionStrings": { "database": "{{connectionString}}" } }""");
        return project;
    }

    private static string AppHost(string project) => Path.Combine(project, "src", "Server", "Contoso.Server.AppHost", "Contoso.Server.AppHost.csproj");

    private static string CreateProject(TestHost host, string database)
    {
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        Write(Path.Combine(project, "Contoso.slnx"), "<Solution />");
        Write(Path.Combine(project, "Contoso.Web.slnf"), "{}");
        Write(AppHost(project), """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Include="Aspire.Hosting.AppHost" /></ItemGroup></Project>""");
        Write(Path.Combine(Path.GetDirectoryName(AppHost(project))!, "Infrastructure", "Extensions", "IDistributedApplicationBuilderExtensions.cs"), database);
        return project;
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
