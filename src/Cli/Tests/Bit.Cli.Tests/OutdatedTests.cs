using System.Globalization;
using System.Net;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class OutdatedTests
{
    [TestMethod]
    public async Task ReadPins_Should_FindEveryKindOfPinWithItsFileAndLine()
    {
        using var host = new TestHost();
        var project = CreateProject(host);

        var pins = await new Outdated(host.Services, project).ReadPinsAsync(CancellationToken.None);

        Assert.Contains(new Pin(PinKind.NuGet, "Bit.BlazorUI", "11.0.0-pre-3", Path.Combine(project, "src", "Directory.Packages.props"), 3), pins);
        Assert.Contains(new Pin(PinKind.NuGet, "Humanizer", "2.14.1", Path.Combine(project, "src", "Contoso.Server.Api", "Contoso.Server.Api.csproj"), 1), pins);
        Assert.Contains(new Pin(PinKind.NuGet, "MSTest.Sdk", "4.0.0", Path.Combine(project, "src", "Contoso.Tests", "Contoso.Tests.csproj"), 1), pins);
        Assert.Contains(new Pin(PinKind.Npm, "typescript", "5.9.3", Path.Combine(project, "src", "Client", "package.json"), 3), pins);
        Assert.Contains(new Pin(PinKind.Sdk, "dotnet-sdk", "10.0.100", Path.Combine(project, "global.json"), 3), pins);
        Assert.Contains(new Pin(PinKind.NuGet, "dotnet-ef", "10.0.1", Path.Combine(project, ".config", "dotnet-tools.json"), 5), pins);
        Assert.Contains(new Pin(PinKind.Action, "actions/checkout", "v5.0.0", Path.Combine(project, ".github", "workflows", "ci.yml"), 5), pins);
        Assert.IsFalse(pins.Any(p => p.Name is "Contoso.Shared"), "A version from an MSBuild property isn't a pin.");
        Assert.IsFalse(pins.Any(p => p.Name is "local-tool"), "A file: dependency isn't a pin.");
    }

    [TestMethod]
    public async Task ReadPins_Should_LeaveOutTheWorktreesInsideTheProjectAndWhatGitIgnores()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath(), realProcesses: true);
        using var identity = new GitIdentity(host.Root);
        var project = CreateProject(host);
        Write(Path.Combine(project, ".gitignore"), "node_modules/\n.playwright-mcp/\n");
        await GitAsync(project, "init", "-b", "main");
        await GitAsync(project, "add", ".");
        await GitAsync(project, "commit", "-m", "First");
        await GitAsync(project, "worktree", "add", Path.Combine(project, ".claude", "worktrees", "cart"), "-b", "cart");
        Write(Path.Combine(project, ".playwright-mcp", "scratch", "package.json"), """{ "dependencies": { "left-pad": "^1.3.0" } }""");

        var pins = await new Outdated(host.Services, project).ReadPinsAsync(CancellationToken.None);

        Assert.Contains(new Pin(PinKind.NuGet, "Humanizer", "2.14.1", Path.Combine(project, "src", "Contoso.Server.Api", "Contoso.Server.Api.csproj"), 1), pins);
        Assert.AreEqual(1, pins.Count(p => p.Name is "Humanizer"), string.Join('\n', pins.Where(p => p.Name is "Humanizer").Select(p => p.File)));
        Assert.IsFalse(pins.Any(p => p.Name is "left-pad"), "A folder git ignores isn't the project's.");
    }

    [TestMethod]
    public async Task Outdated_Should_ListThePinsWithANewerVersionAndExitThreeWithCheck()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        host.BitFabric.Online = true;
        host.BitFabric.Versions = ["11.0.0-pre-15", "11.0.0-pre-16"];
        host.Services.Http = new Registries(new Dictionary<string, string>
        {
            ["https://api.nuget.org/v3-flatcontainer/bit.blazorui/index.json"] = """{"versions":["10.4.0","11.0.0-pre-3","11.0.0-pre-15","11.0.0-pre-16","11.0.0-pre-17"]}""",
            ["https://api.nuget.org/v3-flatcontainer/humanizer/index.json"] = """{"versions":["2.14.1","3.0.0-beta.54"]}""",
            ["https://api.nuget.org/v3-flatcontainer/mstest.sdk/index.json"] = """{"versions":["4.0.0","4.0.2"]}""",
            ["https://api.nuget.org/v3-flatcontainer/dotnet-ef/index.json"] = """{"versions":["10.0.1"]}""",
            ["https://registry.npmjs.org/typescript"] = """{"versions":{"5.9.3":{},"6.0.2":{}}}""",
            ["https://api.github.com/repos/actions/checkout/releases?per_page=100"] = """[{"tag_name":"v5.0.0","draft":false},{"tag_name":"v6.0.1","draft":false}]""",
            ["https://builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json"] = """{"releases-index":[{"channel-version":"11.0","latest-sdk":"11.0.100"},{"channel-version":"10.0","latest-sdk":"10.0.203"}]}"""
        });

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        var output = host.FlatOutput;
        StringAssert.Contains(output, "Bit.BlazorUI 11.0.0-pre-3 11.0.0-pre-16", "bit platform's packages take the newest bit Fabric lists, not 11.0.0-pre-17, which it leaves out.");
        StringAssert.Contains(output, "MSTest.Sdk 4.0.0 4.0.2");
        StringAssert.Contains(output, "typescript 5.9.3 6.0.2");
        StringAssert.Contains(output, "actions/checkout v5.0.0 v6.0.1");
        StringAssert.Contains(output, "dotnet-sdk 10.0.100 10.0.203", "The SDK stays on its own .NET version.");
        Assert.IsFalse(output.Contains("Humanizer", StringComparison.Ordinal), "A stable pin doesn't compare with prereleases.");
        Assert.IsFalse(output.Contains("dotnet-ef", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task Outdated_Should_SkipOnlyTheVersionAHoldNames_AndTryTheNextOneAgain()
    {
        using var host = new TestHost();
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        Write(Path.Combine(project, "Contoso.slnx"), "<Solution />");
        Write(Path.Combine(project, "src", "Directory.Packages.props"), """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Aspire.Hosting" Version="13.6.0" />
                <PackageVersion Include="Polly" Version="8.6.2" />
              </ItemGroup>
              <ItemGroup Condition=" '$(framework)' == 'net11.0' OR '$(framework)' == '' ">
                <PackageVersion Include="Microsoft.Extensions.Http" Version="11.0.2" />
              </ItemGroup>
              <ItemGroup Condition=" '$(framework)' == 'net10.0' ">
                <PackageVersion Include="Microsoft.Extensions.Http" Version="10.0.5" />
              </ItemGroup>
            </Project>
            """);
        Write(Path.Combine(project, ".github", "dependency-holds.md"), """
            # Held versions

            | Package | Skip | In | Why |
            |---|---|---|---|
            | Aspire.* | 17.0.0 | | Aspire 17.0.0 can't start the web app. |
            | `Microsoft.Extensions.*` | 11.0.3 | net10.0 | A .NET 10 project fails with CS0757 on 11.0.3. |
            | Polly | 8.6.1 | src | Broke the retries. |
            """);
        var registries = new Dictionary<string, string>
        {
            ["https://api.nuget.org/v3-flatcontainer/aspire.hosting/index.json"] = """{"versions":["13.6.0","13.6.5","17.0.0"]}""",
            ["https://api.nuget.org/v3-flatcontainer/polly/index.json"] = """{"versions":["8.6.1","8.6.2"]}""",
            ["https://api.nuget.org/v3-flatcontainer/microsoft.extensions.http/index.json"] = """{"versions":["10.0.5","11.0.2","11.0.3"]}"""
        };
        host.Services.Http = new Registries(registries);

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        var output = host.FlatOutput;
        StringAssert.Contains(output, "Aspire.Hosting 13.6.0 13.6.5", "Only 17.0.0 is skipped, so the newest before it.");
        StringAssert.Contains(output, "Held back");
        StringAssert.Contains(output, "Aspire.Hosting 13.6.0 17.0.0 17.0.0 Aspire 17.0.0 can't start the web app.");
        StringAssert.Contains(output, "Microsoft.Extensions.Http 10.0.5 11.0.2", "The .NET 10 group skips 11.0.3.");
        StringAssert.Contains(output, "Microsoft.Extensions.Http 11.0.2 11.0.3", "The .NET 11 group takes it.");
        StringAssert.Contains(output, "Polly is past 8.6.1, so its row can go: .github/dependency-holds.md:7");

        registries["https://api.nuget.org/v3-flatcontainer/aspire.hosting/index.json"] = """{"versions":["13.6.0","13.6.5","17.0.0","17.0.1"]}""";

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Aspire.Hosting 13.6.0 17.0.1", "A version newer than the skipped one is tried again.");
    }

    [TestMethod]
    public async Task Outdated_Should_MarkAMoveOffAVulnerablePinAsASecurityFix()
    {
        using var host = new TestHost();
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        Write(Path.Combine(project, "Contoso.slnx"), "<Solution />");
        Write(Path.Combine(project, "src", "Directory.Packages.props"), """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Polly" Version="8.6.1" />
              </ItemGroup>
            </Project>
            """);
        host.Services.Http = new Registries(new Dictionary<string, string>
        {
            ["https://api.nuget.org/v3-flatcontainer/polly/index.json"] = """{"versions":["8.6.1","8.6.2","8.7.0"]}""",
            [NuGetAudit.IndexUrl] = """[{"@name":"base","@id":"https://api.nuget.org/v3-vulnerabilities/base.json"}]""",
            ["https://api.nuget.org/v3-vulnerabilities/base.json"] = """{"polly":[{"url":"https://github.com/advisories/GHSA-polly","severity":2,"versions":"[8.6.0, 8.6.2)"}]}"""
        });

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        var output = host.FlatOutput;
        StringAssert.Contains(output, "Polly 8.6.1 8.7.0 security fix", "8.7.0 is safe, but the pin it leaves is vulnerable.");
        StringAssert.Contains(output, "https://github.com/advisories/GHSA-polly");
    }

    [TestMethod]
    public async Task Outdated_Should_NeverMoveAPinNoAdvisoryCoversOntoAVulnerableVersion_NorCallItsMoveASecurityFix()
    {
        using var host = new TestHost();
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        Write(Path.Combine(project, "Contoso.slnx"), "<Solution />");
        Write(Path.Combine(project, "src", "Directory.Packages.props"), """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Microsoft.Bcl.Cryptography" Version="10.0.16" />
                <PackageVersion Include="Polly" Version="8.6.0" />
                <PackageVersion Include="Serilog" Version="4.0.0" />
              </ItemGroup>
            </Project>
            """);
        var now = DateTimeOffset.UtcNow;
        string Ago(int days) => now.AddDays(-days).ToString("O", CultureInfo.InvariantCulture);
        string Day(int days) => now.AddDays(-days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        host.Services.Http = new Registries(new Dictionary<string, string>
        {
            ["https://api.nuget.org/v3-flatcontainer/microsoft.bcl.cryptography/index.json"] = """{"versions":["10.0.15","10.0.16","11.0.0","11.0.1"]}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/microsoft.bcl.cryptography/11.0.1.json"] = $$"""{"listed":true,"published":"{{Ago(2)}}"}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/microsoft.bcl.cryptography/11.0.0.json"] = $$"""{"listed":true,"published":"{{Ago(30)}}"}""",
            ["https://api.nuget.org/v3-flatcontainer/polly/index.json"] = """{"versions":["8.6.0","8.6.1","8.6.2","8.7.0"]}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/polly/8.7.0.json"] = $$"""{"listed":true,"published":"{{Ago(2)}}"}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/polly/8.6.2.json"] = $$"""{"listed":true,"published":"{{Ago(20)}}"}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/polly/8.6.1.json"] = $$"""{"listed":true,"published":"{{Ago(30)}}"}""",
            ["https://api.nuget.org/v3-flatcontainer/serilog/index.json"] = """{"versions":["4.0.0","4.0.1"]}""",
            [NuGetAudit.IndexUrl] = """[{"@name":"base","@id":"https://api.nuget.org/v3-vulnerabilities/base.json"}]""",
            ["https://api.nuget.org/v3-vulnerabilities/base.json"] = """
                {
                  "microsoft.bcl.cryptography":[{"url":"https://github.com/advisories/GHSA-jhxf-6qff-p2jg","severity":2,"versions":"[10.0.0, 10.0.15]"},{"url":"https://github.com/advisories/GHSA-jhxf-6qff-p2jg","severity":2,"versions":"[11.0.0]"}],
                  "polly":[{"url":"https://github.com/advisories/GHSA-polly","severity":2,"versions":"[8.6.2]"}],
                  "serilog":[{"url":"https://github.com/advisories/GHSA-serilog","severity":2,"versions":"[4.0.1]"}]
                }
                """
        });

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        var output = host.FlatOutput;
        Assert.IsFalse(output.Contains("security fix", StringComparison.Ordinal), "No pin is on a vulnerable version.");
        StringAssert.Contains(output, $"Microsoft.Bcl.Cryptography 10.0.16 11.0.1 {Day(2)} {Day(-5)}", "11.0.0 is vulnerable and 11.0.1 isn't a week old, so 10.0.16 stays.");
        StringAssert.Contains(output, "Polly 8.6.0 8.6.1 src/", "8.6.2 is vulnerable and 8.7.0 isn't a week old, so the newest safe version that is.");
        Assert.IsFalse(output.Contains("Serilog", StringComparison.Ordinal), "4.0.1 is vulnerable and nothing newer is out.");
    }

    [TestMethod]
    public async Task Outdated_Should_OfferAVersionOnceItIsAWeekOld_ButNotWaitForBitPlatformOrASecurityFix()
    {
        using var host = new TestHost();
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        Write(Path.Combine(project, "Contoso.slnx"), "<Solution />");
        Write(Path.Combine(project, "src", "Directory.Packages.props"), """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Polly" Version="8.6.2" />
                <PackageVersion Include="Serilog" Version="4.0.0" />
                <PackageVersion Include="Humanizer" Version="2.14.1" />
                <PackageVersion Include="Bit.Butil" Version="11.0.0" />
                <PackageVersion Include="Dapper" Version="2.1.35" />
              </ItemGroup>
            </Project>
            """);
        Write(Path.Combine(project, "src", "Client", "package.json"), """
            {
              "devDependencies": {
                "typescript": "5.9.3"
              }
            }
            """);
        Write(Path.Combine(project, "global.json"), """
            {
              "sdk": {
                "version": "10.0.100"
              }
            }
            """);
        Write(Path.Combine(project, ".github", "workflows", "ci.yml"), """
            jobs:
              build:
                steps:
                  - uses: actions/checkout@08eba0b27e820071cde6df949e0beb9ba4906955 # v5.0.0
                  - uses: actions/setup-node@v5
            """);
        host.BitFabric.Online = true;
        host.BitFabric.Versions = ["11.1.0", "11.0.0"];
        var now = DateTimeOffset.UtcNow;
        string Ago(int days) => now.AddDays(-days).ToString("O", CultureInfo.InvariantCulture);
        string Day(int days) => now.AddDays(-days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        host.Services.Http = new Registries(new Dictionary<string, string>
        {
            ["https://api.nuget.org/v3-flatcontainer/polly/index.json"] = """{"versions":["8.6.2","8.7.0","8.8.0","8.8.1"]}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/polly/8.8.1.json"] = """{"listed":false,"published":"1900-01-01T00:00:00+00:00"}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/polly/8.8.0.json"] = $$"""{"listed":true,"published":"{{Ago(2)}}"}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/polly/8.7.0.json"] = $$"""{"listed":true,"published":"{{Ago(20)}}"}""",
            ["https://api.nuget.org/v3-flatcontainer/serilog/index.json"] = """{"versions":["4.0.0","4.0.1"]}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/serilog/4.0.1.json"] = $$"""{"listed":true,"published":"{{Ago(1)}}"}""",
            ["https://api.nuget.org/v3-flatcontainer/humanizer/index.json"] = """{"versions":["2.14.1","3.0.1"]}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/humanizer/3.0.1.json"] = $$"""{"listed":true,"published":"{{Ago(3)}}"}""",
            ["https://api.nuget.org/v3-flatcontainer/bit.butil/index.json"] = """{"versions":["11.0.0","11.1.0"]}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/bit.butil/11.1.0.json"] = $$"""{"listed":true,"published":"{{Ago(1)}}"}""",
            [NuGetAudit.IndexUrl] = """[{"@name":"base","@id":"https://api.nuget.org/v3-vulnerabilities/base.json"}]""",
            ["https://api.nuget.org/v3-vulnerabilities/base.json"] = """{"serilog":[{"url":"https://github.com/advisories/GHSA-serilog","severity":2,"versions":"[4.0.0, 4.0.1)"}]}""",
            ["https://registry.npmjs.org/typescript"] = $$$"""{"versions":{"5.9.3":{},"6.0.1":{},"6.0.2":{}},"time":{"created":"{{{Ago(900)}}}","5.9.3":"{{{Ago(90)}}}","6.0.1":"{{{Ago(10)}}}","6.0.2":"{{{Ago(1)}}}"}}""",
            ["https://api.github.com/repos/actions/checkout/releases?per_page=100"] = $$"""[{"tag_name":"v6.0.1","draft":false,"published_at":"{{Ago(1)}}"},{"tag_name":"v6.0.0","draft":false,"published_at":"{{Ago(30)}}"},{"tag_name":"v5.0.0","draft":false,"published_at":"{{Ago(200)}}"}]""",
            ["https://api.nuget.org/v3-flatcontainer/dapper/index.json"] = """{"versions":["2.1.35","2.1.66"]}""",
            ["https://api.nuget.org/v3/registration5-gz-semver2/dapper/2.1.66.json"] = Registries.Unavailable,
            ["https://api.github.com/repos/actions/setup-node/releases?per_page=100"] = $$"""[{"tag_name":"v5.2.0","draft":false,"published_at":"{{Ago(1)}}"},{"tag_name":"v5.1.0","draft":false,"published_at":"{{Ago(20)}}"}]""",
            ["https://builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json"] = $$"""{"releases-index":[{"channel-version":"10.0","latest-sdk":"10.0.203","latest-release-date":"{{Day(1)}}","security":true}]}"""
        });

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        var output = host.FlatOutput;
        StringAssert.Contains(output, "Polly 8.6.2 8.7.0 src/", "8.8.0 is two days old and 8.8.1 is unlisted, so the newest a week old.");
        StringAssert.Contains(output, $"Polly 8.6.2 8.8.0 {Day(2)} {Day(-5)}");
        StringAssert.Contains(output, "typescript 5.9.3 6.0.1 src/");
        StringAssert.Contains(output, $"typescript 5.9.3 6.0.2 {Day(1)}");
        StringAssert.Contains(output, "actions/checkout v5.0.0 v6.0.0 .github/");
        StringAssert.Contains(output, $"Humanizer 2.14.1 3.0.1 {Day(3)}", "No version of it is a week old yet, so it only shows as too new.");
        Assert.IsFalse(output.Contains("Humanizer 2.14.1 3.0.1 src/", StringComparison.Ordinal));
        StringAssert.Contains(output, "Serilog 4.0.0 4.0.1 security fix", "A move off a vulnerable version doesn't wait.");
        StringAssert.Contains(output, "dotnet-sdk 10.0.100 10.0.203", "A security release of the SDK doesn't wait.");
        StringAssert.Contains(output, "Bit.Butil 11.0.0 11.1.0 src/", "bit platform's own packages don't wait.");
        Assert.IsFalse(output.Contains("8.8.1", StringComparison.Ordinal), "An unlisted version is never offered.");
        Assert.IsFalse(output.Contains("actions/setup-node", StringComparison.Ordinal), "v5 already takes v5.1.0 and v5.2.0, however new.");
        Assert.IsFalse(output.Contains("Dapper", StringComparison.Ordinal), "A version whose date nuget.org failed to give isn't taken for an old one.");
    }

    [TestMethod]
    public async Task Outdated_Should_MoveThePackagesBitBoilerplateBroughtNoHigherThanItsCaps_AndAVulnerableOnePastThem()
    {
        using var host = new TestHost();
        var project = CreateTemplateProject(host, "11.3.0", "net10.0");
        host.BitFabric.Online = true;
        host.BitFabric.Versions = ["11.4.0", "11.3.0"];
        host.BitFabric.Caps["11.3.0"] = """
            {
              "version": "11.3.0",
              "frameworks": {
                "net10.0": { "Microsoft.Maui.Controls": "10.0.90", "Bit.BlazorUI": "11.3.0", "System.Text.Json": "10.0.1", "Microsoft.EntityFrameworkCore.Sqlite": "10.0.17" },
                "net11.0": { "Microsoft.Maui.Controls": "11.0.20", "Bit.BlazorUI": "11.3.0", "System.Text.Json": "11.0.1", "Microsoft.EntityFrameworkCore.Sqlite": "11.0.2" }
              }
            }
            """;
        host.Services.Http = new Registries(new Dictionary<string, string>
        {
            ["https://api.nuget.org/v3-flatcontainer/microsoft.maui.controls/index.json"] = """{"versions":["10.0.80","10.0.90","10.0.100","11.0.20"]}""",
            ["https://api.nuget.org/v3-flatcontainer/microsoft.entityframeworkcore.sqlite/index.json"] = """{"versions":["10.0.12","10.0.17","11.0.2"]}""",
            ["https://api.nuget.org/v3-flatcontainer/bit.blazorui/index.json"] = """{"versions":["11.3.0","11.4.0"]}""",
            ["https://api.nuget.org/v3-flatcontainer/system.text.json/index.json"] = """{"versions":["10.0.1","10.0.2","10.0.3","11.0.1"]}""",
            ["https://api.nuget.org/v3-flatcontainer/humanizer/index.json"] = """{"versions":["2.14.1","3.0.1"]}""",
            ["https://api.nuget.org/v3-flatcontainer/acme.data/index.json"] = """{"versions":["10.0.2","10.0.4","11.0.0"]}""",
            ["https://api.nuget.org/v3-flatcontainer/acme.data/11.0.0/acme.data.nuspec"] = """<package><metadata><dependencies><group targetFramework="net11.0" /></dependencies></metadata></package>""",
            [NuGetAudit.IndexUrl] = """[{"@name":"base","@id":"https://api.nuget.org/v3-vulnerabilities/base.json"}]""",
            ["https://api.nuget.org/v3-vulnerabilities/base.json"] = """{"system.text.json":[{"url":"https://github.com/advisories/GHSA-test","severity":2,"versions":"[10.0.0, 10.0.3)"}]}"""
        });

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        var output = host.FlatOutput;
        StringAssert.Contains(output, "Microsoft.Maui.Controls 10.0.80 10.0.90", "No higher than what bit Boilerplate 11.3.0 ran with on .NET 10, not NuGet's 10.0.100.");
        StringAssert.Contains(output, "Microsoft.EntityFrameworkCore.Sqlite 10.0.12 10.0.17");
        StringAssert.Contains(output, "System.Text.Json 10.0.1 10.0.3 security fix", "10.0.1 and 10.0.2 are vulnerable, so the nearest that isn't, past the cap.");
        StringAssert.Contains(output, "https://github.com/advisories/GHSA-test");
        StringAssert.Contains(output, "Humanizer 2.14.1 3.0.1", "A package the project added itself moves to the newest stable, whatever its major.");
        StringAssert.Contains(output, "Acme.Data 10.0.2 10.0.4", "11.0.0 is for .NET 11 only, so a .NET 10 project passes over it.");
        StringAssert.Contains(output, "The packages bit Boilerplate 11.3.0 brought move no higher than the versions it ran with on net10.0");
        Assert.IsFalse(output.Contains("Bit.BlazorUI 11.3.0", StringComparison.Ordinal), "bit platform's packages bit Boilerplate brought move with bit Boilerplate itself.");

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check", "--newest"), host.Output);

        output = host.FlatOutput;
        StringAssert.Contains(output, "Microsoft.Maui.Controls 10.0.80 11.0.20", "--newest moves them past the caps, as bit platform's own repositories do.");
        StringAssert.Contains(output, "Bit.BlazorUI 11.3.0 11.4.0");

        host.BitFabric.Caps.Clear();
        var before = host.FlatOutput.Length;

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        output = host.FlatOutput[before..];
        StringAssert.Contains(output, "bit Fabric keeps no package versions for bit Boilerplate 11.3.0, so no NuGet package was checked.");
        Assert.IsFalse(output.Contains("Humanizer 2.14.1", StringComparison.Ordinal), "Nothing tells the project's own packages from bit Boilerplate's without them.");

        host.BitFabric.Online = false;

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Couldn't reach bit Fabric, which says how far the packages bit Boilerplate 11.3.0 brought may move, so no NuGet package was checked.");
    }

    [TestMethod]
    public void NuGetAudit_Should_ReadNuGetsVersionRanges()
    {
        Assert.IsTrue(NuGetAudit.InRange("(, 5.8.4)", "5.8.3"));
        Assert.IsFalse(NuGetAudit.InRange("(, 5.8.4)", "5.8.4"));
        Assert.IsTrue(NuGetAudit.InRange("[1.0.0, 1.2.3)", "1.0.0"));
        Assert.IsFalse(NuGetAudit.InRange("(1.0.0, 1.2.3]", "1.0.0"));
        Assert.IsTrue(NuGetAudit.InRange("(1.0.0, 1.2.3]", "1.2.3"));
        Assert.IsTrue(NuGetAudit.InRange("[2.0.0]", "2.0.0"));
        Assert.IsFalse(NuGetAudit.InRange("[2.0.0]", "2.0.1"));
        Assert.IsTrue(NuGetAudit.InRange("3.0.0", "3.1.0"), "A bare version is a minimum.");
        Assert.IsFalse(NuGetAudit.InRange("[10.0.0, 10.0.3)", "10.0.3"));
    }

    [TestMethod]
    public void Supports_Should_ReadTheDotNetVersionsANuspecGroupsBy()
    {
        Assert.IsFalse(Outdated.Supports("""<group targetFramework="net11.0" />""", "net10.0"));
        Assert.IsTrue(Outdated.Supports("""<group targetFramework="net8.0" /><group targetFramework="net11.0" />""", "net10.0"));
        Assert.IsTrue(Outdated.Supports("""<group targetFramework=".NETStandard2.0" /><group targetFramework="net11.0" />""", "net10.0"));
        Assert.IsTrue(Outdated.Supports("""<group targetFramework=".NETCoreApp10.0" />""", "net10.0"));
        Assert.IsFalse(Outdated.Supports("""<group targetFramework="net11.0-android36.0" />""", "net10.0"));
        Assert.IsNull(Outdated.Supports("""<dependencies />""", "net10.0"), "A package without groups can't be told about.");
        Assert.IsNull(Outdated.Supports("""<group targetFramework=".NETFramework4.7.2" />""", "net10.0"));
    }

    [TestMethod]
    public async Task Outdated_Should_MoveAPrereleasePinToAStableOnceOneIsOut_AndCheckBitPlatformOnlyAgainstBitFabric()
    {
        using var host = new TestHost();
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        Write(Path.Combine(project, "Contoso.slnx"), "<Solution />");
        Write(Path.Combine(project, "src", "Directory.Packages.props"), """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Humanizer" Version="3.0.0-beta.54" />
                <PackageVersion Include="Polly" Version="8.0.0-alpha.1" />
                <PackageVersion Include="Bit.Butil" Version="10.0.0-pre-15" />
              </ItemGroup>
            </Project>
            """);
        host.Services.Http = new Registries(new Dictionary<string, string>
        {
            ["https://api.nuget.org/v3-flatcontainer/humanizer/index.json"] = """{"versions":["2.14.1","3.0.0-beta.54","3.0.1","3.1.0-beta.2"]}""",
            ["https://api.nuget.org/v3-flatcontainer/polly/index.json"] = """{"versions":["7.2.4","8.0.0-alpha.1","8.0.0-alpha.2"]}""",
            ["https://api.nuget.org/v3-flatcontainer/bit.butil/index.json"] = """{"versions":["10.0.0-pre-15","10.0.0-pre-16","10.0.0-pre-17"]}"""
        });

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        var output = host.FlatOutput;
        StringAssert.Contains(output, "Humanizer 3.0.0-beta.54 3.0.1", "A stable newer than the prerelease is out, so the pin moves to it.");
        StringAssert.Contains(output, "Polly 8.0.0-alpha.1 8.0.0-alpha.2", "No newer stable yet, so the newest prerelease.");
        StringAssert.Contains(output, "Couldn't reach bit Fabric, which lists bit platform's versions, so the Bit.* packages weren't checked.");
        Assert.IsFalse(output.Contains("Bit.Butil 10.0.0-pre-15", StringComparison.Ordinal), "Without bit Fabric's list, NuGet's newest isn't offered.");

        host.BitFabric.Online = true;
        host.BitFabric.Versions = ["10.0.0", "10.0.0-pre-16", "10.0.0-pre-15"];

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        output = host.FlatOutput;
        StringAssert.Contains(output, "Bit.Butil 10.0.0-pre-15 10.0.0-pre-16", "10.0.0-pre-17 is left out of bit Fabric's list, and 10.0.0 isn't on NuGet yet.");
    }

    [TestMethod]
    public void VersionOrder_Should_ReadVersionsAsPeopleDo()
    {
        Assert.IsLessThan(0, VersionOrder.Compare("11.0.0-pre-3", "11.0.0-pre-25"));
        Assert.IsLessThan(0, VersionOrder.Compare("11.0.0-pre-25", "11.0.0"));
        Assert.IsLessThan(0, VersionOrder.Compare("1.9.0", "1.10.0"));
        Assert.AreEqual(0, VersionOrder.Compare("v5.0.0", "5.0.0"));
        Assert.IsTrue(VersionOrder.Covers("v5", "v5.2.1"));
        Assert.IsFalse(VersionOrder.Covers("v5", "v6.0.0"));
        Assert.IsFalse(VersionOrder.Covers("5.0.0", "5.0.1"));
    }

    private static string CreateProject(TestHost host)
    {
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Contoso")).FullName;
        Write(Path.Combine(project, "Contoso.slnx"), "<Solution />");
        Write(Path.Combine(project, "src", "Directory.Packages.props"), """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Bit.BlazorUI" Version="11.0.0-pre-3" />
                <PackageVersion Include="Contoso.Shared" Version="$(Version)" />
              </ItemGroup>
            </Project>
            """);
        Write(Path.Combine(project, "src", "Contoso.Server.Api", "Contoso.Server.Api.csproj"), """<Project Sdk="Microsoft.NET.Sdk.Web"><ItemGroup><PackageReference Include="Humanizer" Version="2.14.1" /></ItemGroup></Project>""");
        Write(Path.Combine(project, "src", "Contoso.Tests", "Contoso.Tests.csproj"), """<Project Sdk="MSTest.Sdk/4.0.0" />""");
        Write(Path.Combine(project, "src", "Client", "package.json"), """
            {
              "devDependencies": {
                "typescript": "^5.9.3",
                "local-tool": "file:../tools"
              }
            }
            """);
        Write(Path.Combine(project, "src", "Client", "node_modules", "esbuild", "package.json"), """{ "dependencies": { "old": "1.0.0" } }""");
        Write(Path.Combine(project, "global.json"), """
            {
              "sdk": {
                "version": "10.0.100",
                "rollForward": "latestFeature"
              }
            }
            """);
        Write(Path.Combine(project, ".config", "dotnet-tools.json"), """
            {
              "version": 1,
              "tools": {
                "dotnet-ef": {
                  "version": "10.0.1",
                  "commands": ["dotnet-ef"]
                }
              }
            }
            """);
        Write(Path.Combine(project, ".github", "workflows", "ci.yml"), """
            jobs:
              build:
                runs-on: ubuntu-24.04
                steps:
                  - uses: actions/checkout@08eba0b27e820071cde6df949e0beb9ba4906955 # v5.0.0
                  - uses: ./.github/actions/local
            """);
        return project;
    }

    /// <summary>A project bit Boilerplate made: its bit.json says which version and .NET version, and it pins a few packages.</summary>
    private static string CreateTemplateProject(TestHost host, string version, string framework)
    {
        var project = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName;
        Write(Path.Combine(project, "Shop.slnx"), "<Solution />");
        Write(Path.Combine(project, "bit.json"), $$"""{ "template": "bit-bp", "version": "{{version}}", "name": "Shop", "options": { "framework": "{{framework}}", "database": "Sqlite" } }""");
        Write(Path.Combine(project, "src", "Directory.Packages.props"), """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Microsoft.Maui.Controls" Version="10.0.80" />
                <PackageVersion Include="Microsoft.EntityFrameworkCore.Sqlite" Version="10.0.12" />
                <PackageVersion Include="Bit.BlazorUI" Version="11.3.0" />
                <PackageVersion Include="System.Text.Json" Version="10.0.1" />
                <PackageVersion Include="Humanizer" Version="2.14.1" />
                <PackageVersion Include="Acme.Data" Version="10.0.2" />
              </ItemGroup>
            </Project>
            """);
        return project;
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static async Task GitAsync(string folder, params string[] arguments)
    {
        using var host = new TestHost(variables: GitIdentity.RealPath());
        var result = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder });
        Assert.IsTrue(result.Succeeded, $"git {string.Join(' ', arguments)}: {result.Output}");
    }

    private sealed class Registries(IReadOnlyDictionary<string, string> answers) : HttpMessageHandler
    {
        /// <summary>An answer that makes the registry fail with 503.</summary>
        public const string Unavailable = "<503>";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answers.TryGetValue(request.RequestUri!.ToString(), out var json)
                ? json is Unavailable ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
