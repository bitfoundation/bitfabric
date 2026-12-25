using System.Security.AccessControl;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Templates;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class SystemPromptsTests
{
    private const string Rule = @"v2.10|Action=Allow|Active=TRUE|Dir=In|Protocol=6|Profile=Public|App=C:\tools\cloudflared.exe|Name=cloudflared.exe|Desc=cloudflared.exe|Defer=User|";

    [TestMethod]
    public async Task TheFirewallsPrompt_Should_BeAnnouncedOnlyForAProgramItHasNoRuleFor()
    {
        async Task<string> NoticeAsync(HostOs os, string? rule, bool terminal = true)
        {
            using var host = new TestHost(os, prompter: terminal ? new ScriptedPrompter() : null);
            host.Services.FirewallPrograms = () => rule is null ? [] : [SystemPrompts.ProgramOf(rule)!];
            await SystemPrompts.GiveFirewallNoticeAsync(host.Services, "cloudflared", program => program == @"C:\tools\cloudflared.exe", "Cancel is fine.", CancellationToken.None);
            return host.FlatOutput;
        }

        StringAssert.Contains(await NoticeAsync(HostOs.Windows, null), "Windows Firewall may ask about cloudflared. Cancel is fine.");
        StringAssert.Contains(await NoticeAsync(HostOs.Windows, Rule.Replace("cloudflared.exe|Name", "other.exe|Name", StringComparison.Ordinal)), "Windows Firewall may ask");
        Assert.AreEqual("", await NoticeAsync(HostOs.Windows, Rule));
        Assert.AreEqual("", await NoticeAsync(HostOs.Windows, null, terminal: false));
        Assert.AreEqual("", await NoticeAsync(HostOs.MacOS, null));
        Assert.IsNull(SystemPrompts.ProgramOf("v2.10|Action=Allow|Active=TRUE|Dir=In|Protocol=6|Name=A port|"));
    }

    [TestMethod]
    [DataRow("http://localhost:5030;http://*:5030", true)]
    [DataRow("http://localhost:5030", false)]
    public async Task DotnetRun_Should_AnnounceTheFirewallsPromptWhenTheServerIsOpenToTheNetwork(string urls, bool announced)
    {
        using var host = new TestHost(HostOs.Windows, prompter: new ScriptedPrompter());
        var project = new ProjectContext { Name = "Contoso", Directory = Path.Combine(host.WorkingDirectory, "Contoso"), Platforms = new HashSet<Platform> { Platform.Web } };
        var settings = Directory.CreateDirectory(Path.Combine(project.ServerWebDirectory, "Properties")).FullName;
        File.WriteAllText(Path.Combine(settings, "launchSettings.json"), $$"""{ "profiles": { "Contoso.Server.Web": { "commandName": "Project", "applicationUrl": "{{urls}}" } } }""");

        await new ProjectSteps(host.Services, project).GiveFirewallNoticeAsync(CancellationToken.None);
        Assert.AreEqual(announced, host.FlatOutput.Contains("Windows Firewall may ask about Contoso.Server.Web", StringComparison.Ordinal), host.Output);

        var said = host.Output.Length;
        host.Services.FirewallPrograms = () => [Path.Combine(project.ServerWebDirectory, "bin", "Debug", "net11.0", "contoso.server.web.exe").ToLowerInvariant()];
        await new ProjectSteps(host.Services, project).GiveFirewallNoticeAsync(CancellationToken.None);
        Assert.AreEqual(said, host.Output.Length, "Windows doesn't ask about it again.");
    }

    [TestMethod]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AWorkloadInstall_Should_AnnounceDotnetsOwnPrompt_AndNotOpenItOnceDeclined(bool declined)
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows, prompter: new ScriptedPrompter());
        var project = new ProjectContext { Name = "Contoso", Directory = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName, Platforms = new HashSet<Platform> { Platform.Web } };
        var dotnet = Path.Combine(host.Root, "dotnet");
        Directory.CreateDirectory(Path.Combine(dotnet, "host", "fxr"));
        using var readOnly = new RemoveTests.Denied(dotnet, FileSystemRights.CreateFiles);
        host.Runner.Executables["dotnet"] = Path.Combine(dotnet, "dotnet.exe");
        host.Runner.LacksWorkloads("wasm-tools");
        host.Services.AdministratorDeclined = declined;

        var result = await new ProjectSteps(host.Services, project).WorkloadsAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(declined ? StepStatus.Warning : StepStatus.Succeeded, result.Status, result.Detail);
        Assert.AreEqual(declined ? 0 : 1, host.Runner.Calls.Count(c => c.Arguments.Contains("install")));
        Assert.AreEqual(declined is false, host.FlatOutput.Contains("Windows will ask once for administrator permission", StringComparison.Ordinal), host.Output);
    }

    [TestMethod]
    public void ApplesStandIns_Should_CountAsMissingUntilItsDeveloperToolsAreInstalled()
    {
        Assert.IsTrue(AppleDeveloperTools.IsStandIn("/usr/bin/git", null, _ => false));
        Assert.IsTrue(AppleDeveloperTools.IsStandIn("/usr/bin/xcodebuild", null, _ => false));
        Assert.IsFalse(AppleDeveloperTools.IsStandIn("/usr/bin/git", null, folder => folder is "/Library/Developer/CommandLineTools"));
        Assert.IsFalse(AppleDeveloperTools.IsStandIn("/usr/bin/git", "/Applications/Xcode-beta.app/Contents/Developer", _ => false));
        Assert.IsFalse(AppleDeveloperTools.IsStandIn("/opt/homebrew/bin/git", null, _ => false));
        Assert.IsFalse(AppleDeveloperTools.IsStandIn("/usr/bin/curl", null, _ => false));
    }
}
