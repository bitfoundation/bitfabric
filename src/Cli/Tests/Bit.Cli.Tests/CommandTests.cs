using System.Text.Json;
using Bit.Cli.Commands;
using Bit.Cli.Infrastructure;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class CommandTests
{
    [TestMethod]
    public void ANestedCommand_Should_BeNamedByItsWholePath()
    {
        var root = CliApp.BuildRootCommand(() => throw new InvalidOperationException());

        CollectionAssert.AreEqual(new[] { "migration", "remove" }, CliApp.CommandPath(root.Parse(["migration", "remove"]).CommandResult, root).ToArray());
        CollectionAssert.AreEqual(new[] { "remove" }, CliApp.CommandPath(root.Parse(["remove"]).CommandResult, root).ToArray());
        Assert.IsEmpty(CliApp.CommandPath(root.Parse([]).CommandResult, root));
    }

    [TestMethod]
    public void EveryCommandAndOption_Should_HaveADescription()
    {
        var root = CliApp.BuildRootCommand(() => throw new InvalidOperationException());

        foreach (var command in root.Subcommands)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(command.Description), command.Name);

            foreach (var option in command.Options.Where(o => o.Name is not "--help" and not "-h"))
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(option.Description), $"{command.Name} {option.Name}");
            }
        }
    }

    [TestMethod]
    public async Task About_Should_SayWhereTheBuildComesFrom()
    {
        using var host = new TestHost();

        Assert.AreEqual(0, await host.RunAsync("about"));

        StringAssert.Contains(host.Output, BuildInfo.Version);
    }

    [TestMethod]
    public async Task Telemetry_Should_SaveTheLevel()
    {
        using var host = new TestHost();

        Assert.AreEqual(0, await host.RunAsync("telemetry", "off"));
        StringAssert.Contains(File.ReadAllText(Path.Combine(host.Home, ".bitplatform", "settings.json")), "\"telemetry\": \"off\"");
        StringAssert.Contains(host.FlatOutput, "Telemetry is off, apart from error reports");
        StringAssert.Contains(host.FlatOutput, "a random id for this computer and the project's id");
    }

    [TestMethod]
    public async Task Telemetry_Should_SayWhatOverridesTheSetting()
    {
        using var host = new TestHost(variables: new Dictionary<string, string> { ["DO_NOT_TRACK"] = "1" });

        Assert.AreEqual(0, await host.RunAsync("telemetry", "all"));
        StringAssert.Contains(host.Output, "DO_NOT_TRACK");
    }

    [TestMethod]
    public async Task New_Should_RefuseAFolderThatIsntEmpty()
    {
        using var host = new TestHost();
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        File.WriteAllText(Path.Combine(folder, "keep.txt"), "");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("new", "Contoso", "--yes"));
        Assert.IsTrue(File.Exists(Path.Combine(folder, "keep.txt")));
    }

    [TestMethod]
    public async Task New_Should_RejectAnUnknownChoice()
    {
        using var host = new TestHost();

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("new", "Contoso", "--database", "Oracle", "--yes"));
        StringAssert.Contains(host.Output, "PostgreSQL");
    }

    [TestMethod]
    public async Task ADryRun_Should_ShowThePlanAndChangeNothing()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();

        var exitCode = await host.RunAsync("new", "Contoso.Shop", "--database", "postgresql", "--redis", "--aspire", "false", "--platforms", "web,android", "--dry-run", "--yes");

        Assert.AreEqual(0, exitCode, host.Output);
        Assert.IsFalse(Directory.Exists(Path.Combine(host.WorkingDirectory, "Contoso.Shop")));
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "new"));
    }

    [TestMethod]
    public async Task BuildProperties_Should_AcceptTheDotnetFormsAndRefuseOthers()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "-p:EnforceCodeStyleInBuild=true", "-p", "Environment=Staging", "--property:InvariantGlobalization=true", "--no-browsers", "--dry-run", "--yes"), host.Output);
        Assert.IsFalse(host.Output.Contains("Chromium", StringComparison.Ordinal), host.Output);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("new", "Contoso", "-p:EnforceCodeStyleInBuild", "--dry-run", "--yes"), host.Output);
    }

    [TestMethod]
    public async Task AGitHubRepo_Should_NeedGit()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("new", "Contoso", "--github-repo", "--no-git", "--dry-run", "--yes"), host.Output);
    }

    [TestMethod]
    public async Task ADryRun_Should_PlanTheGitHubRepoAndItsCli()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.NotFound("gh");
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--github-repo", "--dry-run", "--yes"), host.Output);

        StringAssert.Contains(host.Output, "GitHub CLI");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "gh" && c.Arguments.FirstOrDefault() is "repo" or "auth"));
    }

    [TestMethod]
    public async Task ADryRun_Should_ListMissingToolsNeededByTheProject()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.NotFound("docker");
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";

        var exitCode = await host.RunAsync("new", "Contoso", "--dry-run", "--yes");

        Assert.AreEqual(0, exitCode, host.Output);
        StringAssert.Contains(host.Output, "Docker");
        StringAssert.Contains(host.Output, "sudo");
    }

    [TestMethod]
    public async Task Doctor_Should_FailTheCheckWhenANeededToolIsMissing()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();

        Assert.AreEqual(0, await host.RunAsync("doctor"));

        host.Runner.NotFound("node");
        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("doctor"));
        StringAssert.Contains(host.Output, "bit doctor --fix");
    }

    [TestMethod]
    public async Task Setup_Should_RequireAProjectFolder()
    {
        using var host = new TestHost();

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("setup", "--yes"));
    }

    [TestMethod]
    [DataRow("com.companyname.")]
    [DataRow("com.contoso.$shop")]
    public async Task Setup_Should_RefuseAnAppIdTheNativeAppsCantHave(string appId)
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName;
        File.WriteAllText(Path.Combine(folder, "Shop.Web.slnf"), "{}");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "src", "Client", "Shop.Client.Maui")).FullName, "Shop.Client.Maui.csproj"), $"<Project>\n  <PropertyGroup>\n    <ApplicationId>{appId}</ApplicationId>\n  </PropertyGroup>\n</Project>\n");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("setup", folder, "--platforms", "android", "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, appId);
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task Setup_Should_TakeAnAppIdFromAnMSBuildProperty()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName;
        File.WriteAllText(Path.Combine(folder, "Shop.Web.slnf"), "{}");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "src", "Client", "Shop.Client.Maui")).FullName, "Shop.Client.Maui.csproj"), "<Project><PropertyGroup><ShopAppId>com.contoso.shop</ShopAppId><ApplicationId>$(ShopAppId)</ApplicationId></PropertyGroup></Project>");

        Assert.AreEqual(0, await host.RunAsync("setup", folder, "--platforms", "android", "--yes", "--no-tools", "--no-workloads", "--no-restore", "--no-build", "--no-run", "--no-open"), host.Output);
    }

    [TestMethod]
    public async Task SetupOfTheLinuxAppAlone_Should_CheckTheLinuxAppsAppId()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName;
        File.WriteAllText(Path.Combine(folder, "Shop.Web.slnf"), "{}");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "src", "Client", "Shop.Client.Linux")).FullName, "Shop.Client.Linux.csproj"), "<Project><PropertyGroup><ApplicationId>com.companyname.1shop</ApplicationId></PropertyGroup></Project>");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("setup", folder, "--platforms", "linux", "--yes"), host.Output);
        StringAssert.Contains(host.FlatOutput, "src/Client/Shop.Client.Linux/Shop.Client.Linux.csproj");
        StringAssert.Contains(host.FlatOutput, "com.companyname.1shop");
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task Setup_Should_CheckTheAppIdOfAMauiProjectTheSolutionLists()
    {
        using var host = new TestHost(HostOs.Linux);
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName;
        const string maui = "src/Client/Shop.Client.Operations.Maui/Shop.Client.Operations.Maui.csproj";
        File.WriteAllText(Path.Combine(folder, "Shop.Web.slnf"), "{}");
        File.WriteAllText(Path.Combine(folder, "Shop.slnx"), $"""<Solution><Project Path="{maui}" /></Solution>""");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, maui))!);
        File.WriteAllText(Path.Combine(folder, maui), "<Project><PropertyGroup><ApplicationId>com.companyname.</ApplicationId></PropertyGroup></Project>");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("setup", folder, "--platforms", "android", "--yes"), host.Output);

        StringAssert.Contains(host.FlatOutput, maui);
    }

    [TestMethod]
    public async Task Decode_Should_RunTheBitMinifierThatWroteTheMap()
    {
        using var host = new TestHost();
        var packages = Path.Combine(host.Home, ".nuget", "packages");
        var minifier = Path.Combine(Directory.CreateDirectory(Path.Combine(packages, "bit.minifier", "10.8.0-pre-01", "tools")).FullName, "Bit.Minifier.dll");
        File.WriteAllText(minifier, "");
        var map = WriteMap(host, "# Bit.Minifier 10.8.0-PRE-01");
        File.WriteAllText(Path.Combine(host.WorkingDirectory, "trace.txt"), "   at _a.aa(String name)\n");

        Assert.AreEqual(0, await host.RunAsync("decode", map, "trace.txt"));

        var run = host.Runner.Calls.Single();
        Assert.AreEqual("dotnet", run.FileName);
        CollectionAssert.AreEqual(new[] { minifier, "--decode", map, Path.Combine(host.WorkingDirectory, "trace.txt") }, run.Arguments.ToArray());
        Assert.IsTrue(run.Interactive);
    }

    [TestMethod]
    public async Task Decode_Should_RestoreTheBitMinifierTheCacheDoesNotHave()
    {
        using var host = new TestHost();
        var packages = Path.Combine(host.Root, "packages");
        var minifier = Path.Combine(packages, "bit.minifier", "10.8.0", "tools", "Bit.Minifier.dll");
        var map = WriteMap(host, "# Bit.Minifier 10.8.0");
        string? project = null;
        host.Runner.On("dotnet", "restore", spec =>
        {
            project = File.ReadAllText(Path.Combine(spec.WorkingDirectory!, "restore.csproj"));
            Directory.CreateDirectory(Path.GetDirectoryName(minifier)!);
            File.WriteAllText(minifier, "");
            Directory.CreateDirectory(Path.Combine(spec.WorkingDirectory!, "obj"));
            File.WriteAllText(Path.Combine(spec.WorkingDirectory!, "obj", "project.assets.json"), JsonSerializer.Serialize(new { packageFolders = new Dictionary<string, object> { [packages + Path.DirectorySeparatorChar] = new { } } }));
            return new ProcessResult { ExitCode = 0 };
        });

        Assert.AreEqual(0, await host.RunAsync("decode", map));

        StringAssert.Contains(project, "<PackageDownload Include=\"Bit.Minifier\" Version=\"[10.8.0]\" />");
        CollectionAssert.Contains(host.Runner.Calls[0].Arguments.ToArray(), $"-p:RestoreRootConfigDirectory={host.WorkingDirectory}");
        Assert.AreEqual(Path.Combine(host.Environment.BitDirectory, "decode"), Path.GetDirectoryName(host.Runner.Calls[0].WorkingDirectory), "Others can plant build files in the shared temp folder.");
        Assert.IsFalse(Directory.Exists(host.Runner.Calls[0].WorkingDirectory));
        CollectionAssert.AreEqual(new[] { minifier, "--decode", map }, host.Runner.Calls[1].Arguments.ToArray());
    }

    [TestMethod]
    public async Task Decode_Should_SayWhyTheBitMinifierCouldNotBeRestored()
    {
        using var host = new TestHost();
        var map = WriteMap(host, "# Bit.Minifier 99.0.0");
        host.Runner.On("dotnet", "restore", 1, "  Determining projects to restore...\n  restore.csproj : error NU1102: Unable to find package Bit.Minifier with version (= 99.0.0)\n");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("decode", map));

        StringAssert.Contains(host.FlatOutput, "error NU1102");
        Assert.HasCount(1, host.Runner.Calls);
    }

    [TestMethod]
    [DataRow("App\tT\tApp.Services.Worker\t_a")]
    [DataRow("# Bit.Minifier ../../evil")]
    [DataRow("# Bit.Minifier 10.8.0\" />")]
    public async Task Decode_Should_RefuseAMapThatDoesNotNameItsBitMinifier(string firstLine)
    {
        using var host = new TestHost();
        var map = WriteMap(host, firstLine);

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("decode", map));
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public void Decode_Should_FindTheNewestMapUnderObj()
    {
        using var host = new TestHost();
        var older = Path.Combine(Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "obj", "Release", "net10.0")).FullName, "bit-minifier.map");
        var newer = Path.Combine(Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "src", "App", "obj", "Release", "net10.0")).FullName, "bit-minifier.map");
        File.WriteAllText(older, "");
        File.WriteAllText(newer, "");
        File.SetLastWriteTimeUtc(older, DateTime.UtcNow.AddDays(-1));
        File.WriteAllText(Path.Combine(host.WorkingDirectory, "bit-minifier.map"), "");

        Assert.AreEqual(newer, DecodeCommand.FindMap(host.WorkingDirectory));
    }

    private static string WriteMap(TestHost host, string firstLine)
    {
        var map = Path.Combine(host.WorkingDirectory, "bit-minifier.map");
        File.WriteAllLines(map, [firstLine, "App\tT\tApp.Services.Worker\t_a"]);
        return map;
    }
}
