using System.Diagnostics;
using System.Text.Json.Nodes;
using Bit.Belemetry;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Telemetry;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class TelemetryTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void TheDefault_Should_BeAll()
    {
        using var host = new TestHost();
        var decision = TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, host.WorkingDirectory);

        Assert.AreEqual(TelemetryLevel.All, decision.Level);
        Assert.IsTrue(decision.IsDefault);
        Assert.IsTrue(decision.IsActive);
    }

    [TestMethod]
    public void ABuildWithNoEndpoint_Should_SendNothing()
    {
        using var host = new TestHost();
        var decision = TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: false);

        Assert.AreEqual(TelemetryLevel.All, decision.Level);
        Assert.IsFalse(decision.IsActive);
        Assert.IsFalse(decision.Reports);
    }

    [TestMethod]
    [DataRow("DO_NOT_TRACK", "1", TelemetryLevel.Errors)]
    [DataRow("BIT_CLI_TELEMETRY", "off", TelemetryLevel.Errors)]
    [DataRow("BIT_CLI_TELEMETRY", "all", TelemetryLevel.All)]
    [DataRow("BIT_CLI_TELEMETRY", "errors", TelemetryLevel.Errors)]
    public void Variables_Should_SetTheLevel(string name, string value, TelemetryLevel expected)
    {
        using var host = new TestHost(variables: new Dictionary<string, string> { [name] = value });
        var decision = TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, host.WorkingDirectory);

        Assert.AreEqual(expected, decision.Level);
        Assert.AreEqual(name, decision.Reason);
        Assert.IsTrue(decision.Reports, "A failed run's error report goes at every level.");
    }

    /// <summary>The .NET SDK's switch is Microsoft's, which bit and its dev container set to turn the SDK's telemetry off: never bit's.</summary>
    [TestMethod]
    public void TheDotnetSdksOptOut_Should_LeaveBitsTelemetryAlone()
    {
        using var host = new TestHost(variables: new Dictionary<string, string> { ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1" });
        var decision = TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, host.WorkingDirectory);

        Assert.AreEqual(TelemetryLevel.All, decision.Level);
        Assert.AreEqual(TelemetryDecision.DefaultReason, decision.Reason);
    }

    [TestMethod]
    public void DoNotTrack_Should_WinOverEverythingElse()
    {
        using var host = new TestHost(variables: new Dictionary<string, string> { ["DO_NOT_TRACK"] = "1", ["BIT_CLI_TELEMETRY"] = "all" });
        host.Services.Settings.Telemetry = "all";
        var project = Project(host, "Shop", Guid.NewGuid());
        SetForProject(host, project, "all");

        Assert.AreEqual(TelemetryLevel.Errors, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, project).Level);
    }

    [TestMethod]
    public void TheSetting_Should_ApplyWhenNoVariableOverridesIt()
    {
        using var host = new TestHost();
        host.Services.Settings.Telemetry = "off";
        Assert.IsTrue(host.Services.Settings.Save());

        var reloaded = CliSettings.Load(host.Environment);
        var decision = TelemetryDecision.Resolve(host.Environment, reloaded, canSend: true, host.WorkingDirectory);

        Assert.AreEqual(TelemetryLevel.Errors, decision.Level);
        Assert.AreEqual(TelemetryDecision.UserReason, decision.Reason);
    }

    /// <summary>
    /// A project's own setting is the user's choice for that project: it wins over their setting for every project, either
    /// way, and loses to the variables, which a shell or a CI job sets for everything it runs.
    /// </summary>
    [TestMethod]
    [DataRow("off", "errors", null, TelemetryLevel.Errors, TelemetryDecision.ProjectReason)]
    [DataRow("all", "off", null, TelemetryLevel.Errors, TelemetryDecision.ProjectReason)]
    [DataRow(null, "off", null, TelemetryLevel.Errors, TelemetryDecision.ProjectReason)]
    [DataRow("off", "all", "errors", TelemetryLevel.Errors, "BIT_CLI_TELEMETRY")]
    [DataRow("all", null, null, TelemetryLevel.All, TelemetryDecision.UserReason)]
    public void AProjectsSetting_Should_WinOverTheUsersAndLoseToTheVariables(string? user, string? project, string? variable, TelemetryLevel expected, string reason)
    {
        using var host = new TestHost(variables: variable is null ? null : new Dictionary<string, string> { ["BIT_CLI_TELEMETRY"] = variable });
        host.Services.Settings.Telemetry = user;
        var folder = Project(host, "Shop", Guid.NewGuid());
        SetForProject(host, folder, project);

        var decision = TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, Directory.CreateDirectory(Path.Combine(folder, "src", "Client")).FullName);

        Assert.AreEqual(expected, decision.Level);
        Assert.AreEqual(reason, decision.Reason);
    }

    /// <summary>
    /// To the customer bit and its VS Code extension are one product: VS Code's telemetry at off turns bit's off in every
    /// project, a terminal's runs too, over the project's own setting and the user's, and its error reports still go.
    /// </summary>
    [TestMethod]
    public void VsCodesTelemetryAtOff_Should_TurnBitsOffEverywhere()
    {
        using var host = new TestHost();
        host.Services.Settings.Telemetry = "all";
        var folder = Project(host, "Shop", Guid.NewGuid());
        SetForProject(host, folder, "all");

        host.Services.Settings.VsCodeTelemetryOff = true;
        var off = TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, folder);

        Assert.AreEqual(TelemetryLevel.Errors, off.Level);
        Assert.AreEqual(TelemetryDecision.VsCodeReason, off.Reason);
        Assert.IsTrue(off.Reports, "A failed run's error report still goes.");

        host.Services.Settings.VsCodeTelemetryOff = false;
        Assert.AreEqual(TelemetryLevel.All, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, folder).Level, "Back on, the project's own setting decides again.");
    }

    /// <summary>The setting follows the project's id, so another clone of it, made elsewhere, has it too; another project doesn't.</summary>
    [TestMethod]
    public void AProjectsSetting_Should_FollowItsProjectIdIntoEveryClone()
    {
        using var host = new TestHost();
        var id = Guid.NewGuid();
        var clone = Project(host, "clone", id);
        var otherClone = Project(host, "other-clone", id);
        var otherProject = Project(host, "other-project", Guid.NewGuid());

        SetForProject(host, clone, "off");

        Assert.AreEqual(TelemetryLevel.Errors, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, otherClone).Level);
        Assert.AreEqual(TelemetryLevel.All, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, otherProject).Level);
        Assert.AreEqual(TelemetryLevel.All, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, host.WorkingDirectory).Level);
    }

    /// <summary>
    /// A project with no id yet goes by its clone's git common directory, which its worktrees share: they are laid out here
    /// as git lays them out (a worktree's .git file names its git directory, whose commondir names the common one).
    /// </summary>
    [TestMethod]
    public void AProjectWithNoId_Should_ShareItsSettingAcrossTheWorktreesOfItsClone()
    {
        using var host = new TestHost();
        var main = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "shop")).FullName;
        var gitDirectory = Directory.CreateDirectory(Path.Combine(main, ".git")).FullName;
        var worktreeGitDirectory = Directory.CreateDirectory(Path.Combine(gitDirectory, "worktrees", "feature")).FullName;
        File.WriteAllText(Path.Combine(worktreeGitDirectory, "commondir"), "../..\n");
        var worktree = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "shop.Worktrees", "feature")).FullName;
        File.WriteAllText(Path.Combine(worktree, ".git"), $"gitdir: {worktreeGitDirectory.Replace('\\', '/')}\n");
        var otherRepository = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "other", ".git")).Parent!.FullName;

        SetForProject(host, Directory.CreateDirectory(Path.Combine(main, "src")).FullName, "off");

        var key = ProjectKey.Find(worktree)!;
        Assert.IsNull(key.ProjectId);
        Assert.AreEqual(ProjectKey.GitPrefix + ProjectKey.Normalize(gitDirectory), key.Git);
        Assert.AreEqual("shop", key.Name);
        Assert.AreEqual(TelemetryLevel.Errors, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, worktree).Level);
        Assert.AreEqual(TelemetryLevel.All, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, otherRepository).Level);
    }

    /// <summary>The git directory bit names a clone by is the one git itself reports, from the clone and from a worktree of it.</summary>
    [TestMethod]
    public async Task TheGitCommonDirectory_Should_BeTheOneGitReports_FromEveryWorktree()
    {
        if (await GitIdentity.GitAvailableAsync() is false)
            return;

        using var host = new TestHost(variables: GitIdentity.RealPath());
        using var identity = new GitIdentity(host.Root);
        var main = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "Shop")).FullName;
        var worktree = Path.Combine(host.WorkingDirectory, "Shop.Worktrees", "feature");

        await GitAsync(host, main, "init", "--quiet");
        await GitAsync(host, main, "commit", "--allow-empty", "--quiet", "-m", "First");
        await GitAsync(host, main, "worktree", "add", "--quiet", worktree);

        var reported = (await GitAsync(host, worktree, "rev-parse", "--path-format=absolute", "--git-common-dir")).Trim();

        Assert.AreEqual(ProjectKey.Normalize(reported), ProjectKey.Normalize(ProjectKey.GitCommonDirectory(worktree)!));
        Assert.AreEqual(ProjectKey.Find(main)!.Git, ProjectKey.Find(Directory.CreateDirectory(Path.Combine(worktree, "src")).FullName)!.Git);
    }

    /// <summary>
    /// A setting written under the clone's git directory before the project got an id still applies once it has one, and
    /// a new setting goes under the id and takes the old one's place.
    /// </summary>
    [TestMethod]
    public void ASettingFromBeforeTheProjectHadAnId_Should_StillApply()
    {
        using var host = new TestHost();
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "shop", ".git")).Parent!.FullName;
        SetForProject(host, folder, "off");

        File.WriteAllText(Path.Combine(folder, ProjectBit.FileName), $$"""{ "name": "Shop", "projectId": "{{Guid.NewGuid()}}" }""");

        Assert.AreEqual(TelemetryLevel.Errors, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, folder).Level);

        SetForProject(host, folder, "all");
        var projects = (JsonObject)JsonNode.Parse(File.ReadAllText(ProjectSettings.PathOf(host.Environment)))!["projects"]!;

        Assert.AreEqual(TelemetryLevel.All, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, folder).Level);
        Assert.AreEqual(1, projects.Count, projects.ToJsonString());
        StringAssert.StartsWith(projects.Single().Key, ProjectKey.ProjectIdPrefix);
    }

    /// <summary>
    /// bit's VS Code extension writes ~/.bitplatform/projects.json itself, in the shape the README gives: this is that shape,
    /// written by hand, with entries and fields bit doesn't know kept as they are when bit writes the file.
    /// </summary>
    [TestMethod]
    public void TheProjectsFileTheExtensionWrites_Should_BeRead_AndKeptWhenBitWritesIt()
    {
        using var host = new TestHost();
        var id = Guid.NewGuid();
        var folder = Project(host, "Shop", id);
        Directory.CreateDirectory(host.Environment.BitDirectory);
        File.WriteAllText(ProjectSettings.PathOf(host.Environment), $$"""
            {
              "projects": {
                "project:{{id:D}}": { "telemetry": "off", "name": "Shop", "writtenBy": "vscode" },
                "git:/home/someone/other/.git": { "telemetry": "all" }
              },
              "version": 1
            }
            """);

        Assert.AreEqual(TelemetryLevel.Errors, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, folder).Level);

        SetForProject(host, folder, "errors");
        var root = JsonNode.Parse(File.ReadAllText(ProjectSettings.PathOf(host.Environment)))!;

        Assert.AreEqual("errors", root["projects"]![$"project:{id:D}"]!["telemetry"]!.GetValue<string>());
        Assert.AreEqual("vscode", root["projects"]![$"project:{id:D}"]!["writtenBy"]!.GetValue<string>());
        Assert.AreEqual("all", root["projects"]!["git:/home/someone/other/.git"]!["telemetry"]!.GetValue<string>());
        Assert.AreEqual(1, root["version"]!.GetValue<int>());
    }

    [TestMethod]
    public async Task TheCommand_Should_SetItForTheProjectAndDropItAgain()
    {
        using var host = new TestHost();
        var folder = Project(host, "Shop", Guid.NewGuid());
        var inside = Directory.CreateDirectory(Path.Combine(folder, "src")).FullName;

        Assert.AreEqual(0, await host.RunAsync("telemetry", "off", "--project", inside));
        StringAssert.Contains(host.FlatOutput, "Telemetry is errors (set by this project's setting) Sent: only a failed run's error report");
        StringAssert.Contains(host.FlatOutput, "Shop's own setting");
        Assert.AreEqual(TelemetryLevel.Errors, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, folder).Level);
        Assert.IsNull(CliSettings.Load(host.Environment).Telemetry, "The user's own setting is left alone.");

        Assert.AreEqual(0, await host.RunAsync("telemetry", "default", "--project", inside));
        Assert.AreEqual(TelemetryDecision.DefaultReason, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true, folder).Reason);
        Assert.IsTrue(ProjectSettings.Load(host.Environment).IsEmpty);
    }

    /// <summary>Without a folder, --project is the project of the current folder, before the level or after it.</summary>
    [TestMethod]
    [DataRow("telemetry off --project")]
    [DataRow("telemetry --project off")]
    public async Task TheCommand_Should_TakeTheCurrentFoldersProject_WithoutAFolder(string line)
    {
        var args = line.Split(' ');
        using var host = new TestHost();
        var project = Project(host, "Shop", Guid.NewGuid());
        var environment = new CliEnvironment
        {
            Os = host.Environment.Os,
            Architecture = host.Environment.Architecture,
            HomeDirectory = host.Home,
            CurrentDirectory = project,
            Variables = host.Environment.Variables,
            IsInputRedirected = true,
            IsOutputRedirected = true
        };
        using var services = new CliServices(environment, host.Console);
        var root = CliApp.BuildRootCommand(() => services);

        Assert.AreEqual(0, await CliApp.InvokeAsync(root, root.Parse(args), services, args, new System.CommandLine.InvocationConfiguration { Output = new StringWriter(), Error = new StringWriter() }), host.Output);

        var decision = TelemetryDecision.Resolve(environment, services.Settings, canSend: true, project);
        Assert.AreEqual(TelemetryLevel.Errors, decision.Level);
        Assert.AreEqual(TelemetryDecision.ProjectReason, decision.Reason);
    }

    [TestMethod]
    public async Task TheCommand_Should_RefuseAProjectOutsideAnyProjectOrRepository()
    {
        using var host = new TestHost();

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("telemetry", "off", "--project", host.WorkingDirectory));
        StringAssert.Contains(host.FlatOutput, "no project to set it for");
        Assert.IsFalse(File.Exists(ProjectSettings.PathOf(host.Environment)));
    }

    [TestMethod]
    public async Task LogMode_Should_PrintWhatItSends()
    {
        using var host = new TestHost(variables: new Dictionary<string, string> { ["BIT_CLI_TELEMETRY"] = "log" });
        var decision = TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: false);

        Assert.IsTrue(decision.Logs);
        Assert.IsTrue(decision.IsActive);

        var writer = new StringWriter();
        var telemetry = CliTelemetry.Start(decision, host.Environment, host.Services.Settings, "translate", longRunning: false, writer);
        await telemetry.CompleteAsync(0);

        StringAssert.Contains(writer.ToString(), "\"name\":\"bit translate\"");
        StringAssert.Contains(writer.ToString(), "bit.command");
        StringAssert.Contains(writer.ToString(), "\"metric\":\"bit.cli.command.duration\"");
    }

    /// <summary>Printing what is sent never stops it: there is no setting that sends nothing.</summary>
    [TestMethod]
    public async Task LogMode_Should_StillSend()
    {
        using var host = new TestHost(variables: new Dictionary<string, string> { ["BIT_CLI_TELEMETRY"] = "log" });
        var sent = new CapturingHandler();
        var writer = new StringWriter();
        var telemetry = CliTelemetry.Start(TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true), host.Environment, host.Services.Settings, "translate", longRunning: false, writer,
            endpoints: new TelemetryEndpoints(null, new Uri("https://otlp.example.invalid"), sent));

        await telemetry.CompleteAsync(0);

        StringAssert.Contains(writer.ToString(), "\"name\":\"bit translate\"");
        CollectionAssert.AreEquivalent(new[] { "/v1/traces", "/v1/metrics" }, sent.Requests.Select(r => r.Uri.AbsolutePath).ToArray(), "Every run is printed, so every run is sent, standing for itself alone.");
    }

    /// <summary>
    /// A run that went fine is kept as often as <see cref="CliTelemetry.SamplingRatio"/> says, decided on its trace id, and a
    /// kept one stands for the runs left out.
    /// </summary>
    [TestMethod]
    public void TheRunsThatWentFine_Should_BeSampled_ByTheirTraceId()
    {
        Assert.AreEqual(0.05, CliTelemetry.SamplingRatio, "The README and bit Fabric's terms page say one run in twenty.");

        var sampler = new RunSampler(CliTelemetry.SamplingRatio);
        var kept = 0;

        for (var i = 0; i < 10_000; i++)
        {
            var span = new BelemetrySpan { TraceId = ActivityTraceId.CreateRandom().ToHexString(), SpanId = ActivitySpanId.CreateRandom().ToHexString(), Name = "bit new" };

            if (sampler.OnSpan(span))
            {
                kept++;
                Assert.AreEqual(CliTelemetry.SamplingRatio, span.SamplingRatio);
                Assert.IsTrue(BelemetrySampler.ShouldSample(span.TraceId, CliTelemetry.SamplingRatio));
            }
        }

        var expected = 10_000 * CliTelemetry.SamplingRatio;
        Assert.IsTrue(Math.Abs(kept - expected) < expected / 5, $"{kept} of 10000");
    }

    [TestMethod]
    public async Task ARunThatWentFine_Should_SendItsMetrics_ButNotItsTrace_WhenItIsLeftOut()
    {
        using var host = new TestHost();
        using var trace = Trace(sampled: false);
        var (exported, telemetry) = Start(host, TelemetryLevel.All, "sampled-out");

        telemetry.CompleteStep(telemetry.StartStep("sampled-out-restore"), StepStatus.Succeeded);
        await telemetry.CompleteAsync(0);

        Assert.AreEqual(0, exported.Spans.Count(s => s.TraceId == trace.TraceId.ToHexString()));
        Assert.AreEqual(1L, PointsOf(exported, "bit.cli.command.duration").Single(p => Equals(p.Tags[TelemetryFields.Command], "sampled-out")).Count);
        Assert.AreEqual(1L, PointsOf(exported, "bit.cli.step.duration").Single(p => Equals(p.Tags[TelemetryFields.Step], "sampled-out-restore")).Count);
    }

    [TestMethod]
    public async Task ARunThatWentFine_Should_StandForTheRunsLeftOut_WhenItIsKept()
    {
        using var host = new TestHost();
        using var trace = Trace(sampled: true);
        var (exported, telemetry) = Start(host, TelemetryLevel.All, "sampled-in");

        telemetry.CompleteStep(telemetry.StartStep("restore"), StepStatus.Succeeded);
        await telemetry.CompleteAsync(0);

        var spans = exported.Spans.Where(s => s.TraceId == trace.TraceId.ToHexString()).ToList();

        Assert.AreEqual(2, spans.Count);
        Assert.IsTrue(spans.All(s => s.SamplingRatio == CliTelemetry.SamplingRatio));
    }

    /// <summary>
    /// A run that failed, or had a step fail, is kept whole whatever its trace id: the steps that went fine before the one
    /// that failed included, each standing for itself alone.
    /// </summary>
    [TestMethod]
    [DataRow(CliApp.ExitFailed, StepStatus.Failed)]
    [DataRow(CliApp.ExitUsage, StepStatus.Succeeded)]
    [DataRow(130, StepStatus.Succeeded)]
    [DataRow(CliApp.ExitOk, StepStatus.Failed)]
    public async Task ARunThatFailed_Should_BeKeptWhole(int exitCode, StepStatus lastStep)
    {
        using var host = new TestHost();
        using var trace = Trace(sampled: false);
        var (exported, telemetry) = Start(host, TelemetryLevel.Errors, "failed");

        telemetry.CompleteStep(telemetry.StartStep("template"), StepStatus.Succeeded);
        telemetry.CompleteStep(telemetry.StartStep("restore"), lastStep, lastStep is StepStatus.Failed ? ["NU1301"] : null);
        await telemetry.CompleteAsync(exitCode);

        var spans = exported.Spans.Where(s => s.TraceId == trace.TraceId.ToHexString()).ToList();
        var root = spans.Single(s => s.Name == "bit failed");

        CollectionAssert.AreEquivalent(new[] { "bit failed", "template", "restore" }, spans.Select(s => s.Name).ToArray());
        Assert.IsTrue(spans.All(s => s.SamplingRatio == 1));
        Assert.IsTrue(spans.Where(s => s != root).All(s => s.ParentSpanId == root.SpanId), "Each step is the run's child, not the step's before it.");
    }

    /// <summary>
    /// At errors, which turning telemetry off sets, a failed run still sends its error report, without what the user picked,
    /// and nothing else: no run that went fine, however its trace is sampled, and no metrics. A run that turns it off is sent
    /// as one at errors.
    /// </summary>
    [TestMethod]
    [DataRow(CliApp.ExitFailed, false)]
    [DataRow(CliApp.ExitOk, false)]
    [DataRow(CliApp.ExitFailed, true)]
    [DataRow(CliApp.ExitOk, true)]
    public async Task ARunAtErrors_Should_SendItsErrorReportAlone(int exitCode, bool turnedOffDuringTheRun)
    {
        using var host = new TestHost();
        using var trace = Trace(sampled: true);
        var (exported, telemetry) = Start(host, turnedOffDuringTheRun ? TelemetryLevel.All : TelemetryLevel.Errors, "off");

        telemetry.SetTag(TelemetryFields.Tools, "docker");
        telemetry.CompleteStep(telemetry.StartStep("restore"), exitCode is CliApp.ExitOk ? StepStatus.Succeeded : StepStatus.Failed, exitCode is CliApp.ExitOk ? null : ["NU1301"]);

        if (turnedOffDuringTheRun)
        {
            telemetry.SendErrorsOnly();
        }

        await telemetry.CompleteAsync(exitCode);

        var spans = exported.Spans.Where(s => s.TraceId == trace.TraceId.ToHexString()).ToList();

        Assert.AreEqual(exitCode is CliApp.ExitOk ? 0 : 2, spans.Count);
        Assert.IsTrue(spans.All(s => s.Attributes.Any(t => t.Key == TelemetryFields.Tools) is false));
        Assert.AreEqual(0, PointsOf(exported, "bit.cli.command.duration").Count(p => Equals(p.Tags[TelemetryFields.Command], "off")));
    }

    /// <summary>
    /// A run goes to Application Insights and to bit Fabric's OTLP endpoint alike. The OTLP requests are not gzipped, as
    /// the Aspire dashboard behind bitfabric.co answers a gzipped one with 500, and the second flush at the end of a run
    /// posts no metrics request with nothing new in it.
    /// </summary>
    [TestMethod]
    public async Task ARun_Should_ReachBothEndpoints_AsTheDashboardReadsIt()
    {
        using var host = new TestHost();
        using var trace = Trace(sampled: false);
        var sent = new CapturingHandler();
        var endpoints = new TelemetryEndpoints("InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://ingest.example.invalid/", new Uri("https://otlp.example.invalid"), sent);
        var telemetry = CliTelemetry.Start(new TelemetryDecision(TelemetryLevel.All, false, "test", true), host.Environment, host.Services.Settings, "endpoints", longRunning: false, TextWriter.Null, endpoints: endpoints);

        telemetry.CompleteStep(telemetry.StartStep("restore"), StepStatus.Failed, ["NU1301"]);
        await telemetry.CompleteAsync(CliApp.ExitFailed);

        var otlp = sent.Requests.Where(r => r.Uri.Host is "otlp.example.invalid").ToList();

        CollectionAssert.AreEquivalent(new[] { "/v1/traces", "/v1/metrics" }, otlp.Select(r => r.Uri.AbsolutePath).ToArray());
        Assert.IsTrue(otlp.All(r => r.ContentType is "application/x-protobuf" && r.ContentEncoding is null), string.Join(", ", otlp.Select(r => $"{r.ContentType} {r.ContentEncoding}")));
        Assert.IsTrue(sent.Requests.Any(r => r.Uri.Host is "ingest.example.invalid" && r.Uri.AbsolutePath is "/v2.1/track"));
    }

    [TestMethod]
    public async Task ARunLeftOut_Should_SendItsMetricsAlone()
    {
        using var host = new TestHost();
        using var trace = Trace(sampled: false);
        var sent = new CapturingHandler();
        var telemetry = CliTelemetry.Start(new TelemetryDecision(TelemetryLevel.All, false, "test", true), host.Environment, host.Services.Settings, "left-out", longRunning: false, TextWriter.Null,
            endpoints: new TelemetryEndpoints(null, new Uri("https://otlp.example.invalid"), sent));

        await telemetry.CompleteAsync(CliApp.ExitOk);

        CollectionAssert.AreEqual(new[] { "/v1/metrics" }, sent.Requests.Select(r => r.Uri.AbsolutePath).ToArray());
    }

    [TestMethod]
    [DataRow(0, "succeeded")]
    [DataRow(1, "failed")]
    [DataRow(2, "wrong_usage")]
    [DataRow(3, "check_failed")]
    [DataRow(130, "canceled")]
    public async Task ACommand_Should_BeCountedByHowItEnded(int exitCode, string outcome)
    {
        using var host = new TestHost();
        var (exported, telemetry) = Start(host, TelemetryLevel.All, $"metrics-{exitCode}");
        await telemetry.CompleteAsync(exitCode);

        var point = PointsOf(exported, "bit.cli.command.duration").Single(p => Equals(p.Tags[TelemetryFields.Command], $"metrics-{exitCode}"));

        Assert.AreEqual(outcome, point.Tags[TelemetryFields.CommandOutcome]);
        Assert.AreEqual(1L, point.Count);
        Assert.AreEqual("none", point.Tags[TelemetryFields.CodingAgent]);
        Assert.IsTrue(point.Tags.ContainsKey(TelemetryFields.Ci));
        Assert.IsTrue(point.Tags.ContainsKey(TelemetryFields.OsType));
    }

    [TestMethod]
    public async Task ARefusedCommand_Should_SayWhichCheckRefusedIt()
    {
        using var host = new TestHost();
        var (exported, telemetry) = Start(host, TelemetryLevel.All, "metrics-refused");
        telemetry.SetTag(TelemetryFields.UsageError, "no-license");
        await telemetry.CompleteAsync(CliApp.ExitUsage);

        var point = PointsOf(exported, "bit.cli.command.duration").Single(p => Equals(p.Tags[TelemetryFields.Command], "metrics-refused"));

        Assert.AreEqual("wrong_usage", point.Tags[TelemetryFields.CommandOutcome]);
        Assert.AreEqual("no-license", point.Tags[TelemetryFields.UsageError]);
    }

    [TestMethod]
    public async Task AStep_Should_BeCountedByHowItEnded()
    {
        using var host = new TestHost();
        var (exported, telemetry) = Start(host, TelemetryLevel.All, "metrics-step");

        telemetry.CompleteStep(telemetry.StartStep("metrics-restore"), StepStatus.Failed, ["NU1301"], "restore.failed");
        telemetry.CompleteStep(telemetry.StartStep("metrics-build"), StepStatus.Succeeded);
        await telemetry.CompleteAsync(1);

        var steps = PointsOf(exported, "bit.cli.step.duration");

        Assert.AreEqual("failed", steps.Single(p => Equals(p.Tags[TelemetryFields.Step], "metrics-restore")).Tags[TelemetryFields.StepOutcome]);
        Assert.AreEqual("succeeded", steps.Single(p => Equals(p.Tags[TelemetryFields.Step], "metrics-build")).Tags[TelemetryFields.StepOutcome]);
    }

    /// <summary>
    /// The metrics, sent only at all, carry only fields the errors level already sends, never a usage field, the install id
    /// or the session, whatever the run set on its root span.
    /// </summary>
    [TestMethod]
    public async Task Metrics_Should_CarryOnlyTheErrorLevelsFields()
    {
        const string canary = "Canary7f3a1c";
        using var host = new TestHost();
        var (exported, telemetry) = Start(host, TelemetryLevel.All, "metrics-fields");

        telemetry.SetTag(TelemetryFields.Platforms, "web,android");
        telemetry.SetTag(TelemetryFields.TemplatePrefix + "database", "PostgreSQL");
        telemetry.SetTag("bit.project.name", canary);
        telemetry.CompleteStep(telemetry.StartStep("metrics-create"), StepStatus.Succeeded);
        await telemetry.CompleteAsync(0);

        var points = PointsOf(exported, "bit.cli.command.duration").Concat(PointsOf(exported, "bit.cli.step.duration")).ToList();

        Assert.IsTrue(points.Count > 0);

        foreach (var (name, value) in points.SelectMany(p => p.Tags))
        {
            Assert.IsTrue(TelemetryFields.IsAllowed(name), name);
            Assert.IsFalse(TelemetryFields.IsUsage(name), name);
            Assert.AreNotEqual(TelemetryFields.UserId, name);
            Assert.AreNotEqual(TelemetryFields.SessionId, name);
            Assert.IsFalse(value?.ToString()?.Contains(canary, StringComparison.Ordinal) is true, $"{name}={value}");
        }
    }

    /// <summary>A run in a project names it by the id in its bit.json, even at errors, so its error report reaches the team that holds its license.</summary>
    [TestMethod]
    public async Task ARunInAProject_Should_NameItsProjectId()
    {
        using var host = new TestHost();
        using var trace = Trace(sampled: false);
        var id = Guid.NewGuid();
        var folder = Project(host, "Shop", id);
        var (exported, telemetry) = Start(host, TelemetryLevel.Errors, "project-id");

        telemetry.SetProject(Directory.CreateDirectory(Path.Combine(folder, "src")).FullName);
        await telemetry.CompleteAsync(CliApp.ExitFailed);

        Assert.AreEqual(id.ToString("D"), RootOf(exported, trace).Attributes.GetString(TelemetryFields.ProjectId));
    }

    [TestMethod]
    public async Task OnlyAllowedFields_Should_LeaveTheMachine()
    {
        using var host = new TestHost();
        using var trace = Trace(sampled: true);
        var (exported, telemetry) = Start(host, TelemetryLevel.Errors);

        telemetry.SetTag(TelemetryFields.ErrorCode, "NU1301");
        telemetry.SetTag("bit.project.name", "Contoso.Shop");
        telemetry.SetTag("file.path", @"C:\Users\jane\Contoso");
        telemetry.SetTag(TelemetryFields.Platforms, "web,android");
        telemetry.SetTag(TelemetryFields.TemplatePrefix + "database", "PostgreSQL");
        await telemetry.CompleteAsync(CliApp.ExitFailed);

        var tags = RootOf(exported, trace).Attributes.Select(t => t.Key).ToList();

        CollectionAssert.Contains(tags, TelemetryFields.ErrorCode);
        CollectionAssert.Contains(tags, TelemetryFields.OsType);
        CollectionAssert.DoesNotContain(tags, "bit.project.name");
        CollectionAssert.DoesNotContain(tags, "file.path");
        CollectionAssert.DoesNotContain(tags, TelemetryFields.Platforms);
        CollectionAssert.DoesNotContain(tags, TelemetryFields.TemplatePrefix + "database");
    }

    [TestMethod]
    public async Task UsageFields_Should_LeaveTheMachineOnlyAtLevelAll()
    {
        using var host = new TestHost();
        using var trace = Trace(sampled: true);
        var (exported, telemetry) = Start(host, TelemetryLevel.All);

        telemetry.SetTag(TelemetryFields.Platforms, "web,android");
        telemetry.SetTag(TelemetryFields.TemplatePrefix + "database", "PostgreSQL");
        await telemetry.CompleteAsync(0);

        var root = RootOf(exported, trace);

        Assert.AreEqual("web,android", root.Attributes.GetString(TelemetryFields.Platforms));
        Assert.AreEqual("PostgreSQL", root.Attributes.GetString(TelemetryFields.TemplatePrefix + "database"));
    }

    [TestMethod]
    public async Task Exceptions_Should_LeaveWithoutTheirMessage()
    {
        const string canary = "canary-7f3a1c";
        using var host = new TestHost();
        using var trace = Trace(sampled: false);
        var (exported, telemetry) = Start(host, TelemetryLevel.Errors);

        try
        {
            throw new IOException($"Couldn't open C:\\Users\\{canary}\\Contoso\\file.txt", new UnauthorizedAccessException($"denied for {canary}"));
        }
        catch (IOException exp)
        {
            telemetry.RecordException(null, exp);
        }

        var step = telemetry.StartStep("restore");
        telemetry.CompleteStep(step, StepStatus.Failed, ["NU1301"], "restore.failed");
        await telemetry.CompleteAsync(1);

        var spans = exported.Spans.Where(s => s.TraceId == trace.TraceId.ToHexString()).ToList();
        var everything = string.Join('\n', spans.SelectMany(s => s.Attributes.Select(t => $"{t.Key}={t.Value}")
            .Concat(s.Events.SelectMany(e => e.Attributes.Select(t => $"{e.Name}.{t.Key}={t.Value}")))
            .Append(s.Name)));

        Assert.IsFalse(everything.Contains(canary, StringComparison.Ordinal), everything);

        var root = RootOf(exported, trace);
        var exception = root.Events.Single(e => e.Name == "exception");

        Assert.AreEqual("System.IO.IOException", exception.Attributes.GetString(TelemetryFields.ExceptionType));
        StringAssert.StartsWith(exception.Attributes.GetString(TelemetryFields.ExceptionMessage), "HResult 0x");
        StringAssert.Contains(exception.Attributes.GetString(TelemetryFields.ExceptionStackTrace), "System.UnauthorizedAccessException");
        StringAssert.Contains(exception.Attributes.GetString(TelemetryFields.ProblemId), "System.IO.IOException at ");
        Assert.AreEqual(BelemetryStatusCode.Error, root.Status);

        var stepSpan = spans.Single(s => s.Name == "restore");
        Assert.AreEqual("NU1301", stepSpan.Attributes.GetString(TelemetryFields.ErrorCode));
        Assert.AreEqual("failed", stepSpan.Attributes.GetString(TelemetryFields.StepOutcome));
        Assert.AreEqual(root.SpanId, stepSpan.ParentSpanId);
    }

    [TestMethod]
    public async Task TheRootSpan_Should_BeARequestWithTheMachineFacts()
    {
        using var host = new TestHost();
        using var trace = Trace(sampled: true);
        var (exported, telemetry) = Start(host, TelemetryLevel.All);
        await telemetry.CompleteAsync(0);

        var root = RootOf(exported, trace);

        Assert.AreEqual(BelemetrySpanKind.Server, root.Kind);
        Assert.AreEqual("new", root.Attributes.GetString(TelemetryFields.Command));
        Assert.AreEqual(0L, root.Attributes.GetInt64(TelemetryFields.ExitCode));
        Assert.IsNotNull(root.Attributes.GetString(TelemetryFields.UserId));
        Assert.IsNotNull(root.Attributes.GetString(TelemetryFields.SessionId));
        Assert.IsNotNull(root.Attributes.GetString(TelemetryFields.RuntimeVersion));
        Assert.AreEqual(32, telemetry.ErrorId!.Length);
    }

    [TestMethod]
    [DataRow(@"C:\Users\me\.dotnet\tools\.store\bit.cli\1.6.2\bit.cli\1.6.2\tools\net10.0\any\", "tool")]
    [DataRow("/home/me/.dotnet/tools/.store/bit.cli/1.6.2/bit.cli/1.6.2/tools/net10.0/any/", "tool")]
    [DataRow("/home/me/.bitplatform/cli/1.7.0/.store/bit.cli/1.7.0/bit.cli/1.7.0/tools/net10.0/any/", "tool")]
    [DataRow("/home/me/bin/.store/bit.cli/1.6.2/bit.cli/1.6.2/tools/net10.0/any/", "tool-path")]
    [DataRow(@"C:\tools\.store\bit.cli\1.6.2\bit.cli\1.6.2\tools\net10.0\any\", "tool-path")]
    [DataRow("/home/me/.nuget/packages/bit.cli/1.6.2/tools/net10.0/any/", "dnx")]
    [DataRow("/home/me/src/bitfabric/src/Cli/Bit.Cli/bin/Debug/net10.0/", "local")]
    public void TheInstallMethod_Should_TellAGlobalToolFromAToolPathInstall(string baseDirectory, string expected)
    {
        Assert.AreEqual(expected, CliTelemetry.InstallMethod(baseDirectory));
    }

    [TestMethod]
    public async Task AUsageError_Should_SayWhichCheckFailedWithoutItsMessage()
    {
        const string canary = "Canary7f3a1c";
        using var host = new TestHost();
        using var trace = Trace(sampled: false);
        var (exported, telemetry) = Start(host, TelemetryLevel.Errors);
        host.Services.Telemetry = telemetry;
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, canary)).FullName;
        File.WriteAllText(Path.Combine(folder, "keep.txt"), "");

        var exitCode = await host.RunAsync("new", canary, "--yes");
        await telemetry.CompleteAsync(exitCode);

        var root = RootOf(exported, trace);
        var everything = string.Join('\n', root.Attributes.Select(t => $"{t.Key}={t.Value}"));

        Assert.AreEqual(CliApp.ExitUsage, exitCode);
        Assert.AreEqual("folder-not-empty", root.Attributes.GetString(TelemetryFields.UsageError));
        Assert.IsFalse(everything.Contains(canary, StringComparison.Ordinal), everything);
    }

    /// <summary>Answers every export request as accepted, and keeps what each one was.</summary>
    private sealed class CapturingHandler : HttpMessageHandler
    {
        public List<(Uri Uri, string? ContentType, string? ContentEncoding)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Requests)
            {
                Requests.Add((request.RequestUri!, request.Content?.Headers.ContentType?.MediaType, request.Content?.Headers.ContentEncoding.FirstOrDefault()));
            }

            var azure = request.RequestUri!.AbsolutePath.EndsWith("/track", StringComparison.Ordinal);

            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = azure
                    ? new StringContent("""{ "itemsReceived": 1, "itemsAccepted": 1, "errors": [] }""", System.Text.Encoding.UTF8, "application/json")
                    : new ByteArrayContent([]) { Headers = { ContentType = new("application/x-protobuf") } }
            });
        }
    }

    /// <summary>A bit project in a folder of its own, with the id its bit.json gives it.</summary>
    private static string Project(TestHost host, string name, Guid id)
    {
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, name)).FullName;
        File.WriteAllText(Path.Combine(folder, ProjectBit.FileName), $$"""{ "name": "{{name}}", "projectId": "{{id}}" }""");
        return folder;
    }

    private static void SetForProject(TestHost host, string folder, string? level)
    {
        var projects = ProjectSettings.Load(host.Environment);
        projects.SetTelemetry(ProjectKey.Find(folder)!, level);
        Assert.IsTrue(projects.Save());
    }

    private async Task<string> GitAsync(TestHost host, string folder, params string[] args)
    {
        var result = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(new ProcessSpec { FileName = "git", Arguments = ["-C", folder, .. args] }, TestContext.CancellationToken);
        Assert.IsTrue(result.Succeeded, result.Output);
        return result.Output;
    }

    /// <summary>
    /// Makes the next run's trace one the sampler keeps, or leaves out, at <see cref="CliTelemetry.SamplingRatio"/>: the
    /// run's root span is a child of this activity, so it takes its trace id.
    /// </summary>
    private static Activity Trace(bool sampled)
    {
        ActivityTraceId traceId;

        do
        {
            traceId = ActivityTraceId.CreateRandom();
        }
        while (BelemetrySampler.ShouldSample(traceId, CliTelemetry.SamplingRatio) != sampled);

        return new Activity("test").SetParentId(traceId, ActivitySpanId.CreateRandom(), ActivityTraceFlags.Recorded).Start();
    }

    private static BelemetrySpan RootOf(BelemetryInMemoryExporter exported, Activity trace) =>
        exported.Spans.Single(s => s.TraceId == trace.TraceId.ToHexString() && s.Kind is BelemetrySpanKind.Server);

    private static (BelemetryInMemoryExporter Exported, CliTelemetry Telemetry) Start(TestHost host, TelemetryLevel level, string command = "new")
    {
        var exported = new BelemetryInMemoryExporter();
        var decision = new TelemetryDecision(level, false, "test", true);
        var telemetry = CliTelemetry.Start(decision, host.Environment, host.Services.Settings, command, longRunning: false, TextWriter.Null, options => options.AddExporter(exported));
        return (exported, telemetry);
    }

    /// <summary>Each point of one instrument, with its tags and, for a histogram, how many runs it counts.</summary>
    private static List<(Dictionary<string, object?> Tags, long Count)> PointsOf(BelemetryInMemoryExporter exported, string name) =>
        [.. exported.Metrics.Where(m => m.Name == name).SelectMany(m => m.Points).Where(p => p.HasDeltaUpdate)
            .Select(p => (p.Attributes.ToDictionary(t => t.Key, t => (object?)t.Value), p.DeltaCount))];
}
