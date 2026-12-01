using System.Net;
using Bit.Cli.Projects;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class OutdatedTests
{
    [TestMethod]
    public void ReadPins_Should_FindEveryKindOfPinWithItsFileAndLine()
    {
        using var host = new TestHost();
        var project = CreateProject(host);

        var pins = new Outdated(host.Services, project).ReadPins();

        Assert.Contains(new Pin(PinKind.NuGet, "Bit.BlazorUI", "11.0.0-pre-3", Path.Combine(project, "src", "Directory.Packages.props"), 3), pins);
        Assert.Contains(new Pin(PinKind.NuGet, "Humanizer", "2.14.1", Path.Combine(project, "src", "Contoso.Server.Api", "Contoso.Server.Api.csproj"), 1), pins);
        Assert.Contains(new Pin(PinKind.NuGet, "Aspire.AppHost.Sdk", "13.6.0", Path.Combine(project, "src", "Contoso.AppHost", "Contoso.AppHost.csproj"), 1), pins);
        Assert.Contains(new Pin(PinKind.Npm, "typescript", "5.9.3", Path.Combine(project, "src", "Client", "package.json"), 3), pins);
        Assert.Contains(new Pin(PinKind.Sdk, "dotnet-sdk", "10.0.100", Path.Combine(project, "global.json"), 3), pins);
        Assert.Contains(new Pin(PinKind.NuGet, "dotnet-ef", "10.0.1", Path.Combine(project, ".config", "dotnet-tools.json"), 5), pins);
        Assert.Contains(new Pin(PinKind.Action, "actions/checkout", "v5.0.0", Path.Combine(project, ".github", "workflows", "ci.yml"), 5), pins);
        Assert.IsFalse(pins.Any(p => p.Name is "Contoso.Shared"), "A version from an MSBuild property isn't a pin.");
        Assert.IsFalse(pins.Any(p => p.Name is "local-tool"), "A file: dependency isn't a pin.");
    }

    [TestMethod]
    public async Task Outdated_Should_ListThePinsWithANewerVersionAndExitThreeWithCheck()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        host.BitFabric.Online = true;
        host.BitFabric.Versions = ["11.0.0-pre-25", "11.0.0-pre-26"];
        host.Services.Http = new Registries(new Dictionary<string, string>
        {
            ["https://api.nuget.org/v3-flatcontainer/bit.blazorui/index.json"] = """{"versions":["10.4.0","11.0.0-pre-3","11.0.0-pre-25","11.0.0-pre-26","11.0.0-pre-27"]}""",
            ["https://api.nuget.org/v3-flatcontainer/humanizer/index.json"] = """{"versions":["2.14.1","3.0.0-beta.54"]}""",
            ["https://api.nuget.org/v3-flatcontainer/aspire.apphost.sdk/index.json"] = """{"versions":["13.6.0","13.6.5"]}""",
            ["https://api.nuget.org/v3-flatcontainer/dotnet-ef/index.json"] = """{"versions":["10.0.1"]}""",
            ["https://registry.npmjs.org/typescript"] = """{"versions":{"5.9.3":{},"6.0.2":{}}}""",
            ["https://api.github.com/repos/actions/checkout/releases?per_page=100"] = """[{"tag_name":"v5.0.0","draft":false},{"tag_name":"v6.0.1","draft":false}]""",
            ["https://builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json"] = """{"releases-index":[{"channel-version":"11.0","latest-sdk":"11.0.100"},{"channel-version":"10.0","latest-sdk":"10.0.203"}]}"""
        });

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        var output = host.FlatOutput;
        StringAssert.Contains(output, "Bit.BlazorUI 11.0.0-pre-3 11.0.0-pre-26", "bit platform's packages take the newest bit Fabric lists, not 11.0.0-pre-27, which it leaves out.");
        StringAssert.Contains(output, "Aspire.AppHost.Sdk 13.6.0 13.6.5");
        StringAssert.Contains(output, "typescript 5.9.3 6.0.2");
        StringAssert.Contains(output, "actions/checkout v5.0.0 v6.0.1");
        StringAssert.Contains(output, "dotnet-sdk 10.0.100 10.0.203", "The SDK stays on its own .NET version.");
        Assert.IsFalse(output.Contains("Humanizer", StringComparison.Ordinal), "A stable pin doesn't compare with prereleases.");
        Assert.IsFalse(output.Contains("dotnet-ef", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task Outdated_Should_ShowAHeldPinAsHeldWithWhyAndLeaveItOutOfCheck()
    {
        using var host = new TestHost();
        var project = CreateProject(host);
        Write(Path.Combine(project, ".github", "dependency-holds.md"), """
            # Held versions

            | Package | Held at | In | Why |
            |---|---|---|---|
            | `Bit.BlazorUI` | 11.0.0-pre-3 | | Waits for the next prerelease of the template. |
            | Aspire.* | 13 | | Aspire 17 can't start the web app. |
            | typescript | 5 | src/Client | The build's esbuild pins TypeScript 5. |
            | Humanizer | 2 | src/Elsewhere | Not this project's. |
            | actions/* | v5 | | Runners still on the old image. |
            | dotnet-sdk | 10.0.100 | | The workload set isn't out. |
            """);
        host.BitFabric.Online = true;
        host.BitFabric.Versions = ["11.0.0-pre-26"];
        host.Services.Http = new Registries(new Dictionary<string, string>
        {
            ["https://api.nuget.org/v3-flatcontainer/bit.blazorui/index.json"] = """{"versions":["11.0.0-pre-3","11.0.0-pre-26"]}""",
            ["https://api.nuget.org/v3-flatcontainer/humanizer/index.json"] = """{"versions":["2.14.1","3.0.1"]}""",
            ["https://api.nuget.org/v3-flatcontainer/aspire.apphost.sdk/index.json"] = """{"versions":["13.6.0","13.6.5","17.0.0"]}""",
            ["https://registry.npmjs.org/typescript"] = """{"versions":{"5.9.3":{},"6.0.2":{}}}""",
            ["https://api.github.com/repos/actions/checkout/releases?per_page=100"] = """[{"tag_name":"v5.0.0","draft":false},{"tag_name":"v6.0.1","draft":false}]""",
            ["https://builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json"] = """{"releases-index":[{"channel-version":"10.0","latest-sdk":"10.0.203"}]}"""
        });

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        var output = host.FlatOutput;
        StringAssert.Contains(output, "Aspire.AppHost.Sdk 13.6.0 13.6.5", "A hold at a major still takes that major's newer releases.");
        StringAssert.Contains(output, "Humanizer 2.14.1 3.0.1", "A hold on another folder doesn't hold this one.");
        StringAssert.Contains(output, "Held back");
        StringAssert.Contains(output, "Bit.BlazorUI 11.0.0-pre-3 11.0.0-pre-3 11.0.0-pre-26 Waits for the next prerelease of the template.");
        StringAssert.Contains(output, "Aspire.AppHost.Sdk 13.6.0 13 17.0.0 Aspire 17 can't start the web app.");
        StringAssert.Contains(output, "typescript 5.9.3 5 6.0.2");
        StringAssert.Contains(output, "actions/checkout v5.0.0 v5 v6.0.1");
        StringAssert.Contains(output, "dotnet-sdk 10.0.100 10.0.100 10.0.203");

        File.WriteAllText(Path.Combine(project, ".github", "dependency-holds.md"), File.ReadAllText(Path.Combine(project, ".github", "dependency-holds.md")).Replace("src/Elsewhere", "", StringComparison.Ordinal).Replace("| 13 |", "| 13.6.0 |", StringComparison.Ordinal));

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);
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
                <PackageVersion Include="Bit.Butil" Version="11.0.0-pre-25" />
              </ItemGroup>
            </Project>
            """);
        host.Services.Http = new Registries(new Dictionary<string, string>
        {
            ["https://api.nuget.org/v3-flatcontainer/humanizer/index.json"] = """{"versions":["2.14.1","3.0.0-beta.54","3.0.1","3.1.0-beta.2"]}""",
            ["https://api.nuget.org/v3-flatcontainer/polly/index.json"] = """{"versions":["7.2.4","8.0.0-alpha.1","8.0.0-alpha.2"]}""",
            ["https://api.nuget.org/v3-flatcontainer/bit.butil/index.json"] = """{"versions":["11.0.0-pre-25","11.0.0-pre-26","11.0.0-pre-27"]}"""
        });

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        var output = host.FlatOutput;
        StringAssert.Contains(output, "Humanizer 3.0.0-beta.54 3.0.1", "A stable newer than the prerelease is out, so the pin moves to it.");
        StringAssert.Contains(output, "Polly 8.0.0-alpha.1 8.0.0-alpha.2", "No newer stable yet, so the newest prerelease.");
        StringAssert.Contains(output, "Couldn't reach bit Fabric, which lists bit platform's versions, so the Bit.* packages weren't checked.");
        Assert.IsFalse(output.Contains("Bit.Butil 11.0.0-pre-25", StringComparison.Ordinal), "Without bit Fabric's list, NuGet's newest isn't offered.");

        host.BitFabric.Online = true;
        host.BitFabric.Versions = ["11.0.0", "11.0.0-pre-26", "11.0.0-pre-25"];

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("outdated", "--project", project, "--check"), host.Output);

        output = host.FlatOutput;
        StringAssert.Contains(output, "Bit.Butil 11.0.0-pre-25 11.0.0-pre-26", "11.0.0-pre-27 is left out of bit Fabric's list, and 11.0.0 isn't on NuGet yet.");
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
        Assert.IsTrue(VersionOrder.Within("13.6.5", "13"));
        Assert.IsFalse(VersionOrder.Within("17.0.0", "13"));
        Assert.IsTrue(VersionOrder.Within("10.1.2", "10.1"));
        Assert.IsFalse(VersionOrder.Within("10.2.0", "10.1"));
        Assert.IsFalse(VersionOrder.Within("125.1.2", "125.1.1"));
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
        Write(Path.Combine(project, "src", "Contoso.AppHost", "Contoso.AppHost.csproj"), """<Project Sdk="Aspire.AppHost.Sdk/13.6.0" />""");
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

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private sealed class Registries(IReadOnlyDictionary<string, string> answers) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answers.TryGetValue(request.RequestUri!.ToString(), out var json)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
