using System.Text.Json;
using Bit.Cli.Infrastructure;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class SelfUpdateTests
{
    [TestMethod]
    public void TheSearchOutput_Should_KeepOnlyBitCliVersionsThatLookLikeVersions()
    {
        var output = "Welcome to .NET!\n" + JsonSerializer.Serialize(new
        {
            searchResult = new object[]
            {
                new { sourceName = "nuget.org", packages = new object[] { new { id = "bit.cli", version = "1.7.0" }, new { id = "Bit.Cli", version = "1.7.0; rm -rf ~" }, new { id = "Bit.Boilerplate", version = "11.0.0" } } },
                new { sourceName = "offline" }
            }
        });

        CollectionAssert.AreEqual(new[] { "1.7.0" }, SelfUpdate.ParseVersions(output).ToArray());
        Assert.IsEmpty(SelfUpdate.ParseVersions("error: Unable to load the service index for source https://api.nuget.org/v3/index.json."));
    }

    [TestMethod]
    public async Task TheNewestVersion_Should_ComeFromEveryNuGetSourceAPrereleaseIncluded()
    {
        using var host = new TestHost(HostOs.Linux);
        Lists(host, "1.6.2", "1.6.3", "1.7.0", "1.8.0-pre-01");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.6.2", "1.7.0", "1.8.0-pre-01" }), ("mirror", new[] { "1.6.3" })));

        Assert.AreEqual("1.8.0-pre-01", (await Official(host).LatestAsync(CancellationToken.None)).Latest, "A stable bit takes a prerelease bit Fabric lists, too.");
        CollectionAssert.AreEqual(new[] { "package", "search", "Bit.Cli", "--exact-match", "--format", "json", "--prerelease" }, host.Runner.Calls.Single().Arguments.ToArray());

        Lists(host, "1.6.2", "1.6.3", "1.7.0");

        Assert.AreEqual("1.7.0", (await Official(host, "1.7.0-pre-01").LatestAsync(CancellationToken.None)).Latest, "A prerelease bit takes the release bit Fabric lists.");
    }

    [TestMethod]
    [DataRow(HostOs.Linux, "bit", "/bin/sh")]
    [DataRow(HostOs.Windows, "bit.exe", "powershell.exe")]
    public async Task ANewerBit_Should_CreateTheProjectAndReplaceTheInstalledOneAfterwards(HostOs os, string executable, string updater)
    {
        using var host = new TestHost(os);
        host.AllToolsInstalled();
        host.Services.SelfUpdate = Official(host);
        Lists(host, "1.6.2", "1.7.0");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.6.2", "1.7.0" })));
        var copy = Path.Combine(host.Environment.BitDirectory, "cli", "1.7.0");
        host.Runner.On("dotnet", "tool install", _ =>
        {
            Directory.CreateDirectory(copy);
            File.WriteAllText(Path.Combine(copy, executable), "");
            return new ProcessResult { ExitCode = 0 };
        });
        host.Runner.On("bit", "", 7);

        Assert.AreEqual(7, await host.RunAsync("new", "Contoso", "--redis", "--yes"), host.Output);

        CollectionAssert.AreEqual(new[] { "tool", "install", "Bit.Cli", "--version", "1.7.0", "--tool-path", copy }, host.Runner.Calls.Single(c => c.Arguments is ["tool", "install", ..]).Arguments.ToArray());

        var handOff = host.Runner.Calls.First(c => c.FileName == Path.Combine(copy, executable));
        Assert.IsTrue(handOff.Interactive);
        Assert.IsTrue(handOff.TakesOver, "Ctrl+C is the other bit's to handle.");
        CollectionAssert.AreEqual(new[] { "new", "Contoso", "--redis", "--yes" }, handOff.Arguments.ToArray());
        Assert.AreEqual("1.6.2", handOff.Environment![SelfUpdate.HandedOffVariable]);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "dotnet" && c.Arguments.FirstOrDefault() is "new"), host.Output);

        var update = host.Runner.Detached.Single();
        Assert.AreEqual(updater, update.FileName);
        StringAssert.Contains(update.Arguments[^1], $"{Environment.ProcessId}");
        StringAssert.Contains(update.Arguments[^1], "tool update --global Bit.Cli --version 1.7.0");
    }

    [TestMethod]
    public async Task APinnedTemplateVersion_Should_UseItsOwnBitAndLeaveTheInstalledOneAlone()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Services.SelfUpdate = Official(host);
        var pinned = Directory.CreateDirectory(Path.Combine(host.Environment.BitDirectory, "cli", "1.5.0")).FullName;
        File.WriteAllText(Path.Combine(pinned, "bit"), "");
        host.Runner.On("bit", "", 0);

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--template-version", "1.5.0", "--yes"), host.Output);

        Assert.IsTrue(host.Runner.Calls.Any(c => c.FileName == Path.Combine(pinned, "bit")), host.Output);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments is ["package", "search", ..] or ["tool", "install", ..]));
        Assert.IsEmpty(host.Runner.Detached);
    }

    [TestMethod]
    public async Task ABitThatCantBeDownloaded_Should_LeaveTheRunToThisOne()
    {
        var prompter = new ScriptedPrompter().On("Create it?", false);
        using var host = new TestHost(HostOs.Linux, prompter: prompter);
        host.AllToolsInstalled();
        host.Services.SelfUpdate = Official(host);
        Lists(host, "1.7.0");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.7.0" })));
        host.Runner.On("dotnet", "tool install", 1, "error NU1101: Unable to find package Bit.Cli.");

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso"), host.Output);

        Assert.IsNotNull(prompter.Find("Create it?"));
        Assert.IsEmpty(host.Runner.Detached);
        Assert.IsFalse(Directory.Exists(Path.Combine(host.Environment.BitDirectory, "cli", "1.7.0")));
    }

    [TestMethod]
    public async Task ADryRun_Should_OnlySayANewerBitWouldCreateIt()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Services.SelfUpdate = Official(host);
        Lists(host, "1.7.0");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.7.0" })));

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--dry-run", "--yes"), host.Output);

        StringAssert.Contains(host.Output, "1.7.0");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments is ["tool", "install", ..]));
        Assert.IsEmpty(host.Runner.Detached);
    }

    [TestMethod]
    public async Task BuildsFromSourceCiAndOptOuts_Should_NeverLookForANewerBit()
    {
        await AssertStaysAsync(h => new SelfUpdate(h.Services) { CurrentVersion = "1.6.2", IsOfficialBuild = false, InstallMethod = "tool" });
        await AssertStaysAsync(h => Official(h, install: "dnx"));
        await AssertStaysAsync(h => Official(h), new() { ["GITHUB_ACTIONS"] = "true" });
        await AssertStaysAsync(h => Official(h), new() { [SelfUpdate.OptOutVariable] = "1" });
        await AssertStaysAsync(h => Official(h), new() { [SelfUpdate.HandedOffVariable] = "1.6.1" });
        await AssertStaysAsync(h => Official(h), extra: "--no-update");
        await AssertStaysAsync(h => Official(h), extra: ["--template-package", "Bit.Boilerplate.0.0.0.nupkg"]);
    }

    [TestMethod]
    public async Task BitUpdate_Should_ReplaceTheInstalledBitOnceItEnds()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Services.SelfUpdate = Official(host);
        Lists(host, "1.7.0");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.7.0" })));

        Assert.AreEqual(0, await host.RunAsync("update"), host.Output);

        StringAssert.Contains(host.Runner.Detached.Single().Arguments[^1], "tool update --global Bit.Cli --version 1.7.0");

        using var source = new TestHost(HostOs.Linux);
        source.Services.SelfUpdate = new SelfUpdate(source.Services) { CurrentVersion = "1.6.2", IsOfficialBuild = false, InstallMethod = "local" };

        Assert.AreEqual(0, await source.RunAsync("update"), source.Output);

        Assert.IsEmpty(source.Runner.Calls);
        Assert.IsEmpty(source.Runner.Detached);
    }

    [TestMethod]
    public async Task AnUpdateThatDidntGoThrough_Should_BeSaidByTheNextOne()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Services.SelfUpdate = Official(host);
        Lists(host, "1.7.0");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.7.0" })));
        Directory.CreateDirectory(host.Environment.LogsDirectory);
        File.WriteAllText(Path.Combine(host.Environment.LogsDirectory, "update-1.7.0.log"), "Access to the path is denied.");

        Assert.AreEqual(0, await host.RunAsync("update"), host.Output);

        StringAssert.Contains(host.FlatOutput, "The last update to bit 1.7.0 didn't go through.");
        Assert.HasCount(1, host.Runner.Detached);
    }

    [TestMethod]
    public async Task OnWindows_TheUpdate_Should_WaitForEveryBitThatRuns()
    {
        using var host = new TestHost(HostOs.Windows);
        host.Services.SelfUpdate = Official(host);
        Lists(host, "1.7.0");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.7.0" })));

        Assert.AreEqual(0, await host.RunAsync("update"), host.Output);

        var script = host.Runner.Detached.Single().Arguments[^1];
        StringAssert.Matches(script, new("Get-Process bit .+ Wait-Process -Timeout 3300 .+ tool update --global Bit\\.Cli --version 1\\.7\\.0"));
    }

    [TestMethod]
    public async Task BitUpdate_Should_SayHowToUpdateAToolPathInstall()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Services.SelfUpdate = new SelfUpdate(host.Services) { CurrentVersion = "1.6.2", IsOfficialBuild = true, InstallMethod = "tool-path", BaseDirectory = "/home/me/bin/.store/bit.cli/1.6.2/bit.cli/1.6.2/tools/net10.0/any/" };
        Lists(host, "1.7.0");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.7.0" })));

        Assert.AreEqual(0, await host.RunAsync("update"), host.Output);

        StringAssert.Contains(host.FlatOutput, "dotnet tool update Bit.Cli --tool-path /home/me/bin --version 1.7.0");
        Assert.IsEmpty(host.Runner.Detached);
    }

    [TestMethod]
    public async Task TheNewestVersion_Should_BeTheNewestBitFabricListsThatNuGetHas()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.6.2", "1.7.0", "1.7.1", "1.8.0-pre-01", "1.8.0-pre-02", "1.9.0-pre-01" })));
        // 1.7.1 and 1.8.0-pre-02 are on NuGet, but bit Fabric left them out; it lists 1.9.0, which NuGet doesn't have yet.
        Lists(host, "1.6.2", "1.7.0", "1.8.0-pre-01", "1.9.0");

        Assert.AreEqual("1.8.0-pre-01", (await Official(host).LatestAsync(CancellationToken.None)).Latest, "1.7.1, 1.8.0-pre-02 and 1.9.0-pre-01 are on NuGet, but bit Fabric doesn't list them, and NuGet doesn't have 1.9.0 yet.");
        Assert.AreEqual("1.8.0-pre-01", (await Official(host, "1.7.0-pre-01").LatestAsync(CancellationToken.None)).Latest);
        Assert.AreEqual("1.8.0-pre-01", (await Official(host, "1.8.0-pre-01").LatestAsync(CancellationToken.None)).Latest);
    }

    [TestMethod]
    public async Task BitUpdateCheck_Should_PrintTheNewestVersionAndChangeNothing()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Services.SelfUpdate = Official(host);
        // NuGet doesn't have 1.9.0 yet, though bit Fabric lists it, and it has 1.8.0-pre-02, which bit Fabric left out.
        Lists(host, "1.6.2", "1.7.0", "1.8.0-pre-01", "1.9.0");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.6.2", "1.7.0", "1.8.0-pre-01", "1.8.0-pre-02" })));

        Assert.AreEqual(0, await host.RunAsync("update", "--check"), host.Output);

        Assert.AreEqual("1.8.0-pre-01", host.Output.Trim());
        Assert.IsEmpty(host.Runner.Detached);

        using var source = new TestHost(HostOs.Linux);
        source.Services.SelfUpdate = new SelfUpdate(source.Services) { CurrentVersion = "1.6.2", IsOfficialBuild = false, InstallMethod = "local" };
        Lists(source, "1.7.0");
        source.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.7.0" })));

        Assert.AreEqual(0, await source.RunAsync("update", "--check"), source.Output);

        Assert.AreEqual("1.7.0", source.Output.Trim(), "A build from source can still say which version is the newest.");

        using var offline = new TestHost(HostOs.Linux);
        offline.Services.SelfUpdate = Official(offline);
        offline.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.7.0" })));

        Assert.AreEqual(CliApp.ExitFailed, await offline.RunAsync("update", "--check"), offline.Output);

        Assert.IsFalse(offline.Output.Contains("1.7.0", StringComparison.Ordinal), "Never NuGet's newest alone.");
    }

    [TestMethod]
    public async Task ABitFabricThatCantBeReached_Should_LeaveBitWhereItIs()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Services.SelfUpdate = Official(host);
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.7.0" })));

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("update"), host.Output);

        Assert.IsEmpty(host.Runner.Detached);

        host.Services.SelfUpdate = Official(host);

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--dry-run", "--yes"), host.Output);

        Assert.IsFalse(host.Output.Contains("1.7.0", StringComparison.Ordinal), "No newer bit from NuGet alone.");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments is ["tool", "install", ..]), host.Output);
        Assert.IsEmpty(host.Runner.Detached);
    }

    [TestMethod]
    [DataRow("new", "Contoso", "--yes")]
    [DataRow("update")]
    public async Task BitsOwnVersions_Should_ComeFromTheUsersNuGetSourcesAndNotTheFoldersOwn(params string[] command)
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Services.SelfUpdate = Official(host);
        Lists(host, "1.7.0");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.7.0" })));
        InstallsCopy(host, "1.7.0");
        host.Runner.On("bit", "", 0);

        Assert.AreEqual(0, await host.RunAsync(command), host.Output);

        var folders = host.Runner.Calls.Where(c => c.Arguments is ["package", "search", ..] or ["tool", "install", ..]).Concat(host.Runner.Detached).Select(c => c.WorkingDirectory).Distinct();
        Assert.AreEqual(host.Services.SelfUpdate.CopiesDirectory, folders.Single(), "A NuGet.config in the folder the command runs in has no say in where bit comes from.");
    }

    [TestMethod]
    public async Task ABrokenCopy_Should_BeRemovedAfterBitNewToo()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Services.SelfUpdate = Official(host);
        Lists(host, "1.7.0");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.7.0" })));
        var copy = InstallsCopy(host, "1.7.0");
        host.Runner.On("bit", "", 134);

        Assert.AreEqual(134, await host.RunAsync("new", "Contoso", "--output=-y", "--yes"), host.Output);

        CollectionAssert.AreEqual(new[] { "new", "Contoso", "--output=-y", "--yes" }, host.Runner.Calls.First(c => c.FileName == Path.Combine(copy, "bit")).Arguments.ToArray(), "As it was typed.");

        Assert.IsFalse(Directory.Exists(copy), "The next bit new gets it again.");
    }

    [TestMethod]
    public async Task TheListsNewestBit_Should_NotAskNuGet()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Services.SelfUpdate = Official(host);
        Lists(host, "1.6.0", "1.6.2");

        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--dry-run", "--yes"), host.Output);
        Assert.AreEqual(0, await host.RunAsync("update"), host.Output);

        StringAssert.Contains(host.Output, "bit 1.6.2 is the newest.");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments is ["package", "search", ..]));
    }

    [TestMethod]
    public async Task BitUpdateOnAVersionThatLeftTheList_Should_SayWhichOneToMoveTo()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Services.SelfUpdate = Official(host);
        Lists(host, "1.6.0", "1.6.1");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "1.6.0", "1.6.1", "1.6.2" })));

        Assert.AreEqual(0, await host.RunAsync("update"), host.Output);

        StringAssert.Contains(host.FlatOutput, "dotnet tool update Bit.Cli --global --version 1.6.1 --allow-downgrade");
        Assert.IsFalse(host.Output.Contains("is the newest.", StringComparison.Ordinal), host.Output);
        Assert.IsEmpty(host.Runner.Detached);

        host.AllToolsInstalled();
        Assert.AreEqual(0, await host.RunAsync("new", "Contoso", "--dry-run", "--yes"), host.Output);
        Assert.HasCount(3, host.FlatOutput.Split("--allow-downgrade"), "bit new says it too.");
    }

    private static string InstallsCopy(TestHost host, string version)
    {
        var copy = Path.Combine(host.Environment.BitDirectory, "cli", version);
        host.Runner.On("dotnet", "tool install", _ =>
        {
            Directory.CreateDirectory(copy);
            File.WriteAllText(Path.Combine(copy, "bit"), "");
            return new ProcessResult { ExitCode = 0 };
        });
        return copy;
    }

    private static void Lists(TestHost host, params string[] versions)
    {
        host.BitFabric.Online = true;
        host.BitFabric.Versions = versions;
    }

    private static async Task AssertStaysAsync(Func<TestHost, SelfUpdate> update, Dictionary<string, string>? variables = null, params string[] extra)
    {
        using var host = new TestHost(HostOs.Linux, variables);
        host.AllToolsInstalled();
        host.Services.SelfUpdate = update(host);
        Lists(host, "99.0.0");
        host.Runner.On("dotnet", "package search", 0, Search(("nuget.org", new[] { "99.0.0" })));

        Assert.AreEqual(0, await host.RunAsync(["new", "Contoso", "--dry-run", "--yes", .. extra]), host.Output);

        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments is ["package", "search", ..]), host.Output);
        Assert.IsFalse(host.Output.Contains("99.0.0", StringComparison.Ordinal), host.Output);
    }

    private static SelfUpdate Official(TestHost host, string version = "1.6.2", string install = "tool")
    {
        return new SelfUpdate(host.Services) { CurrentVersion = version, IsOfficialBuild = true, InstallMethod = install };
    }

    private static string Search(params (string Source, string[] Versions)[] sources)
    {
        return JsonSerializer.Serialize(new
        {
            version = 2,
            problems = Array.Empty<object>(),
            searchResult = sources.Select(s => new { sourceName = s.Source, packages = s.Versions.Select(v => new { id = "Bit.Cli", version = v }) })
        });
    }
}
