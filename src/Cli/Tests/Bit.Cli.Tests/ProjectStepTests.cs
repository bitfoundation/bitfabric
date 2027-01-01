using System.Buffers.Text;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Templates;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class ProjectStepTests
{
    [TestMethod]
    public void TheDevelopmentCertificate_Should_BeUniqueLoadableAndMarked()
    {
        using var host = new TestHost();
        var first = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "a")).FullName;
        var second = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "b")).FullName;

        ProjectSteps.WriteDevelopmentCertificate(first);
        ProjectSteps.WriteDevelopmentCertificate(second);

        using var certificate = X509Certificate2.CreateFromPemFile(Path.Combine(first, "AppCertificate.crt"), Path.Combine(first, "AppCertificate.key"));
        using var other = X509Certificate2.CreateFromPemFile(Path.Combine(second, "AppCertificate.crt"), Path.Combine(second, "AppCertificate.key"));

        Assert.IsTrue(certificate.HasPrivateKey);
        StringAssert.Contains(certificate.Subject, "OU=Development", "The app refuses a certificate marked so outside Development.");
        Assert.AreNotEqual(certificate.Thumbprint, other.Thumbprint);
    }

    [TestMethod]
    public void TheTemplatesSampleVapidKeys_Should_GiveWayToOnePairOfTheProjectsOwn()
    {
        using var host = new TestHost();
        var project = Path.Combine(host.WorkingDirectory, "Shop");
        string[] files = [Path.Combine("src", "Client", "Boilerplate.Client.Web", "appsettings.Development.json"), Path.Combine("src", "Server", "Boilerplate.Server.Api", "appsettings.Development.json"), Path.Combine("src", "Server", "Boilerplate.Server.Web", "appsettings.Development.json")];

        foreach (var file in files)
        {
            var template = File.ReadAllText(Path.Combine(TemplateDirectory(), file));
            Assert.IsTrue(template.Contains(Keys.VapidKeys.Sample.PublicKey, StringComparison.Ordinal) || template.Contains(Keys.VapidKeys.Sample.PrivateKey, StringComparison.Ordinal), $"{file} no longer has a key of the sample pair VapidKeys.Sample names");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(project, file))!);
            File.WriteAllText(Path.Combine(project, file), template);
        }

        var serverApi = File.ReadAllText(Path.Combine(project, files[1]));
        StringAssert.Contains(serverApi, Keys.VapidKeys.Sample.PrivateKey);

        var built = Path.Combine(project, "src", "Server", "Boilerplate.Server.Api", "bin", "appsettings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(built)!);
        File.WriteAllText(built, serverApi);

        Assert.IsTrue(ProjectSteps.ReplaceSampleVapidKeys(project));

        var publicKey = Regex.Match(File.ReadAllText(Path.Combine(project, files[0])), @"""PublicKey"":\s*""(?<key>[^""]+)""").Groups["key"].Value;
        var privateKey = Regex.Match(File.ReadAllText(Path.Combine(project, files[1])), @"""PrivateKey"":\s*""(?<key>[^""]+)""").Groups["key"].Value;

        foreach (var file in files)
        {
            var text = File.ReadAllText(Path.Combine(project, file));
            Assert.IsFalse(text.Contains(Keys.VapidKeys.Sample.PublicKey, StringComparison.Ordinal) || text.Contains(Keys.VapidKeys.Sample.PrivateKey, StringComparison.Ordinal), file);
            Assert.AreEqual(File.ReadAllText(Path.Combine(TemplateDirectory(), file)).Replace(Keys.VapidKeys.Sample.PublicKey, publicKey, StringComparison.Ordinal).Replace(Keys.VapidKeys.Sample.PrivateKey, privateKey, StringComparison.Ordinal), text, $"{file} changed beyond its keys");
        }

        // The private key is the public key's own: P-256 derives the same point from it.
        using var key = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, D = Base64Url.DecodeFromChars(privateKey) });
        var derived = key.ExportParameters(includePrivateParameters: false);
        CollectionAssert.AreEqual(Base64Url.DecodeFromChars(publicKey), (byte[])[0x04, .. derived.Q.X!, .. derived.Q.Y!]);

        Assert.AreEqual(serverApi, File.ReadAllText(built), "a build output was touched");
        Assert.IsFalse(ProjectSteps.ReplaceSampleVapidKeys(project), "nothing is left to replace");
    }

    [TestMethod]
    public void MissingWorkloads_Should_BeReadFromTheSdksAnswer()
    {
        CollectionAssert.AreEqual(new[] { "wasm-tools" }, Workloads.ParseMissing(FakeWorkloads.Missing("wasm-tools", "wasm-tools"))!.ToArray());
        Assert.IsEmpty(Workloads.ParseMissing(FakeWorkloads.Missing())!);
        Assert.IsNull(Workloads.ParseMissing("""{ "TargetResults": { "_GetRequiredWorkloads": { "Result": "Failure", "Items": [] } } }"""), "a failed target is no answer");
        Assert.IsNull(Workloads.ParseMissing("MSBUILD : error MSB1009: Project file does not exist."));
    }

    [TestMethod]
    public async Task AWorkloadTheListShowsButTheSdkLacks_Should_BeInstalled()
    {
        using var host = new TestHost(HostOs.Windows);
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.On("dotnet", "workload list", 0, "Installed Workload Id\n---\nwasm-tools   10.0.116/10.0.100   VS 18.13.12503.80\n");
        host.Runner.LacksWorkloads("wasm-tools");

        var result = await new ProjectSteps(host.Services, project).WorkloadsAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        CollectionAssert.AreEqual(new[] { WebWorkloadCheck(project), "workload install wasm-tools" }, DotnetCommands(host).ToArray(), "The check asks the SDK the project builds with for the Release build's packs.");
    }

    [TestMethod]
    public async Task Git_Should_CreateMainOnlyWithTheFirstCommit()
    {
        if (await GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: RealPath());
        using var identity = new GitIdentity(host.Root);
        var project = CreateFakeProject(host, "Contoso");
        var steps = new ProjectSteps(new CliServices(host.Environment, host.Console, runner: new ProcessRunner(host.Environment, CliLog.None)), project);

        var result = await steps.GitAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail + result.FollowUp);
        Assert.IsTrue(project.GitReady);

        var runner = new ProcessRunner(host.Environment, CliLog.None);
        var branches = await runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["branch", "--format=%(refname:short)"], WorkingDirectory = project.Directory });
        var head = await runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["rev-parse", "--abbrev-ref", "HEAD"], WorkingDirectory = project.Directory });
        var log = await runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["log", "--format=%s"], WorkingDirectory = project.Directory });

        CollectionAssert.AreEquivalent(new[] { "main" }, branches.OutputLines.ToArray());
        Assert.AreEqual("main", head.Output.Trim());
        Assert.HasCount(1, log.OutputLines);
    }

    [TestMethod]
    public async Task Git_Should_CommitAsTheUserWhenGitDoesntKnowThem()
    {
        using var host = new TestHost(HostOs.Windows, new Dictionary<string, string> { ["USERNAME"] = "Jane Doe" });
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var commits = 0;
        host.Runner.On("git", "commit", _ => ++commits == 1
            ? new ProcessResult { ExitCode = 128, Output = "Author identity unknown\n*** Please tell me who you are." }
            : new ProcessResult { ExitCode = 0 });
        var project = CreateFakeProject(host, "Contoso");

        var result = await new ProjectSteps(host.Services, project).GitAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        Assert.IsTrue(project.GitReady);
        var configs = host.Runner.Calls.Where(c => c.Arguments.FirstOrDefault() is "config" && c.Arguments[1] is not "core.longpaths").Select(c => c.Arguments[1]).ToArray();
        CollectionAssert.AreEqual(new[] { "user.name", "user.email" }, configs, "In the repository alone, not --global.");
    }

    [TestMethod]
    public async Task Git_Should_CommitAsTheGitHubAccountWhenGitDoesntKnowTheUserAndGhIsSignedIn()
    {
        using var host = new TestHost(HostOs.Windows, new Dictionary<string, string> { ["USERNAME"] = "Jane Doe" });
        host.Runner.Executables["git"] = "git";
        host.Runner.Executables["gh"] = "gh";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        host.Runner.On("gh", "api user --hostname github.com --jq .id,.login", 0, "583231\njane-doe\n");
        var commits = 0;
        host.Runner.On("git", "commit", _ => ++commits == 1
            ? new ProcessResult { ExitCode = 128, Output = "Author identity unknown\n*** Please tell me who you are." }
            : new ProcessResult { ExitCode = 0 });
        var project = CreateFakeProject(host, "Contoso");

        var result = await new ProjectSteps(host.Services, project).GitAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        var configs = host.Runner.Calls.Where(c => c.FileName is "git" && c.Arguments.FirstOrDefault() is "config" && c.Arguments[1] is not "core.longpaths").Select(c => string.Join(' ', c.Arguments)).ToArray();
        CollectionAssert.AreEqual(new[] { "config user.name jane-doe", "config user.email 583231+jane-doe@users.noreply.github.com" }, configs);
    }

    [TestMethod]
    public async Task AFileGitCantAdd_Should_FailTheStepInsteadOfLeavingItOutOfTheCommit()
    {
        using var host = new TestHost();
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        host.Runner.On("git", "add -A", 128, "error: open(\"src/App.razor\"): Permission denied\nfatal: adding files failed");
        var project = CreateFakeProject(host, "Contoso");

        var result = await new ProjectSteps(host.Services, project).GitAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Failed, result.Status);
        Assert.IsFalse(project.GitReady);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "git" && c.Arguments[0] is "commit"));
    }

    [TestMethod]
    public async Task ARefusedCommit_Should_BeNamedInTheFormatStep()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        project.GitReady = true;
        host.Runner.On("git", "status", 0, " M src/App.razor.cs");
        host.Runner.On("git", "commit", 1, "error: gpg failed to sign the data");

        var result = await new ProjectSteps(host.Services, project).FormatAsync(restored: true, _ => { }, CancellationToken.None);

        StringAssert.Contains(result.Detail, "git refused the commit");
    }

    [TestMethod]
    public async Task AStepThatThrowsOrIsSkipped_Should_ShowItsWholeReason()
    {
        using var host = new TestHost();
        var steps = new StepRunner(host.Services);
        const string reason = "The process can't access the file C:/Users/jane/source/repos/Contoso/bit.json because another process is using it, and it won't let go.";

        await steps.RunAsync("create", "Creating Contoso", (_, _) => throw new IOException(reason), CancellationToken.None);
        steps.Add("format", StepResult.Skipped("Skipped dotnet format", reason));

        StringAssert.Contains(host.FlatOutput, "Creating Contoso failed");
        Assert.AreEqual(2, host.FlatOutput.Split(reason).Length - 1, host.Output);
    }

    [TestMethod]
    public async Task GitWithoutAnyIdentity_Should_CommitWithAnAddressNobodyCanHave()
    {
        using var host = new TestHost(variables: new Dictionary<string, string> { ["USERNAME"] = "Jane Doe" });
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var commits = 0;
        host.Runner.On("git", "commit", _ => new ProcessResult { ExitCode = ++commits == 1 ? 128 : 0, Output = commits == 1 ? "*** Please tell me who you are." : "" });

        var result = await new ProjectSteps(host.Services, CreateFakeProject(host, "Contoso")).GitAsync(_ => { }, CancellationToken.None);

        StringAssert.Contains(result.Detail, "Jane Doe <Jane.Doe@users.invalid>");
    }

    [TestMethod]
    public async Task AHomeFolderKeptInGit_Should_NotBeTheRepositoryOfTheProjectsInIt()
    {
        using var host = new TestHost();
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 0, host.Home.Replace('\\', '/') + "\n");
        var project = CreateFakeProject(host, "Contoso");

        var result = await new ProjectSteps(host.Services, project).GitAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        Assert.IsTrue(project.GitReady);
    }

    [TestMethod]
    [DataRow(HostOs.Windows, true)]
    [DataRow(HostOs.Linux, false)]
    public async Task Git_Should_TurnOnLongPathsOnWindowsInTheRepositoryAlone(HostOs os, bool turnedOn)
    {
        using var host = new TestHost(os);
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var project = CreateFakeProject(host, "Contoso");

        await new ProjectSteps(host.Services, project).GitAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(turnedOn, host.Runner.Calls.Any(c => string.Join(' ', c.Arguments) == "config core.longpaths true"), string.Join(Environment.NewLine, host.Runner.Calls.Select(c => c.CommandLine)));
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.Contains("--global")), "The user's own git configuration stays as it is.");
    }

    [TestMethod]
    public async Task GitInsideAnExistingRepository_Should_TurnOnLongPathsInThatRepository()
    {
        using var host = new TestHost(HostOs.Windows);
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 0, "C:/repos/Monorepo");
        var project = CreateFakeProject(host, "Contoso");

        var result = await new ProjectSteps(host.Services, project).GitAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Skipped, result.Status, result.Detail);
        var config = host.Runner.Calls.Single(c => string.Join(' ', c.Arguments) == "config core.longpaths true");
        Assert.AreEqual(Path.GetDirectoryName(project.Directory), config.WorkingDirectory);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "init"), "No repository goes inside the existing one.");
        StringAssert.Contains(result.Hint, "git init");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Git_Should_LeaveNoAutomaticMaintenanceRunningInTheNewRepository(bool inheritsGitConfig)
    {
        var variables = inheritsGitConfig
            ? new Dictionary<string, string> { ["GIT_CONFIG_COUNT"] = "1", ["GIT_CONFIG_KEY_0"] = "user.signingkey", ["GIT_CONFIG_VALUE_0"] = "ABC123" }
            : [];
        using var host = new TestHost(HostOs.Linux, variables);
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse", 128, "fatal: not a git repository");
        var project = CreateFakeProject(host, "Contoso");

        await new ProjectSteps(host.Services, project).GitAsync(_ => { }, CancellationToken.None);

        var gitCalls = host.Runner.Calls.Where(c => c.FileName is "git" && c.Arguments.FirstOrDefault() is not "--version").ToArray();
        Assert.IsTrue(gitCalls.Any(c => c.Arguments.FirstOrDefault() is "commit"), string.Join(Environment.NewLine, host.Runner.Calls.Select(c => c.CommandLine)));

        foreach (var call in gitCalls)
        {
            var environment = variables.ToDictionary(variable => variable.Key, variable => (string?)variable.Value);

            foreach (var (name, value) in call.Environment ?? new Dictionary<string, string?>())
            {
                environment[name] = value;
            }

            var settings = Enumerable.Range(0, int.Parse(environment.GetValueOrDefault("GIT_CONFIG_COUNT") ?? "0"))
                .ToDictionary(i => environment[$"GIT_CONFIG_KEY_{i}"]!, i => environment[$"GIT_CONFIG_VALUE_{i}"]);

            Assert.AreEqual("false", settings.GetValueOrDefault("maintenance.auto"), call.CommandLine);
            Assert.AreEqual("0", settings.GetValueOrDefault("gc.auto"), call.CommandLine);
            Assert.AreEqual(inheritsGitConfig ? "ABC123" : null, settings.GetValueOrDefault("user.signingkey"), call.CommandLine);
        }
    }

    [TestMethod]
    public async Task Git_Should_StayOutOfAnExistingRepository()
    {
        if (await GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: RealPath());
        using var identity = new GitIdentity(host.Root);
        var runner = new ProcessRunner(host.Environment, CliLog.None);
        await runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["init"], WorkingDirectory = host.WorkingDirectory });
        var project = CreateFakeProject(host, "Contoso");

        var result = await new ProjectSteps(new CliServices(host.Environment, host.Console, runner: runner), project).GitAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Skipped, result.Status);
        Assert.IsFalse(Directory.Exists(Path.Combine(project.Directory, ".git")));
    }

    [TestMethod]
    public async Task TheMigration_Should_BeSkippedForOtherDatabasesAndExistingMigrations()
    {
        using var host = new TestHost();
        var other = new TemplateSelection(TemplateManifest.Embedded);
        other.Set("database", "Other");
        var project = CreateFakeProject(host, "Contoso", other);

        var skipped = await new ProjectSteps(host.Services, project).MigrationAsync(_ => { }, CancellationToken.None);
        Assert.AreEqual(StepStatus.Skipped, skipped.Status);

        var sqlite = CreateFakeProject(host, "Fabrikam", new TemplateSelection(TemplateManifest.Embedded));
        var migrations = Directory.CreateDirectory(Path.Combine(sqlite.ServerApiDirectory, "Infrastructure", "Data", "Migrations")).FullName;
        File.WriteAllText(Path.Combine(migrations, "20260101000000_Initial.cs"), "");

        var existing = await new ProjectSteps(host.Services, sqlite).MigrationAsync(_ => { }, CancellationToken.None);
        Assert.AreEqual(StepStatus.Skipped, existing.Status);
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public void TheMigrationsOfAnotherProject_Should_CountAsTheProjects()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso", new TemplateSelection(TemplateManifest.Embedded));
        var data = Directory.CreateDirectory(Path.Combine(project.Directory, "src", "Server", "Contoso.Server.Data", "Migrations")).Parent!.FullName;
        File.WriteAllText(project.ServerApiProject, """<Project Sdk="Microsoft.NET.Sdk.Web"><ItemGroup><ProjectReference Include="..\Contoso.Server.Data\Contoso.Server.Data.csproj" /></ItemGroup></Project>""");
        File.WriteAllText(Path.Combine(data, "Contoso.Server.Data.csproj"), """<Project Sdk="Microsoft.NET.Sdk" />""");
        File.WriteAllText(Path.Combine(data, "AppDbContext.cs"), "public partial class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options);");
        File.WriteAllText(Path.Combine(data, "Migrations", "20260101000000_Initial.cs"), "");

        Assert.IsFalse(new ProjectSteps(host.Services, project).LacksInitialMigration);
    }

    [TestMethod]
    public async Task TheMigration_Should_UseTheEfToolVersionOfTheProject()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso", new TemplateSelection(TemplateManifest.Embedded));

        var result = await new ProjectSteps(host.Services, project).MigrationAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status);
        StringAssert.EndsWith(result.Detail, "not committed");
        var call = host.Runner.Calls.Single(c => c.Arguments.FirstOrDefault() == "dnx");
        CollectionAssert.AreEqual(new[] { "dnx", "dotnet-ef@10.0.12", "--", "migrations", "add", "Initial", "--output-dir", "Infrastructure/Data/Migrations" }, call.Arguments.ToArray());
        Assert.AreEqual(project.ServerApiDirectory, call.WorkingDirectory);
    }

    [TestMethod]
    public async Task RazorErrorsFromAStaleCompilerServer_Should_BuildAgainWithAFreshOne()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateFakeProject(host, "Contoso");
        var builds = 0;
        host.Runner.On("dotnet", "build ", _ => ++builds == 1
            ? new ProcessResult { ExitCode = 1, Output = "HumanFollowUpCard.razor(5,10): error RZ1021: Markup in a code block must start with a tag." }
            : new ProcessResult { ExitCode = 0 });

        var result = await new ProjectSteps(host.Services, project).BuildAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status);
        CollectionAssert.AreEqual(new[] { "build", "build-server", "build" }, host.Runner.Calls.Select(c => c.Arguments[0]).ToArray());
        CollectionAssert.AreEqual(new[] { "build-server", "shutdown", "--vbcscompiler" }, host.Runner.Calls[1].Arguments.ToArray());
    }

    [TestMethod]
    public async Task OtherBuildErrors_Should_FailWithoutRestartingTheCompilerServer()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.On("dotnet", "build ", 1, "Program.cs(3,1): error CS0246: The type or namespace name 'Foo' could not be found");

        var result = await new ProjectSteps(host.Services, project).BuildAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Failed, result.Status);
        Assert.AreEqual("CS0246", result.Detail);
        Assert.AreEqual(1, host.Runner.Calls.Count);
    }

    [TestMethod]
    public async Task AMissingSdk_Should_StopTheStepsThatNeedIt()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateFakeProject(host, "Contoso");
        File.WriteAllText(Path.Combine(project.Directory, "global.json"), """{ "sdk": { "version": "11.0.100-rc.1.26425.128", "rollForward": "disable" } }""");
        host.Runner.On("dotnet", "--version", 145, "A compatible .NET SDK was not found.");
        var steps = new StepRunner(host.Services);

        var ready = await NewWorkflow.RunSetupStepsAsync(host.Services, steps, project, new ProjectSteps(host.Services, project), noWorkloads: false, noRestore: false, noBuild: false, noBrowsers: true, CancellationToken.None);

        Assert.IsFalse(ready);
        var sdk = steps.Reports.Single(r => r.Id == "sdk").Result;
        Assert.AreEqual(StepStatus.Failed, sdk.Status);
        Assert.AreEqual(project.Directory, host.Runner.Calls.Single(c => c.Arguments.FirstOrDefault() == "--version").WorkingDirectory);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "workload" or "restore" or "build"));
    }

    [TestMethod]
    public async Task TheSdkCheck_Should_ReportTheSdkDotnetPicks()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateFakeProject(host, "Contoso");
        var steps = new ProjectSteps(host.Services, project);

        Assert.AreEqual(StepStatus.Skipped, (await steps.SdkAsync(_ => { }, CancellationToken.None)).Status);

        File.WriteAllText(Path.Combine(project.Directory, "global.json"), """{ "sdk": { "version": "11.0.100", "rollForward": "latestFeature" } }""");
        host.Runner.On("dotnet", "--version", 0, "11.0.104");
        var ready = await steps.SdkAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, ready.Status);
        Assert.AreEqual("11.0.104", ready.Detail);
    }

    [TestMethod]
    public async Task AHungDocker_Should_LeaveAspireOnThePodmanThatAnswers()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.On("docker", "version", 1);
        host.Runner.Executables["podman"] = "/usr/bin/podman";
        host.Runner.On("podman", "container ls", 0);

        var result = await new ProjectSteps(host.Services, project).ContainerRuntimeAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail + result.FollowUp);
        CollectionAssert.AreEqual(new[] { "user-secrets", "set", "DcpPublisher:ContainerRuntime", "podman", "--project", project.AppHostDirectory },
            host.Runner.Calls.Single(c => c.Arguments.FirstOrDefault() is "user-secrets").Arguments.ToArray());
    }

    [TestMethod]
    public async Task TheContainerRuntime_Should_BeDockerWhenItAnswers_AndLeftAloneWhenNothingDoes()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateFakeProject(host, "Contoso");
        var steps = new ProjectSteps(host.Services, project);
        host.Runner.Executables["podman"] = "/usr/bin/podman";
        host.Runner.On("podman", "container ls", 125);
        host.Runner.On("docker", "version", 1);

        Assert.AreEqual(StepStatus.Skipped, (await steps.ContainerRuntimeAsync(_ => { }, CancellationToken.None)).Status);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "user-secrets"));

        using var dockerHost = new TestHost(HostOs.Linux);
        var dockerProject = CreateFakeProject(dockerHost, "Contoso");
        dockerHost.Runner.On("docker", "version", 0, "29.1.3");

        await new ProjectSteps(dockerHost.Services, dockerProject).ContainerRuntimeAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual("docker", dockerHost.Runner.Calls.Single(c => c.Arguments.FirstOrDefault() is "user-secrets").Arguments[3]);
    }

    [TestMethod]
    public async Task AspireStart_Should_WaitForEveryServerAndStopTheProject()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb", "serverapi");

        var result = await new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        var aspire = host.Runner.Calls.Where(c => c.FileName is "aspire").Select(c => string.Join(' ', c.Arguments.Take(2))).ToList();
        CollectionAssert.AreEqual(new[] { "start --apphost", "wait serverweb", "wait serverapi", "stop --apphost" },
            aspire.Where(call => call is "start --apphost" or "wait serverweb" or "wait serverapi" or "stop --apphost").ToArray(), string.Join(Environment.NewLine, aspire));
        Assert.AreEqual("stop --apphost", aspire[^1]);
    }

    [TestMethod]
    public async Task AspireStart_Should_GiveTheFirstStartItsOwnLimitAndARunTheAppHostsFirstBuild()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");
        var steps = new ProjectSteps(host.Services, project);

        await steps.AspireStartAsync(_ => { }, CancellationToken.None);
        await steps.AspireStartAsync(keepRunning: true, _ => { }, CancellationToken.None);

        var starts = host.Runner.Calls.Where(c => c.FileName is "aspire" && c.Arguments.FirstOrDefault() is "start").ToList();
        Assert.IsNotNull(starts[0].Environment?["ASPIRE_CLI_START_TIMEOUT"], "Aspire's own limit is too short for a first start that builds the AppHost and pulls the images.");
        Assert.IsNotNull(starts[1].Environment?["ASPIRE_CLI_START_TIMEOUT"]);
    }

    [TestMethod]
    public async Task AspireStart_Should_StopTheFirstStartAtItsLimit()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.On("aspire", "wait serverweb", 17);
        host.Runner.On("aspire", "describe", 0, """{"resources":[{"name":"postgres","displayName":"postgres","state":"Starting"},{"name":"serverweb","displayName":"serverweb","state":"Waiting"}]}""");
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");

        var result = await new ProjectSteps(host.Services, project) { FirstStartLimit = TimeSpan.FromMinutes(1) }.AspireStartAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status);
        StringAssert.Contains(result.Detail, "postgres");
        Assert.IsLessThanOrEqualTo(2, host.Runner.Calls.Count(c => c.Arguments.FirstOrDefault() is "wait"));
        Assert.AreEqual("stop", host.Runner.Calls.Last().Arguments[0]);
    }

    [TestMethod]
    public async Task AspireStart_Should_StopOnlyTheAppHostItStarted()
    {
        foreach (var (running, stops) in new[] { (12, true), (34, false) })
        {
            using var host = new TestHost(HostOs.Linux);
            host.Runner.Executables["aspire"] = "aspire";
            var project = CreateFakeProject(host, "Contoso");
            WriteAppHost(project, "serverweb");
            var appHost = System.Text.Json.JsonSerializer.Serialize(Path.Combine(project.AppHostDirectory, "Contoso.Server.AppHost.csproj"));
            var started = false;
            host.Runner.On("aspire", "start", _ => { started = true; return new ProcessResult { ExitCode = 0, Output = $$"""{ "appHostPath": {{appHost}}, "appHostPid": 12, "cliPid": 2 }""" }; });
            host.Runner.On("aspire", "ps", _ => new ProcessResult { ExitCode = 0, Output = started ? $$"""[{ "appHostPath": {{appHost}}, "appHostPid": {{running}} }]""" : "[]" });

            var result = await new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, CancellationToken.None);

            Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
            Assert.AreEqual(stops, host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "stop"), $"AppHost {running}");
        }
    }

    [TestMethod]
    public async Task AspireStart_Should_KeepTheUsersOwnStartTimeout()
    {
        using var host = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["ASPIRE_CLI_START_TIMEOUT"] = "60" });
        host.Runner.Executables["aspire"] = "aspire";
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");

        await new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, CancellationToken.None);

        var start = host.Runner.Calls.Single(c => c.FileName is "aspire" && c.Arguments.FirstOrDefault() is "start");
        Assert.IsNull(start.Environment);
    }

    [TestMethod]
    public async Task AspireStart_Should_StartNothingWhenAspireCantUseDocker()
    {
        using var host = new TestHost(HostOs.Windows);
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.On("aspire", "doctor", 1, """{"checks":[{"category":"sdk","name":"dotnet-sdk","status":"pass"},{"category":"container","name":"docker","status":"fail","message":"Docker is running in Windows container mode","fix":"Switch Docker Desktop to Linux containers mode"}]}""");
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");
        NeedContainers(project);

        var result = await new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status);
        Assert.AreEqual("Docker is running in Windows container mode", result.Detail);
        Assert.AreEqual("Switch Docker Desktop to Linux containers mode", result.Hint);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "docker" || c.Arguments.FirstOrDefault() is "start"));
    }

    [TestMethod]
    public async Task AspireStart_Should_GiveUpWhenDockerCantRunTheContainers()
    {
        using var host = new TestHost(HostOs.Windows);
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.On("aspire", "wait serverweb", 17, "Timed out waiting for resource 'serverweb' to become healthy.");
        host.Runner.On("aspire", "describe", 0, """{"resources":[{"name":"postgres","displayName":"postgres","state":"RuntimeUnhealthy"},{"name":"serverweb","displayName":"serverweb","state":"Waiting"}]}""");
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");

        var result = await new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status);
        StringAssert.Contains(result.Detail, "postgres");
        Assert.AreEqual("stop", host.Runner.Calls.Last().Arguments[0]);
    }

    [TestMethod]
    public async Task AspireStart_Should_StopWaitingOnceAResourceFailsToStart()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.On("aspire", "wait serverweb", 17);
        host.Runner.On("aspire", "describe", 0, """{"resources":[{"name":"keycloak","displayName":"keycloak","state":"FailedToStart"},{"name":"serverweb","displayName":"serverweb","state":"Waiting"}]}""");
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");

        var result = await new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, CancellationToken.None);

        StringAssert.Contains(result.Detail, "keycloak");
        Assert.AreEqual(1, host.Runner.Calls.Count(c => c.Arguments.FirstOrDefault() is "wait"));
    }

    [TestMethod]
    public async Task AspireStart_Should_StartNothingWithoutDocker()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.On("docker", "info", 1, "Cannot connect to the Docker daemon");
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");
        NeedContainers(project);

        var result = await new ProjectSteps(host.Services, project).AspireStartAsync(keepRunning: true, _ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName is "aspire" && c.Arguments.FirstOrDefault() is "start"));
    }

    [TestMethod]
    public async Task AspireStart_Should_RunWithoutDockerWhenTheProjectDoesntWaitForContainers()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.On("docker", "info", 1, "Cannot connect to the Docker daemon");
        host.Runner.On("aspire", "start", 0, """{ "appHostPath": "AppHost.csproj", "appHostPid": 1, "cliPid": 2, "dashboardUrl": "https://localhost:2030/login?t=abc", "logFile": "start.log" }""");
        host.Runner.On("aspire", "describe serverweb", 0, """{"resources":[{"name":"serverweb","urls":[{"name":"http","url":"http://localhost:5030","isInternal":false}]}]}""");
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");
        var steps = new ProjectSteps(host.Services, project);

        Assert.AreEqual(StepStatus.Skipped, (await steps.AspireStartAsync(_ => { }, CancellationToken.None)).Status, "Without containers, a first start has nothing to get ready.");

        var result = await steps.AspireStartAsync(keepRunning: true, _ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        Assert.AreEqual("https://localhost:2030/login?t=abc", steps.Running!.DashboardUrl);
        Assert.AreEqual("http://localhost:5030", steps.Running.AppUrl);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "stop"), "A project that keeps running isn't stopped.");

        await steps.Running.StopAsync(true);
        CollectionAssert.AreEqual(new[] { "stop", "--apphost", project.AppHostDirectory, "--non-interactive" }, host.Runner.Detached.Single().Arguments.ToArray());
    }

    [TestMethod]
    public async Task DotnetRun_Should_StartServerWebAndWaitUntilItIsAlive()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.OnAsync("dotnet", "run", async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new ProcessResult { ExitCode = 0 };
        });
        var project = CreateFakeProject(host, "Contoso");
        WriteServerWeb(project, "http://localhost:5030;http://*:5030");
        var probes = new List<Uri>();
        var steps = new ProjectSteps(host.Services, project) { AliveProbe = (url, _) => { probes.Add(url); return Task.FromResult(true); } };

        var result = await steps.DotnetRunAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        Assert.AreEqual("http://localhost:5030", steps.Running!.AppUrl);
        Assert.AreEqual(new Uri("http://localhost:5030/alive"), probes.Single());
        CollectionAssert.Contains(host.Runner.Calls.Single(c => c.FileName is "dotnet").Arguments.ToArray(), "--no-build");

        await steps.Running.StopAsync(false);
        Assert.IsTrue(steps.Running.Exited!.IsCompleted, "Stopping it ends dotnet run.");
    }

    [TestMethod]
    public async Task DotnetRun_Should_BuildAgainAfterTheMigrationAddedFiles()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.OnAsync("dotnet", "run", async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new ProcessResult { ExitCode = 0 };
        });
        var project = CreateFakeProject(host, "Contoso");
        WriteServerWeb(project, "http://localhost:5030");
        var steps = new ProjectSteps(host.Services, project) { AliveProbe = (_, _) => Task.FromResult(true) };

        Assert.AreEqual(StepStatus.Succeeded, (await steps.MigrationAsync(_ => { }, CancellationToken.None)).Status);
        var result = await steps.DotnetRunAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        CollectionAssert.DoesNotContain(host.Runner.Calls.Single(c => c.Arguments.FirstOrDefault() is "run").Arguments.ToArray(), "--no-build", "The build from before the migration has no Initial migration in it.");

        await steps.Running!.StopAsync(false);
    }

    [TestMethod]
    public async Task DotnetRun_Should_ReportAServerThatExits()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.On("dotnet", "run", 1, "Unhandled exception. System.InvalidOperationException: No database");
        var project = CreateFakeProject(host, "Contoso");
        WriteServerWeb(project, "http://localhost:5030");
        var steps = new ProjectSteps(host.Services, project) { AliveProbe = (_, _) => Task.FromResult(false) };

        var result = await steps.DotnetRunAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status);
        Assert.IsNull(steps.Running);
    }

    [TestMethod]
    public async Task TheProject_Should_OpenInTheBrowserAsSoonAsItStarts()
    {
        using var host = new TestHost(HostOs.Windows);
        host.Runner.OnAsync("dotnet", "run", async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new ProcessResult { ExitCode = 0 };
        });
        var project = CreateFakeProject(host, "Contoso");
        WriteServerWeb(project, "http://localhost:5030");
        var projectSteps = new ProjectSteps(host.Services, project) { AliveProbe = (_, _) => Task.FromResult(true) };

        await ProjectRun.RunProjectAsync(host.Services, new StepRunner(host.Services), project, projectSteps, ProjectRunMode.UntilClosed, aspire: false, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "url.dll,FileProtocolHandler", "http://localhost:5030" }, host.Runner.Detached.Single().Arguments.ToArray());
        Assert.AreEqual(host.Home, host.Runner.Detached.Single().WorkingDirectory, "The browser would keep the project's folder from being deleted.");

        await projectSteps.Running!.StopAsync(false);
    }

    [TestMethod]
    public async Task KeepRunning_Should_ListAndStopTheProject()
    {
        using var host = new TestHost(HostOs.Windows);
        var stopped = new List<bool>();
        var project = new RunningProject { DashboardUrl = "https://localhost:17030/login?t=abc", AppUrl = "http://localhost:5030", StopAsync = detached => { stopped.Add(detached); return Task.CompletedTask; } };
        using var closed = new CancellationTokenSource();
        await closed.CancelAsync();

        await ProjectRun.KeepRunningAsync(host.Services, project, closed.Token);

        StringAssert.Contains(host.Output, "https://localhost:17030/login?t=abc");
        StringAssert.Contains(host.Output, "http://localhost:5030");
        CollectionAssert.AreEqual(new[] { true }, stopped);
        Assert.IsEmpty(host.Runner.Detached, "It opened in the browser as soon as it started.");
    }

    [TestMethod]
    public async Task AProjectThatStops_Should_EndKeepRunning()
    {
        using var host = new TestHost(HostOs.Windows);
        var stopped = new List<bool>();
        var project = new RunningProject { AppUrl = "http://localhost:5030", Exited = Task.CompletedTask, StopAsync = detached => { stopped.Add(detached); return Task.CompletedTask; } };

        await ProjectRun.KeepRunningAsync(host.Services, project, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { false }, stopped);
    }

    [TestMethod]
    public void TheProject_Should_StartOnceWithAspireOutsideCi()
    {
        using var redirected = new TestHost(HostOs.Linux);
        Assert.AreEqual(ProjectRunMode.Once, ProjectRun.Mode(redirected.Services, aspire: true, noBuild: false, noRun: false));
        Assert.AreEqual(ProjectRunMode.None, ProjectRun.Mode(redirected.Services, aspire: false, noBuild: false, noRun: false));

        using var terminal = new TestHost(HostOs.Linux, prompter: new ScriptedPrompter());
        Assert.AreEqual(ProjectRunMode.Once, ProjectRun.Mode(terminal.Services, aspire: true, noBuild: false, noRun: false), "The IDE runs the project, so someone at the terminal gets a first start too.");
        Assert.AreEqual(ProjectRunMode.None, ProjectRun.Mode(terminal.Services, aspire: false, noBuild: false, noRun: false), "Without Aspire there are no containers to get ready.");
        Assert.AreEqual(ProjectRunMode.None, ProjectRun.Mode(terminal.Services, aspire: true, noBuild: false, noRun: true));
        Assert.AreEqual(ProjectRunMode.None, ProjectRun.Mode(terminal.Services, aspire: true, noBuild: true, noRun: false));

        using var agent = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["CLAUDECODE"] = "1" }, new ScriptedPrompter());
        Assert.AreEqual(ProjectRunMode.Once, ProjectRun.Mode(agent.Services, aspire: true, noBuild: false, noRun: false));

        using var ci = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["CI"] = "true" }, new ScriptedPrompter());
        Assert.AreEqual(ProjectRunMode.None, ProjectRun.Mode(ci.Services, aspire: true, noBuild: false, noRun: false));
    }

    [TestMethod]
    public async Task AspireStart_Should_StopAProjectThatDoesntGetHealthy()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.On("aspire", "wait serverweb", 1, "Timed out waiting for resource 'serverweb' to become healthy.");
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");

        var result = await new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status);
        CollectionAssert.AreEqual(new[] { "stop", "--apphost", project.AppHostDirectory, "--non-interactive" }, host.Runner.Calls.Last().Arguments.ToArray());
    }

    [TestMethod]
    public async Task AspireStart_Should_LeaveAnAppHostThatWasAlreadyRunning()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");
        host.Runner.On("aspire", "ps", 0, $$"""[{ "appHostPath": {{System.Text.Json.JsonSerializer.Serialize(Path.Combine(project.AppHostDirectory, "Contoso.Server.AppHost.csproj"))}} }]""");
        host.Runner.On("aspire", "start", 1, "The configuration is invalid.");
        var steps = new ProjectSteps(host.Services, project);

        Assert.AreEqual(StepStatus.Skipped, (await steps.AspireStartAsync(_ => { }, CancellationToken.None)).Status);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "start"), "Another start would stop the one that runs.");

        Assert.AreEqual(StepStatus.Warning, (await steps.AspireStartAsync(keepRunning: true, _ => { }, CancellationToken.None)).Status);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() == "stop"), string.Join("\n", host.Runner.Calls.Select(c => c.CommandLine)));
    }

    [TestMethod]
    public async Task AspireStart_Should_StopOnlyOnceEveryContainerHasStarted()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        var asked = 0;
        host.Runner.On("aspire", "describe", _ => new ProcessResult { ExitCode = 0, Output = $$"""{"resources":[{"displayName":"keycloak","resourceType":"Container","state":"{{(++asked < 2 ? "Starting" : "Running")}}"},{"displayName":"dbgate","resourceType":"Container","state":"NotStarted"}]}""" });
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");

        var result = await new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        Assert.AreEqual(2, asked, "dbgate waits for a click, so bit doesn't wait for it.");

        host.Runner.On("aspire", "describe", 0, """{"resources":[{"displayName":"keycloak","resourceType":"Container","state":"FailedToStart"}]}""");
        var failed = await new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, failed.Status);
        StringAssert.Contains(failed.Detail, "keycloak");
    }

    [TestMethod]
    [DataRow("start")]
    [DataRow("wait")]
    public async Task ACanceledFirstStart_Should_LeaveTheStopToAProcessThatOutlivesBit(string during)
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        using var cancel = new CancellationTokenSource();
        host.Runner.OnAsync("aspire", during, async (_, token) =>
        {
            await cancel.CancelAsync();
            await Task.Delay(Timeout.Infinite, token);
            return new ProcessResult { ExitCode = 0 };
        });
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");

        await Assert.ThrowsAsync<OperationCanceledException>(() => new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, cancel.Token));

        Assert.AreEqual("stop", host.Runner.Detached.Single().Arguments[0]);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.FirstOrDefault() is "stop"));
    }

    [TestMethod]
    public async Task AspireStart_Should_SayWhenItCouldntStopTheProject()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.On("aspire", "stop", 1, "Failed to stop the AppHost.");
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");

        var result = await new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status, result.Detail);
        StringAssert.Contains(result.FollowUp, "aspire stop");
        Assert.AreEqual(1, host.Runner.Calls.Count(c => c.Arguments.FirstOrDefault() is "stop"));
    }

    [TestMethod]
    public async Task AspireStart_Should_StopWhatAFailedStartLeftRunning()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["aspire"] = "aspire";
        host.Runner.On("aspire", "start", 1, "The AppHost didn't start in time.");
        var project = CreateFakeProject(host, "Contoso");
        WriteAppHost(project, "serverweb");

        var result = await new ProjectSteps(host.Services, project).AspireStartAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status);
        CollectionAssert.AreEqual(new[] { "stop", "--apphost", project.AppHostDirectory, "--non-interactive" }, host.Runner.Calls.Last().Arguments.ToArray());
    }

    [TestMethod]
    public async Task StepsOfAProjectThatWasntCreated_Should_BeSkippedNotFailed()
    {
        using var host = new TestHost();
        var project = new ProjectContext { Name = "Missing", Directory = Path.Combine(host.WorkingDirectory, "Missing"), Platforms = new HashSet<Platform> { Platform.Web, Platform.Android } };
        var steps = new StepRunner(host.Services);
        var projectSteps = new ProjectSteps(host.Services, project);

        await NewWorkflow.RunSetupStepsAsync(host.Services, steps, project, projectSteps, false, false, false, false, CancellationToken.None);
        await NewWorkflow.RunNativeStepsAsync(host.Services, steps, project, projectSteps, false, false, false, CancellationToken.None);

        Assert.IsTrue(steps.Reports.Any(r => r.Id is "native-build"), string.Join(Environment.NewLine, steps.Reports.Select(r => r.Id)));
        Assert.IsTrue(steps.Reports.All(r => r.Result.Status is StepStatus.Skipped));
        Assert.IsFalse(steps.AnyFailed);
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task AWorkloadInstallRetriedWithSudo_Should_RunTheDotnetOnThePath()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.Executables["dotnet"] = "/opt/dotnet/dotnet";
        host.Runner.Executables["sudo"] = "/usr/bin/sudo";
        host.Runner.LacksWorkloads("wasm-tools");
        host.Runner.On("dotnet", "workload install", 1, "Inadequate permissions. Run the command with elevated privileges.");

        var result = await new ProjectSteps(host.Services, project).WorkloadsAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        Assert.AreEqual("sudo", host.Runner.Calls.Last().FileName);
        CollectionAssert.AreEqual(new[] { "-n", "/opt/dotnet/dotnet", "workload", "install", "wasm-tools" }, host.Runner.Calls.Last().Arguments.ToArray(), "sudo's secure_path may not have the user's dotnet, or may have another one.");
    }

    [TestMethod]
    public async Task ANativeApp_Should_BuildWhatTheWebAppsBuildLeftOutWithWhatItNeeds()
    {
        using var host = new TestHost(HostOs.Windows);
        var web = CreateFakeProject(host, "Contoso");
        var project = new ProjectContext { Name = web.Name, Directory = web.Directory, Platforms = new HashSet<Platform> { Platform.Web, Platform.Windows } };
        WriteSolution(project);
        host.Runner.LacksWorkloads();
        host.Runner.On("dotnet", string.Join(' ', Workloads.Arguments(project.MauiProject)), 0, FakeWorkloads.Missing("maui"));
        var steps = new StepRunner(host.Services);
        var projectSteps = new ProjectSteps(host.Services, project);

        await NewWorkflow.RunSetupStepsAsync(host.Services, steps, project, projectSteps, false, false, false, false, CancellationToken.None);

        var webCommands = DotnetCommands(host);
        CollectionAssert.AreEqual(new[] { WebWorkloadCheck(project), "restore Contoso.Web.slnf", "build Contoso.Web.slnf" }, webCommands.ToArray(), "Only the web app's build support, packages and build come before the native apps.");

        await NewWorkflow.RunNativeStepsAsync(host.Services, steps, project, projectSteps, false, false, false, CancellationToken.None);

        var commands = DotnetCommands(host).Skip(webCommands.Count).ToList();
        CollectionAssert.AreEqual(new[]
        {
            string.Join(' ', Workloads.Arguments(project.MauiProject)),
            "workload install maui",
            "build src/Client/Contoso.Client.Maui/Contoso.Client.Maui.csproj -t:GetAndroidDependencies -f net10.0-android -getProperty:AndroidSdkDirectory -getProperty:JavaSdkDirectory",
            "build src/Client/Contoso.Client.Maui/Contoso.Client.Maui.csproj -t:InstallAndroidDependencies -f net10.0-android -p:AcceptAndroidSDKLicenses=True",
            "restore Contoso.slnx",
            "build src/Client/Contoso.Client.Maui/Contoso.Client.Maui.csproj",
            "build src/Client/Contoso.Client.Windows/Contoso.Client.Windows.csproj",
            "build src/Client/Contoso.Client.Linux/Contoso.Client.Linux.csproj"
        }, commands.ToArray(), string.Join(Environment.NewLine, commands));
        Assert.IsFalse(steps.AnyFailed, string.Join(Environment.NewLine, steps.Reports.Select(r => $"{r.Id}: {r.Result.Status} {r.Result.Title}")));
    }

    [TestMethod]
    public async Task TheLinuxAppOnItsOwn_Should_BuildWithoutTheMauiWorkloadOrTheRestOfTheSolution()
    {
        using var host = new TestHost(HostOs.Windows);
        var web = CreateFakeProject(host, "Contoso");
        var project = new ProjectContext { Name = web.Name, Directory = web.Directory, Platforms = new HashSet<Platform> { Platform.Web, Platform.Linux } };
        WriteSolution(project);
        var steps = new StepRunner(host.Services);
        var projectSteps = new ProjectSteps(host.Services, project);

        await NewWorkflow.RunNativeStepsAsync(host.Services, steps, project, projectSteps, false, false, false, CancellationToken.None);

        Assert.AreEqual(StepStatus.Skipped, steps.Reports.Single().Result.Status);
        Assert.IsEmpty(host.Runner.Calls);

        var linux = Path.Combine(project.Directory, Platforms.LinuxProject("Contoso"));
        Directory.CreateDirectory(Path.GetDirectoryName(linux)!);
        File.WriteAllText(linux, "<Project Sdk=\"Microsoft.NET.Sdk\" />");

        await NewWorkflow.RunNativeStepsAsync(host.Services, steps, project, projectSteps, false, false, false, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "restore src/Client/Contoso.Client.Linux/Contoso.Client.Linux.csproj", "build src/Client/Contoso.Client.Linux/Contoso.Client.Linux.csproj" }, DotnetCommands(host).ToArray());
        Assert.AreEqual(StepStatus.Succeeded, steps.Reports.Last().Result.Status);
    }

    [TestMethod]
    public async Task AndroidDependencies_Should_ComeThroughTheMauiProjectTheSolutionListsOnTheProjectsOwnNetVersion()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateFakeProject(host, "Contoso");
        const string core = "src/Client/Contoso.Client.Operations.Core/Contoso.Client.Operations.Core.csproj";
        const string maui = "src/Client/Contoso.Client.Operations.Maui/Contoso.Client.Operations.Maui.csproj";
        Directory.Delete(project.ClientCoreDirectory, true);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(project.Directory, core))!);
        File.WriteAllText(Path.Combine(project.Directory, core), "<Project><PropertyGroup><TargetFramework>net99.0</TargetFramework></PropertyGroup></Project>");
        File.WriteAllText(project.Solution, $"""<Solution><Project Path="{core}" /><Project Path="{maui}" /></Solution>""");

        await new ProjectSteps(host.Services, project).AndroidDependenciesAsync(_ => { }, CancellationToken.None);

        CollectionAssert.Contains(DotnetCommands(host), $"build {maui} -t:InstallAndroidDependencies -f net99.0-android -p:AcceptAndroidSDKLicenses=True");
    }

    [TestMethod]
    [DataRow("Xcode 26.6\nBuild version 17E101", StepStatus.Succeeded)]
    [DataRow("Xcode 26.6.1\nBuild version 17E120", StepStatus.Succeeded)]
    [DataRow("Xcode 26.2\nBuild version 17C52", StepStatus.Warning)]
    public async Task Xcode_Should_MatchTheOneDotnetForIosWants(string xcodeVersion, StepStatus expected)
    {
        using var host = new TestHost(HostOs.MacOS);
        var project = CreateFakeProject(host, "Contoso");
        var pack = Directory.CreateDirectory(Path.Combine(host.Root, "packs", "Microsoft.iOS.Sdk.net10.0_26.5", "26.5.10318")).FullName;
        File.WriteAllText(Path.Combine(pack, "Versions.plist"), "<plist><dict>\n\t<key>RecommendedXcodeVersion</key>\n\t<string>26.6</string>\n</dict></plist>");
        host.Runner.On("dotnet", "msbuild", 0, pack + Path.DirectorySeparatorChar + "\n");
        host.Runner.On("xcodebuild", "-version", 0, xcodeVersion);

        var result = await new ProjectSteps(host.Services, project).XcodeAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(expected, result.Status, result.Detail);
        CollectionAssert.Contains(host.Runner.Calls.First().Arguments.ToList(), "-p:TargetFramework=net10.0-ios");

        if (expected is StepStatus.Warning)
        {
            StringAssert.Contains(result.Hint, "26.6", "The Xcode to install.");
        }
    }

    [TestMethod]
    public async Task AFailedStep_Should_NotStopTheNextOnes()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.On("dotnet", "build ", 1, "x.cs(1,1): error CS0246: The type or namespace name 'Contoso' could not be found [x.csproj]");
        host.Runner.LacksWorkloads();
        var steps = new StepRunner(host.Services);

        var ready = await NewWorkflow.RunSetupStepsAsync(host.Services, steps, project, new ProjectSteps(host.Services, project), false, false, false, false, CancellationToken.None);

        var byId = steps.Reports.ToDictionary(r => r.Id, r => r.Result);
        Assert.AreEqual(StepStatus.Failed, byId["build"].Status);
        CollectionAssert.AreEqual(new[] { "CS0246" }, byId["build"].Codes.ToArray());
        StringAssert.StartsWith(byId["build"].Hint, "error CS0246");
        StringAssert.Contains(byId["build"].FollowUp, "dotnet build Contoso.Web.slnf");
        Assert.IsTrue(byId.ContainsKey("playwright"));
        Assert.IsTrue(ready);
    }

    [TestMethod]
    public async Task AFailedStep_Should_ShowItsWholeFirstError()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        var error = $"error : The SupportedOSPlatformVersion value '15.0' in the project file is lower than the minimum value '17.0'. {string.Join(' ', Enumerable.Repeat("detail", 60))} end-of-error";
        host.Runner.On("dotnet", "restore", 1, $"/x/Xamarin.Shared.Sdk.targets(1,1): {error} [/x/Contoso.Client.Maui.csproj]");
        host.Runner.LacksWorkloads();
        var steps = new StepRunner(host.Services);

        await NewWorkflow.RunSetupStepsAsync(host.Services, steps, project, new ProjectSteps(host.Services, project), false, false, false, false, CancellationToken.None);

        Assert.AreEqual(error, steps.Reports.Single(r => r.Id == "restore").Result.Hint);
        StringAssert.Contains(host.Output, "end-of-error");
    }

    [TestMethod]
    public async Task ExtensionsVsCodeBuildsIn_Should_CountAsInstalled()
    {
        using var host = new TestHost(HostOs.Linux);
        var (project, vsCode) = FakeVsCode(host, "ms-dotnettools.csharp");
        WriteRecommendations(project, "Anthropic.claude-code", "vscode.git");
        host.Runner.On(vsCode.Name, "--install-extension", spec =>
        {
            vsCode.Installed.Add("anthropic.claude-code");
            return new ProcessResult { ExitCode = 1, Output = "Error while installing extension vscode.git: Extension 'vscode.git' is a built-in extension with version '1.112.0' and cannot be downgraded to version '1.0.0'.\nFailed Installing Extensions: vscode.git" };
        });

        var result = await new ProjectSteps(host.Services, project).VsCodeExtensionsAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail + result.FollowUp);
        Assert.AreEqual(1, host.Runner.Calls.Count(c => c.Arguments.FirstOrDefault() is "--install-extension"));
    }

    [TestMethod]
    public async Task AFailedExtensionInstall_Should_BeRetriedOnceAndNamed()
    {
        using var host = new TestHost(HostOs.Linux);
        var (project, vsCode) = FakeVsCode(host);
        WriteRecommendations(project, "EditorConfig.EditorConfig");
        var attempts = 0;
        host.Runner.On(vsCode.Name, "--install-extension", spec =>
        {
            vsCode.Installed.Add("editorconfig.editorconfig");
            return new ProcessResult { ExitCode = 1, Output = ++attempts == 1 ? "error: the marketplace can't be reached" : "Failed Installing Extensions: anthropic.claude-code" };
        });

        var result = await new ProjectSteps(host.Services, project).VsCodeExtensionsAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status, "An extension that won't install is a note, not a failed run.");
        Assert.AreEqual("claude-code", result.Detail);
        Assert.AreEqual($"{ProcessSpec.Quote(vsCode.Path)} --install-extension anthropic.claude-code", result.FollowUp);
        Assert.AreEqual(2, attempts);
        CollectionAssert.AreEqual(new[] { "--install-extension", "anthropic.claude-code" }, host.Runner.Calls.Where(c => c.Arguments.FirstOrDefault() is "--install-extension").Last().Arguments.ToArray());
    }

    [TestMethod]
    public async Task VsCode_Should_GetOnlyTheExtensionsItLacks()
    {
        using var host = new TestHost(HostOs.Linux);
        var (project, vsCode) = FakeVsCode(host, "ms-dotnettools.csharp", "EditorConfig.EditorConfig");
        WriteRecommendations(project, "EditorConfig.EditorConfig", "Anthropic.claude-code", "ms-dotnettools.csharp");
        host.Runner.On(vsCode.Name, "--install-extension", spec =>
        {
            vsCode.Installed.UnionWith(spec.Arguments.Where(a => a.StartsWith('-') is false));
            return new ProcessResult { ExitCode = 0 };
        });

        var result = await new ProjectSteps(host.Services, project).VsCodeExtensionsAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        var install = host.Runner.Calls.Single(c => c.Arguments.FirstOrDefault() is "--install-extension");
        CollectionAssert.AreEqual(new[] { "--install-extension", "anthropic.claude-code" }, install.Arguments.ToArray());

        await new ProjectSteps(host.Services, project).VsCodeExtensionsAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(1, host.Runner.Calls.Count(c => c.Arguments.FirstOrDefault() is "--install-extension"));
    }

    [TestMethod]
    public async Task ClaudeCodeJustInstalledInVsCode_Should_BeTrustedBeforeItsFirstRun()
    {
        using var host = new TestHost(HostOs.Linux);
        var (project, vsCode) = FakeVsCode(host);
        host.Runner.On(vsCode.Name, "--install-extension", spec =>
        {
            vsCode.Installed.UnionWith(spec.Arguments.Where(a => a.StartsWith('-') is false));
            return new ProcessResult { ExitCode = 0 };
        });
        var steps = new ProjectSteps(host.Services, project);

        var installed = await steps.VsCodeExtensionsAsync(_ => { }, CancellationToken.None);
        Assert.AreEqual("claude-code", installed.Detail, "A project that recommends no extension gets Claude Code too.");

        await steps.TrustAsync(_ => { }, CancellationToken.None);

        var projects = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(host.Home, ".claude.json")))!["projects"]!;

        foreach (var key in Bit.Cli.Trust.ClaudeCodeTrust.ProjectKeys(Bit.Cli.Trust.TrustWriter.NormalizeFolder(project.Directory, host.Environment), host.Environment))
        {
            Assert.IsTrue(projects[key]!["hasTrustDialogAccepted"]!.GetValue<bool>(), key);
        }

        Assert.IsFalse(File.Exists(Path.Combine(host.Home, ".codex", "config.toml")), "Codex isn't in VS Code, so its settings are left alone.");
    }

    private sealed record FakeVsCodeInstall(string Path, string Name, HashSet<string> Installed);

    private static (ProjectContext Project, FakeVsCodeInstall VsCode) FakeVsCode(TestHost host, params string[] installed)
    {
        var code = typeof(ProjectStepTests).Assembly.Location;
        var vsCode = new FakeVsCodeInstall(code, Path.GetFileNameWithoutExtension(code), new HashSet<string>(installed, StringComparer.OrdinalIgnoreCase));
        host.Runner.Executables["code"] = code;
        host.Runner.On(vsCode.Name, "--list-extensions", _ => new ProcessResult { ExitCode = 0, Output = string.Join('\n', vsCode.Installed) });
        return (CreateFakeProject(host, "Contoso"), vsCode);
    }

    [TestMethod]
    public async Task Playwright_Should_InstallChromiumWithTheTestsOwnDriver()
    {
        using var host = new TestHost(HostOs.Windows);
        var project = CreateFakeProject(host, "Contoso");
        var playwright = Directory.CreateDirectory(Path.Combine(project.Directory, "src", "Tests", "bin", "Debug", "net10.0", ".playwright")).FullName;
        Directory.CreateDirectory(Path.Combine(playwright, "package"));
        File.WriteAllText(Path.Combine(playwright, "package", "cli.js"), "");
        File.WriteAllText(Path.Combine(playwright, "package", "package.json"), "{ \"name\": \"playwright-core\", \"version\": \"1.57.0\" }");
        var nodeDirectory = Directory.CreateDirectory(Path.Combine(playwright, "node", "win32_x64")).FullName;
        File.WriteAllText(Path.Combine(nodeDirectory, "node.exe"), "");

        var result = await new ProjectSteps(host.Services, project).PlaywrightAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        var call = host.Runner.Calls.Single();
        Assert.AreEqual(Path.Combine(nodeDirectory, "node.exe"), call.FileName);
        CollectionAssert.AreEqual(new[] { Path.Combine(playwright, "package", "cli.js"), "install", "chromium" }, call.Arguments.ToArray());
    }

    [TestMethod]
    public async Task Playwright_Should_BeSkippedWithoutBuiltTests()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");

        var notBuilt = await new ProjectSteps(host.Services, project).PlaywrightAsync(_ => { }, CancellationToken.None);
        Assert.AreEqual(StepStatus.Skipped, notBuilt.Status);
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task Playwright_Should_InstallChromiumWithItsLibrariesInCi()
    {
        using var ci = LinuxCi();
        var (project, node, cliScript) = ProjectWithPlaywrightOnLinux(ci);

        var result = await new ProjectSteps(ci.Services, project).PlaywrightAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail + result.FollowUp);
        CollectionAssert.AreEqual(new[] { cliScript, "install", "chromium" }, ci.Runner.Calls.First().Arguments.ToArray());
        Assert.AreEqual("sudo", ci.Runner.Calls.Last().FileName);
        CollectionAssert.AreEqual(new[] { "-n", "timeout" }, ci.Runner.Calls.Last().Arguments.Take(2).ToArray());
        CollectionAssert.AreEqual(new[] { node, cliScript, "install-deps", "chromium" }, ci.Runner.Calls.Last().Arguments.TakeLast(4).ToArray());
    }

    [TestMethod]
    public async Task Playwright_Should_TryAHungDownloadOnceMoreInCi()
    {
        using var ci = LinuxCi();
        var (project, node, cliScript) = ProjectWithPlaywrightOnLinux(ci);
        var (downloads, libraries) = (0, 0);
        ci.Runner.On("node", $"{cliScript} install ", _ => ++downloads is 1 ? new ProcessResult { ExitCode = -1, TimedOut = true } : new ProcessResult { ExitCode = 0 });
        ci.Runner.On("sudo", "-n timeout", _ => new ProcessResult { ExitCode = ++libraries is 1 ? 124 : 0 });

        var result = await new ProjectSteps(ci.Services, project).PlaywrightAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail + result.FollowUp);
        Assert.AreEqual(2, downloads);
        Assert.AreEqual(2, libraries);
        Assert.IsTrue(ci.Runner.Calls.Where(c => c.FileName == node).All(c => c.Timeout < TimeSpan.FromMinutes(10)), "Two tries have to end before the workflow's own 20 minutes do.");
    }

    [TestMethod]
    public async Task Playwright_Should_GiveADevelopersSlowConnectionItsTime()
    {
        using var host = new TestHost(HostOs.Linux);
        var (project, node, cliScript) = ProjectWithPlaywrightOnLinux(host);
        host.Runner.On("node", $"{cliScript} install ", new ProcessResult { ExitCode = -1, TimedOut = true });

        var result = await new ProjectSteps(host.Services, project).PlaywrightAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Failed, result.Status);
        Assert.IsGreaterThan(TimeSpan.FromMinutes(5), host.Runner.Calls.Single(c => c.FileName == node).Timeout!.Value, "Longer than CI gives it.");
    }

    [TestMethod]
    public async Task Playwright_Should_AskForNothingWhenTheBrowsersLibrariesAreThere()
    {
        using var host = new TestHost(HostOs.Linux);
        var (project, _, _) = ProjectWithPlaywrightOnLinux(host);
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.AsksForASudoPassword();

        var missing = await new ProjectSteps(host.Services, project).PlaywrightAsync(_ => { }, CancellationToken.None);
        Assert.AreEqual(StepStatus.Warning, missing.Status);
        StringAssert.Contains(missing.FollowUp, "install-deps chromium");

        host.HasBrowserLibraries();

        var there = await new ProjectSteps(host.Services, project).PlaywrightAsync(_ => { }, CancellationToken.None);
        Assert.AreEqual(StepStatus.Succeeded, there.Status, there.Detail);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.Contains("-v") || c.Arguments.Contains("install-deps")));
    }

    private static TestHost LinuxCi()
    {
        var ci = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["GITHUB_ACTIONS"] = "true" });
        ci.Runner.Executables["sudo"] = "/usr/bin/sudo";
        ci.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        return ci;
    }

    private static (ProjectContext Project, string Node, string CliScript) ProjectWithPlaywrightOnLinux(TestHost host)
    {
        var project = CreateFakeProject(host, "Contoso");
        var playwright = Path.Combine(project.Directory, "src", "Tests", "bin", "Debug", "net10.0", ".playwright");
        var cliScript = Path.Combine(Directory.CreateDirectory(Path.Combine(playwright, "package")).FullName, "cli.js");
        var node = Path.Combine(Directory.CreateDirectory(Path.Combine(playwright, "node", "linux-x64")).FullName, "node");
        File.WriteAllText(cliScript, "");
        File.WriteAllText(node, "");
        return (project, node, cliScript);
    }

    [TestMethod]
    public async Task Playwright_Should_LeaveTheSystemLibrariesToALinuxWithoutAptGet()
    {
        using var host = new TestHost(HostOs.Linux);
        host.Runner.Executables["sudo"] = "/usr/bin/sudo";
        host.Runner.Executables["dnf"] = "/usr/bin/dnf";
        var project = CreateFakeProject(host, "Contoso");
        var playwright = Directory.CreateDirectory(Path.Combine(project.Directory, "src", "Tests", "bin", "Debug", "net10.0", ".playwright")).FullName;
        Directory.CreateDirectory(Path.Combine(playwright, "package"));
        File.WriteAllText(Path.Combine(playwright, "package", "cli.js"), "");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(playwright, "node", "linux-x64")).FullName, "node"), "");

        var result = await new ProjectSteps(host.Services, project).PlaywrightAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail + result.FollowUp);
        Assert.IsNull(result.FollowUp);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.Contains("install-deps")), "Playwright's install-deps runs only apt-get.");
    }

    [TestMethod]
    public async Task TheAndroidSdk_Should_BeCompletedByMauiInCiToo()
    {
        using var ci = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["GITHUB_ACTIONS"] = "true", ["ANDROID_HOME"] = "/usr/local/lib/android/sdk", ["JAVA_HOME"] = "/usr/lib/jvm/temurin-17" });

        var result = await new ProjectSteps(ci.Services, CreateFakeProject(ci, "Contoso")).AndroidDependenciesAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status);
        StringAssert.Contains(ci.Runner.Calls.Last().CommandLine, "-t:InstallAndroidDependencies");
    }

    [TestMethod]
    [DataRow(HostOs.Linux)]
    [DataRow(HostOs.MacOS)]
    [DataRow(HostOs.Windows)]
    public async Task TheAndroidSdkAndJava_Should_GoWhereDotnetForAndroidLooksForThem_OnAMachineWithNeither(HostOs os)
    {
        using var host = new TestHost(os);
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.On("dotnet", $"build {project.MauiProject} -t:GetAndroidDependencies", 0, """{ "Properties": { "AndroidSdkDirectory": "", "JavaSdkDirectory": "" } }""");
        host.Runner.On("dotnet", $"build {project.MauiProject} -t:InstallAndroidDependencies", spec => new ProcessResult
        {
            ExitCode = spec.Arguments.Any(a => a.StartsWith("-p:AndroidSdkDirectory=", StringComparison.Ordinal)) ? 0 : 1,
            Output = """error MSB4044: The "InstallAndroidDependencies" task was not given a value for the required parameter "AndroidSdkPath"."""
        });
        var sdk = os switch
        {
            HostOs.Windows => Path.Combine(host.Environment.GetVariable("LOCALAPPDATA")!, "Android", "Sdk"),
            HostOs.MacOS => Path.Combine(host.Home, "Library", "Android", "sdk"),
            _ => Path.Combine(host.Home, "Android", "Sdk")
        };
        var java = Path.Combine(host.Home, "android-toolchain", "jdk");

        var result = await new ProjectSteps(host.Services, project).AndroidDependenciesAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail + result.FollowUp);
        var install = host.Runner.Calls.Single(c => c.Arguments.Contains("-t:InstallAndroidDependencies"));
        CollectionAssert.IsSubsetOf(new[] { $"-p:AndroidSdkDirectory={sdk}", $"-p:JavaSdkDirectory={java}" }, install.Arguments.ToArray());
    }

    [TestMethod]
    public async Task TheAndroidSdk_Should_StayWhereItIs_WhenOnlyJavaIsMissing()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.On("dotnet", $"build {project.MauiProject} -t:GetAndroidDependencies", 0, """{ "Properties": { "AndroidSdkDirectory": "/opt/android-sdk", "JavaSdkDirectory": "" } }""");

        await new ProjectSteps(host.Services, project).AndroidDependenciesAsync(_ => { }, CancellationToken.None);

        var install = host.Runner.Calls.Single(c => c.Arguments.Contains("-t:InstallAndroidDependencies"));
        Assert.IsFalse(install.Arguments.Any(a => a.StartsWith("-p:AndroidSdkDirectory=", StringComparison.Ordinal)), install.CommandLine);
        CollectionAssert.Contains(install.Arguments.ToArray(), $"-p:JavaSdkDirectory={Path.Combine(host.Home, "android-toolchain", "jdk")}");
    }

    [TestMethod]
    public async Task TheAndroidSdk_Should_AskForAnElevatedTerminal_WhenItsFolderNeedsAdministratorRights()
    {
        using var host = new TestHost(HostOs.Windows);
        host.Runner.On("dotnet", "build", 1, @"error : Failure to move Android component to its destination path. System.UnauthorizedAccessException: Access to the path 'C:\Program Files (x86)\Android\android-sdk\build-tools\36.0.0' is denied.");

        var result = await new ProjectSteps(host.Services, CreateFakeProject(host, "Contoso")).AndroidDependenciesAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status);
        StringAssert.Contains(result.FollowUp, "-t:InstallAndroidDependencies");
    }

    [TestMethod]
    public async Task TheAndroidSdk_Should_ReportAFailureThatIsNotAboutAccess()
    {
        using var host = new TestHost(HostOs.Windows);
        host.Runner.On("dotnet", "build", 1, "error XA5300: The Java SDK directory could not be found.");

        var result = await new ProjectSteps(host.Services, CreateFakeProject(host, "Contoso")).AndroidDependenciesAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Failed, result.Status);
    }

    [TestMethod]
    public async Task Workloads_Should_SeeThatTheyNeedSudoWhateverTheMachinesLanguage()
    {
        using var host = new TestHost(HostOs.MacOS, new Dictionary<string, string> { ["LANG"] = "de_DE.UTF-8" });
        host.Runner.Executables["sudo"] = "/usr/bin/sudo";
        host.Runner.On("dotnet", "workload install", spec => new ProcessResult
        {
            ExitCode = 1,
            Output = spec.Environment?.GetValueOrDefault("DOTNET_CLI_UI_LANGUAGE") is "en"
                ? "Inadequate permissions. Run the command with elevated privileges."
                : "Unzureichende Berechtigungen. Führen Sie den Befehl mit erhöhten Rechten aus."
        });

        await new ProjectSteps(host.Services, CreateFakeProject(host, "Contoso")).WorkloadsAsync(_ => { }, CancellationToken.None);

        Assert.IsTrue(host.Runner.Calls.Any(c => c.FileName is "sudo"), string.Join(Environment.NewLine, host.Runner.Calls.Select(c => c.CommandLine)));
    }

    [TestMethod]
    public async Task BuildProperties_Should_ReachTheRestoreAndTheBuildButNotTheBrowsers()
    {
        using var host = new TestHost(HostOs.Linux);
        var web = CreateFakeProject(host, "Contoso");
        var project = new ProjectContext { Name = web.Name, Directory = web.Directory, Platforms = web.Platforms, BuildProperties = ["EnforceCodeStyleInBuild=true", "Environment=Staging"] };
        var steps = new StepRunner(host.Services);

        await NewWorkflow.RunSetupStepsAsync(host.Services, steps, project, new ProjectSteps(host.Services, project), true, false, false, true, CancellationToken.None);

        var commands = host.Runner.Calls.Select(c => string.Join(' ', c.Arguments)).ToList();
        CollectionAssert.Contains(commands, "restore Contoso.Web.slnf -p:EnforceCodeStyleInBuild=true -p:Environment=Staging");
        CollectionAssert.Contains(commands, "build Contoso.Web.slnf -p:EnforceCodeStyleInBuild=true -p:Environment=Staging");
        Assert.IsFalse(steps.Reports.Any(r => r.Id is "playwright"));
    }

    [TestMethod]
    public async Task TheGitHubRepo_Should_BePrivateWithMainAsItsDefaultBranch()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        project.GitReady = true;
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("gh", "repo view", 0, "https://github.com/contoso-dev/Contoso\n");
        host.Runner.On("gh", "api user", 0, "contoso-dev\n");

        var result = await new ProjectSteps(host.Services, project).GitHubRepositoryAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail + result.FollowUp);
        Assert.AreEqual("github.com/contoso-dev/Contoso", result.Detail);

        var calls = host.Runner.Calls.Select(c => c.CommandLine).ToList();
        var create = calls.IndexOf("gh repo create Contoso --private --source . --remote origin");
        var lockDown = calls.IndexOf("gh api repos/contoso-dev/Contoso -X PATCH -f pull_request_creation_policy=collaborators_only --silent");
        var alerts = calls.IndexOf("gh api -X PUT repos/contoso-dev/Contoso/vulnerability-alerts --silent");
        var pushMain = calls.IndexOf("git push -u origin main");
        var defaultBranch = calls.IndexOf("gh repo edit --default-branch main");
        var remoteHead = calls.IndexOf("git remote set-head origin main");

        Assert.IsTrue(create >= 0 && create < lockDown && create < alerts && lockDown < pushMain && alerts < pushMain && pushMain < defaultBranch && defaultBranch < remoteHead, string.Join(Environment.NewLine, calls));
        Assert.AreEqual(1, calls.Count(c => c.StartsWith("git push", StringComparison.Ordinal)), string.Join(Environment.NewLine, calls));
        Assert.IsTrue(host.Runner.Calls.All(c => c.WorkingDirectory == project.Directory));
    }

    [TestMethod]
    public async Task TheGitHubRepo_Should_BeLockedDownEvenWhenThePushFails()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        project.GitReady = true;
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("gh", "api user", 0, "contoso-dev\n");
        host.Runner.On("git", "push", 1, "rejected");

        var result = await new ProjectSteps(host.Services, project).GitHubRepositoryAsync(_ => { }, CancellationToken.None);

        Assert.AreNotEqual(StepStatus.Succeeded, result.Status);
        CollectionAssert.Contains(host.Runner.Calls.Select(c => c.CommandLine).ToList(), "gh api repos/contoso-dev/Contoso -X PATCH -f pull_request_creation_policy=collaborators_only --silent");
    }

    [TestMethod]
    public async Task AFailedPushAndLockDown_Should_ReportBoth()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        project.GitReady = true;
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("gh", "api user", 0, "contoso-dev\n");
        host.Runner.On("gh", "api repos/contoso-dev/Contoso -X PATCH", 1, "HTTP 403");
        host.Runner.On("git", "push", 1, "rejected");

        var result = await new ProjectSteps(host.Services, project).GitHubRepositoryAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Failed, result.Status);
        StringAssert.Contains(result.FollowUp, "git push -u origin main");
        StringAssert.EndsWith(result.FollowUp, "\nbit pipeline");
    }

    [TestMethod]
    public async Task GhRepo_Should_NotRedirectTheLockDown()
    {
        using var host = new TestHost(variables: new Dictionary<string, string> { ["GH_REPO"] = "contoso/unrelated" });
        var project = CreateFakeProject(host, "Contoso");
        project.GitReady = true;
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("gh", "repo view", 0, "https://github.com/contoso-dev/Contoso\n");
        host.Runner.On("gh", "api user", 0, "contoso-dev\n");

        await new ProjectSteps(host.Services, project).GitHubRepositoryAsync(_ => { }, CancellationToken.None);

        var api = host.Runner.Calls.Where(c => c.FileName is "gh" && c.Arguments is ["api", _, ..] && c.Arguments[1] is not "user").Select(c => string.Join(' ', c.Arguments)).ToList();
        CollectionAssert.AreEqual(new[]
        {
            "api repos/contoso-dev/Contoso -X PATCH -f pull_request_creation_policy=collaborators_only --silent",
            "api -X PUT repos/contoso-dev/Contoso/vulnerability-alerts --silent"
        }, api, string.Join(Environment.NewLine, api));
    }

    [TestMethod]
    public async Task ARepoThatCouldNotBeLockedDown_Should_WarnAndPointAtBitPipeline()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        project.GitReady = true;
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("gh", "repo view", 0, "https://github.com/contoso-dev/Contoso\n");
        host.Runner.On("gh", "api user", 0, "contoso-dev\n");
        host.Runner.On("gh", "api repos/contoso-dev/Contoso -X PATCH", 1, "HTTP 403");

        var result = await new ProjectSteps(host.Services, project).GitHubRepositoryAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status, result.Title);
        StringAssert.Contains(result.FollowUp, "bit pipeline");
    }

    [TestMethod]
    [DataRow(true, "format style Contoso.slnx --no-restore", "format whitespace --folder .")]
    [DataRow(false, "format whitespace --folder .")]
    public async Task Format_Should_FixTheStyleOfARestoredSolutionThenEveryFileTheWayCiChecksIt(bool restored, params string[] formats)
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");

        var result = await new ProjectSteps(host.Services, project).FormatAsync(restored, _ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status);
        CollectionAssert.AreEqual(formats, host.Runner.Calls.Where(c => c.FileName is "dotnet").Select(c => string.Join(' ', c.Arguments)).ToArray());
    }

    [TestMethod]
    public async Task AFailedStep_Should_SayWhatBitRanBeforeTheError()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        project.GitReady = true;
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("git", "push -u origin main", 128, "fatal: unable to access 'https://github.com/contoso-dev/Contoso.git/': Could not resolve host: github.com");

        await new StepRunner(host.Services).RunAsync("github-repo", "Creating a private GitHub repo", new ProjectSteps(host.Services, project).GitHubRepositoryAsync, CancellationToken.None);

        var attempt = host.Output.IndexOf("git push -u origin main", StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(0, attempt, host.Output);
        Assert.IsLessThan(host.Output.IndexOf("fatal: unable to access", StringComparison.Ordinal), attempt, host.Output);
    }

    [TestMethod]
    public async Task TheGitHubRepo_Should_SayWhenMainIsntItsDefaultBranch()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        project.GitReady = true;
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("gh", "repo edit", 1, "HTTP 403: Resource not accessible by integration");
        host.Runner.On("gh", "repo view --json url", 0, "https://github.com/contoso-dev/Contoso\n");
        host.Runner.On("gh", "repo view --json defaultBranchRef", 0, "main\n");
        host.Runner.On("gh", "api user", 0, "contoso-dev\n");

        var steps = new ProjectSteps(host.Services, project);

        Assert.AreEqual(StepStatus.Succeeded, (await steps.GitHubRepositoryAsync(_ => { }, CancellationToken.None)).Status);

        host.Runner.On("gh", "repo view --json defaultBranchRef", 0, "master\n");
        var result = await steps.GitHubRepositoryAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status);
        Assert.AreEqual("github.com/contoso-dev/Contoso", result.Detail);
        StringAssert.EndsWith(result.FollowUp, "gh repo edit --default-branch main");
    }

    [TestMethod]
    public async Task TheGitHubRepo_Should_LeaveTheDefaultBranchAloneWhenThePushFails()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        project.GitReady = true;
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("git", "push -u origin main", 1, "fatal: unable to access");
        host.Runner.On("gh", "api user", 0, "contoso-dev\n");

        var result = await new ProjectSteps(host.Services, project).GitHubRepositoryAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Failed, result.Status);
        StringAssert.EndsWith(result.FollowUp, "\ngit push -u origin main\ngh repo edit --default-branch main");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments is ["repo", "edit", ..]));
    }

    [TestMethod]
    public async Task TheGitHubRepo_Should_WaitForTheGitHubCliAndASignIn()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        project.GitReady = true;
        var steps = new ProjectSteps(host.Services, project);

        var missing = await steps.GitHubRepositoryAsync(_ => { }, CancellationToken.None);
        Assert.AreEqual(StepStatus.Failed, missing.Status);

        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("gh", "auth status", 0, "github.contoso.com\n  Logged in to github.contoso.com account jane");
        host.Runner.On("gh", "auth status --hostname github.com", 1, "You are not logged into any accounts on github.com");

        var signedOut = await steps.GitHubRepositoryAsync(_ => { }, CancellationToken.None);
        Assert.AreEqual(StepStatus.Failed, signedOut.Status, "--github-repo asked for it.");
        StringAssert.StartsWith(signedOut.FollowUp, "gh auth login --web\ncd ");
        StringAssert.Contains(signedOut.FollowUp, "gh repo create Contoso --private --source . --remote origin");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments is ["repo", "create", ..]));

        project.GitReady = false;
        var uncommitted = await steps.GitHubRepositoryAsync(_ => { }, CancellationToken.None);
        Assert.AreEqual(StepStatus.Failed, uncommitted.Status);
        StringAssert.Contains(uncommitted.FollowUp, "git init -b main\ngit add -A\n");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public async Task GitHubSignIn_Should_ChangeTheUsersGitSettingsOnlyOnceItSucceeded(int exitCode)
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("gh", "auth login", exitCode);
        host.Runner.On("gh", "auth login --help", 0, "  -c, --clipboard   Copy one-time OAuth device code to clipboard");

        var result = await new ProjectSteps(host.Services, project).GitHubSignInAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(exitCode == 0 ? StepStatus.Succeeded : StepStatus.Warning, result.Status);
        var gh = host.Runner.Calls.Where(c => c.FileName is "gh" && c.Arguments.Contains("--help") is false).ToList();
        CollectionAssert.AreEqual(new[] { "auth login --web --clipboard --git-protocol https --hostname github.com", "auth setup-git --hostname github.com" }[..(exitCode == 0 ? 2 : 1)],
            gh.Select(c => string.Join(' ', c.Arguments)).ToArray());
        Assert.AreEqual("!gh auth git-credential", gh[0].Environment?["GIT_CONFIG_VALUE_0"], "Without gh as git's helper, gh asks whether to make it that, on top of the code.");
    }

    [TestMethod]
    public async Task GitHubSignIn_Should_WorkWithAnOlderGitHubCli()
    {
        using var host = new TestHost();
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.On("gh", "auth login", call => new ProcessResult { ExitCode = call.Arguments.Contains("--clipboard") ? 1 : 0, Output = call.Arguments.Contains("--help") ? "  -w, --web   Open a browser to authenticate" : "" });

        var result = await new ProjectSteps(host.Services, project).GitHubSignInAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, result.Status);
    }

    [TestMethod]
    public async Task GitHubSignIn_Should_ShowTheCodeAndLetEscSkipIt()
    {
        using var host = new TestHost(HostOs.Windows);
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        var stopped = false;
        host.Runner.OnAsync("gh", "auth login", async (spec, ct) =>
        {
            spec.OnOutputLine?.Invoke("! One-time code (AB12-CD34) copied to clipboard");
            spec.OnOutputLine?.Invoke("Open this URL to continue in your web browser: https://github.com/login/device");

            try
            {
                await Task.Delay(Timeout.Infinite, ct);
            }
            finally
            {
                stopped = true;
            }

            return new ProcessResult { ExitCode = 0 };
        });
        host.Runner.On("gh", "auth login --help", 0);

        var result = await new ProjectSteps(host.Services, project) { SkipRequested = _ => Task.CompletedTask }.GitHubSignInAsync(_ => { }, CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, result.Status);
        Assert.IsTrue(stopped, "Skipping stops gh's sign-in.");
        StringAssert.Contains(host.FlatOutput, "AB12-CD34");
        CollectionAssert.AreEqual(new[] { "https://github.com/login/device" }, host.Runner.Detached.SelectMany(d => d.Arguments).Where(a => a.StartsWith("https", StringComparison.Ordinal)).ToArray());
    }

    [TestMethod]
    public async Task GitHubSignIn_Should_ShowTheCodeWhenGhDidntCopyIt()
    {
        using var host = new TestHost(HostOs.Linux);
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("gh", "auth login", spec =>
        {
            spec.OnOutputLine?.Invoke("! First copy your one-time code: AB12-CD34");
            return new ProcessResult { ExitCode = 0 };
        });

        await new ProjectSteps(host.Services, project).GitHubSignInAsync(_ => { }, CancellationToken.None);

        StringAssert.Contains(host.FlatOutput, "AB12-CD34");
        StringAssert.Contains(host.FlatOutput, "https://github.com/login/device");
    }

    [TestMethod]
    public async Task GitHubSignIn_Should_NeedATerminalButNotPrompts()
    {
        using var host = new TestHost(prompter: new ScriptedPrompter());
        var project = CreateFakeProject(host, "Contoso");
        host.Runner.Executables["gh"] = "/usr/bin/gh";
        host.Runner.On("gh", "auth status", 1);
        host.Services.DisablePrompts();

        Assert.IsTrue(await new ProjectSteps(host.Services, project).CanSignInToGitHubAsync(CancellationToken.None));

        host.Runner.On("gh", "auth status", 0);
        Assert.IsFalse(await new ProjectSteps(host.Services, project).CanSignInToGitHubAsync(CancellationToken.None));

        using var noTerminal = new TestHost();
        noTerminal.Runner.Executables["gh"] = "/usr/bin/gh";
        noTerminal.Runner.On("gh", "auth status", 1);
        Assert.IsFalse(await new ProjectSteps(noTerminal.Services, CreateFakeProject(noTerminal, "Contoso")).CanSignInToGitHubAsync(CancellationToken.None));
    }

    private static void WriteAppHost(ProjectContext project, params string[] resources)
    {
        var folder = Directory.CreateDirectory(project.AppHostDirectory).FullName;
        File.WriteAllLines(Path.Combine(folder, "Program.cs"), resources.Select(r => $"builder.AddProject(\"{r}\", \"../{r}.csproj\");"));
    }

    private static void NeedContainers(ProjectContext project)
    {
        File.AppendAllText(Path.Combine(project.AppHostDirectory, "Program.cs"), "var postgres = builder.AddPostgres(\"postgres\");\n");
    }

    private static void WriteServerWeb(ProjectContext project, string urls)
    {
        var web = Directory.CreateDirectory(Path.Combine(project.Directory, "src", "Server", $"{project.Name}.Server.Web")).FullName;
        var properties = Directory.CreateDirectory(Path.Combine(web, "Properties")).FullName;

        File.WriteAllText(Path.Combine(web, $"{project.Name}.Server.Web.csproj"), $"<Project><ItemGroup><ProjectReference Include=\"..\\{project.Name}.Server.Api\\{project.Name}.Server.Api.csproj\" /></ItemGroup></Project>");
        File.WriteAllText(Path.Combine(properties, "launchSettings.json"), $$"""
            {
                // the app's own
                "profiles": {
                    "IIS Express": { "commandName": "IISExpress" },
                    "Web": { "commandName": "Project", "applicationUrl": "{{urls}}" },
                }
            }
            """);
    }

    private static void WriteSolution(ProjectContext project)
    {
        var name = project.Name;
        string[] web = [$"src/Client/{name}.Client.Core/{name}.Client.Core.csproj", $"src/Client/{name}.Client.Web/{name}.Client.Web.csproj", $"src/LandingPage/{name}.LandingPage.Client/{name}.LandingPage.Client.csproj", $"src/LandingPage/{name}.LandingPage.Server/{name}.LandingPage.Server.csproj", $"src/Server/{name}.Server.Api/{name}.Server.Api.csproj", $"src/Server/{name}.Server.Web/{name}.Server.Web.csproj", $"src/Tests/{name}.Tests.csproj", $"src/Workbench/{name}.Workbench.csproj"];
        string[] native = [Platforms.MauiProject(name), Platforms.WindowsProject(name), Platforms.LinuxProject(name)];

        File.WriteAllText(project.Solution, $"""
            <Solution>
              <Folder Name="/Projects/">
            {string.Join(Environment.NewLine, web.Concat(native).Select(p => $"    <Project Path=\"{p}\">{Environment.NewLine}      <Build Solution=\"DebugBlazorServer|*\" Project=\"false\" />{Environment.NewLine}    </Project>"))}
              </Folder>
            </Solution>
            """);
        File.WriteAllText(project.WebSolutionFilter, System.Text.Json.JsonSerializer.Serialize(new { solution = new { path = Path.GetFileName(project.Solution), projects = web.Select(p => p.Replace('/', '\\')) } }));
    }

    private static List<string> DotnetCommands(TestHost host) => [.. host.Runner.Calls.Where(c => c.FileName is "dotnet").Select(c => string.Join(' ', c.Arguments))];

    private static string WebWorkloadCheck(ProjectContext project) => string.Join(' ', Workloads.Arguments(project.WebProjects.Single(), "Configuration=Release"));

    private static void WriteRecommendations(ProjectContext project, params string[] extensions)
    {
        var folder = Directory.CreateDirectory(Path.Combine(project.Directory, ".vscode")).FullName;
        var list = string.Join(", ", extensions.Select(e => $"\"{e}\""));
        File.WriteAllText(Path.Combine(folder, "extensions.json"), "{\n    // the project's picks\n    \"recommendations\": [ " + list + ", ],\n}\n");
    }

    private static ProjectContext CreateFakeProject(TestHost host, string name, TemplateSelection? template = null)
    {
        var directory = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, name)).FullName;
        File.WriteAllText(Path.Combine(directory, $"{name}.slnx"), "<Solution />");
        File.WriteAllText(Path.Combine(directory, $"{name}.Web.slnf"), "{}");

        var core = Directory.CreateDirectory(Path.Combine(directory, "src", "Client", $"{name}.Client.Core")).FullName;
        File.WriteAllText(Path.Combine(core, $"{name}.Client.Core.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

        var web = Directory.CreateDirectory(Path.Combine(directory, "src", "Client", $"{name}.Client.Web")).FullName;
        File.WriteAllText(Path.Combine(web, $"{name}.Client.Web.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk.BlazorWebAssembly\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

        var api = Directory.CreateDirectory(Path.Combine(directory, "src", "Server", $"{name}.Server.Api")).FullName;
        File.WriteAllText(Path.Combine(api, $"{name}.Server.Api.csproj"), "<Project><ItemGroup><PackageReference Include=\"Microsoft.EntityFrameworkCore.Sqlite\" /><PackageReference Include=\"Npgsql.EntityFrameworkCore.PostgreSQL\" /></ItemGroup></Project>");

        File.WriteAllText(Path.Combine(directory, "src", "Directory.Packages.props"), """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.12" />
              </ItemGroup>
            </Project>
            """);

        return new ProjectContext { Name = name, Directory = directory, Platforms = new HashSet<Platform> { Platform.Web }, Template = template };
    }

    private static Dictionary<string, string> RealPath() => new() { ["PATH"] = Environment.GetEnvironmentVariable("PATH") ?? "" };

    private static Task<bool> GitAvailableAsync() => GitIdentity.GitAvailableAsync();

    private static string TemplateDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && Directory.Exists(Path.Combine(directory.FullName, "src", "Boilerplate", "Bit.Boilerplate", ".github", "workflows")) is false)
        {
            directory = directory.Parent;
        }

        Assert.IsNotNull(directory);
        return Path.Combine(directory.FullName, "src", "Boilerplate", "Bit.Boilerplate");
    }
}
