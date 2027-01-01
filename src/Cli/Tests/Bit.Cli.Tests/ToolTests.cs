using System.Globalization;
using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Telemetry;
using Bit.Cli.Templates;
using Bit.Cli.Tests.Infrastructure;
using Bit.Cli.Tools;
using Spectre.Console.Testing;

namespace Bit.Cli.Tests;

[TestClass]
public class ToolTests
{
    [TestMethod]
    public async Task InstalledTools_Should_NotBeOffered()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.GiveCloudflared();

        var checks = await CheckAsync(host, new ToolNeeds { Aspire = true });

        Assert.IsTrue(checks.All(c => c.Status.IsSatisfied), string.Join(", ", checks.Where(c => c.Status.IsSatisfied is false).Select(c => c.Tool.Id)));
    }

    [TestMethod]
    public async Task NodeJs_Should_FollowTheVersionTheTemplateAsksFor()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.On("node", "--version", 0, "v22.11.0");

        var node = (await CheckAsync(host, new ToolNeeds { NodeMajor = 24 })).Single(c => c.Tool.Id == "node");

        Assert.AreEqual(ToolState.Outdated, node.Status.State);
        Assert.AreEqual(ToolState.Installed, (await CheckAsync(host, new ToolNeeds { NodeMajor = 22 })).Single(c => c.Tool.Id == "node").Status.State);

        host.Runner.NotFound("node");
        var missing = (await CheckAsync(host, new ToolNeeds { NodeMajor = 24 })).Single(c => c.Tool.Id == "node");
        Assert.AreEqual(ToolState.Missing, missing.Status.State);
        Assert.IsTrue(missing.Needed);
    }

    [TestMethod]
    public async Task AnOlderAspireCli_Should_BeUpdatedToTheAppHostsVersion()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        var needs = new ToolNeeds { Aspire = true, AspireVersion = new Version(13, 6, 0) };

        host.Runner.On("aspire", "--version", 0, "13.5.2+5b4c1f0");
        var older = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "aspire");
        Assert.AreEqual(ToolState.Outdated, older.Status.State);
        Assert.IsTrue(older.Needed);
        CollectionAssert.AreEqual(new[] { "tool", "update", "--global", "Aspire.Cli", "--version", "13.6.0" }, older.Action!.Commands[0].Arguments.ToArray());

        host.Runner.NotFound("aspire");
        var missing = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "aspire");
        StringAssert.Contains(missing.Action!.Commands.Single().Arguments[^1], "--version '13.6.0'");
        StringAssert.Contains(missing.Action.Commands.Single().Arguments[^1], $"--install-path '{Path.Combine(host.Home, ".aspire", "bin")}'", "The PATH refresh after the install looks there.");
        CollectionAssert.AreEqual(new[] { "tool", "install", "--global", "Aspire.Cli", "--version", "13.6.0" }, missing.Action.Fallback.Single().Arguments.ToArray());

        host.Runner.On("aspire", "--version", 0, "13.7.0+1a2b3c4");
        Assert.AreEqual(ToolState.Installed, (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "aspire").Status.State);
    }

    [TestMethod]
    public async Task AspireCliInstaller_Should_LeaveTheDotnetToolAloneWhenItWorks()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        var needs = new ToolNeeds { Aspire = true, AspireVersion = new Version(13, 6, 5) };
        host.Runner.NotFound("aspire");
        var aspire = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "aspire");
        host.Runner.On("sh", "-c", _ =>
        {
            host.Runner.On("aspire", "--version", 0, "13.6.5+b33d222049f1ecc3bc7257ec07b622fe550b2580");
            return new ProcessResult { ExitCode = 0 };
        });
        var native = Directory.CreateDirectory(Path.Combine(host.Home, ".aspire", "bin")).FullName;
        var dotnetTools = Directory.CreateDirectory(Path.Combine(host.Home, ".dotnet", "tools")).FullName;

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([aspire], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, steps.Reports.Single(r => r.Id == "aspire").Result.Status);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments is ["tool", ..]));
        var path = host.Environment.GetVariable("PATH")!.Split(Path.PathSeparator).ToList();
        Assert.IsLessThan(path.IndexOf(dotnetTools), path.IndexOf(native), "An older aspire among the .NET tools would hide the one just installed.");
    }

    [TestMethod]
    public async Task AspireCliInstallerThatFails_Should_FallBackToTheDotnetTool()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        var needs = new ToolNeeds { Aspire = true, AspireVersion = new Version(13, 6, 5) };
        host.Runner.NotFound("aspire");
        var aspire = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "aspire");
        host.Runner.On("powershell", "-NoProfile", 1, "Error: Failed to download https://github.com/microsoft/aspire/releases/download/v13.6.5/aspire-cli-win-x64-13.6.5.zip");
        host.Runner.On("dotnet", "tool install --global Aspire.Cli --version 13.6.5", _ =>
        {
            host.Runner.On("aspire", "--version", 0, "13.6.5+b33d222049f1ecc3bc7257ec07b622fe550b2580");
            return new ProcessResult { ExitCode = 0 };
        });

        StringAssert.Contains(aspire.Action!.Commands.Single().Arguments[^1], "-Version '13.6.5'");

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([aspire], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        var result = steps.Reports.Single(r => r.Id == "aspire").Result;
        Assert.AreEqual(StepStatus.Succeeded, result.Status, result.Detail);
        Assert.AreEqual(1, host.Runner.Calls.Count(c => c.Arguments is ["tool", "install", "--global", "Aspire.Cli", ..]));
    }

    [TestMethod]
    public async Task AspireCliInstallerThatFailsAfterInstalling_Should_SkipTheDotnetTool()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        var needs = new ToolNeeds { Aspire = true, AspireVersion = new Version(13, 6, 5) };
        host.Runner.NotFound("aspire");
        var aspire = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "aspire");
        host.Runner.On("sh", "-c", _ =>
        {
            host.Runner.On("aspire", "--version", 0, "13.6.5+b33d222049f1ecc3bc7257ec07b622fe550b2580");
            return new ProcessResult { ExitCode = 1, Output = "Error: Failed to update the shell profile" };
        });

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([aspire], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, steps.Reports.Single(r => r.Id == "aspire").Result.Status);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments is ["tool", ..]), "A second aspire, from dotnet tool, would only compete with the first on PATH.");
    }

    [TestMethod]
    public async Task AnAspireCliThatIsntADotnetTool_Should_UpdateItself()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        var needs = new ToolNeeds { Aspire = true, AspireVersion = new Version(13, 6, 0) };
        var script = Path.Combine(host.Home, ".aspire", "bin", "aspire");
        host.Runner.On("aspire", "--version", 0, "13.5.2+5b4c1f0");

        host.Runner.Executables["aspire"] = Path.Combine(host.Home, ".dotnet", "tools", "aspire");
        CollectionAssert.AreEqual(new[] { "tool", "update", "--global", "Aspire.Cli", "--version", "13.6.0" }, (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "aspire").Action!.Commands.Single().Arguments.ToArray());

        host.Runner.Executables["aspire"] = script;
        var aspire = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "aspire");

        Assert.AreEqual(script, aspire.Action!.Commands.Single().FileName, "dotnet tool update would leave the aspire that comes first on PATH as it is.");
        CollectionAssert.AreEqual(new[] { "update", "--self", "--channel", "stable" }, aspire.Action.Commands.Single().Arguments.ToArray());

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([aspire], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        var result = steps.Reports.Single(r => r.Id == "aspire").Result;
        Assert.AreEqual(StepStatus.Warning, result.Status, "The aspire on PATH didn't change.");
    }

    [TestMethod]
    public async Task Docker_Should_TellNotRunningFromMissing()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);

        host.Runner.On("docker", "version", 1, "Cannot connect to the Docker daemon");
        var notRunning = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker");
        Assert.AreEqual(ToolState.NotRunning, notRunning.Status.State);

        host.Runner.NotFound("docker");
        var missing = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker");
        Assert.AreEqual(ToolState.Missing, missing.Status.State);
    }

    [TestMethod]
    public async Task StartingDockerDesktop_Should_NotWaitForItToQuit()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        host.Runner.On("docker", "version", 1, "error during connect");
        var desktop = Path.Combine(host.Environment.GetVariable("ProgramFiles")!, "Docker", "Docker", "Docker Desktop.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(desktop)!);
        File.WriteAllText(desktop, "");
        var start = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker").Action!;
        var app = Path.Combine(host.Root, "long-running-app.cmd");
        File.WriteAllText(app, "@ping -n 6 127.0.0.1 >nul & exit\r\n");
        var command = start.Commands[0];
        using var guard = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        var result = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(command with { Arguments = [.. command.Arguments.SkipLast(1), command.Arguments[^1].Replace(desktop, app, StringComparison.Ordinal)], Interactive = start.Interactive || command.Interactive, Environment = new Dictionary<string, string?> { ["PATH"] = Environment.GetEnvironmentVariable("PATH") } }, guard.Token);

        Assert.IsTrue(result.Succeeded, result.Output);
        Assert.IsLessThan(4.0, stopwatch.Elapsed.TotalSeconds, "Docker Desktop keeps what bit reads open until it quits.");
    }

    [TestMethod]
    public async Task DockerDesktopOutsideProgramFiles_Should_BeStartedAndWaitedFor()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        host.Runner.On("docker", "version", 1, "failed to connect to the docker API at npipe:////./pipe/dockerDesktopLinuxEngine");
        var installation = Directory.CreateDirectory(Path.Combine(host.Root, "Apps", "Docker")).FullName;
        var desktop = Path.Combine(installation, "Docker Desktop.exe");
        File.WriteAllText(desktop, "");
        host.Runner.Executables["docker"] = Path.Combine(Directory.CreateDirectory(Path.Combine(installation, "resources", "bin")).FullName, "docker.exe");
        var needs = new ToolNeeds { Aspire = true, ContainersRequired = true };
        var docker = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "docker");

        StringAssert.Contains(docker.Action!.Commands[0].Arguments[^1], desktop, "Docker Desktop installed with --installation-dir is still Docker Desktop.");

        host.Runner.On("powershell", "-NoProfile -NonInteractive -Command $deadline", _ =>
        {
            host.Runner.On("docker", "version", 0, "29.8.0");
            return new ProcessResult { ExitCode = 0 };
        });

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([docker], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        var result = steps.Reports.Single(r => r.Id == "docker").Result;
        Assert.AreEqual(StepStatus.Succeeded, result.Status, $"{result.Title}: {result.Detail}");
        Assert.IsTrue(host.Runner.Calls.FindIndex(c => c.Arguments.LastOrDefault()?.StartsWith("Start-Process", StringComparison.Ordinal) is true)
            < host.Runner.Calls.FindIndex(c => c.Arguments.LastOrDefault()?.StartsWith("$deadline", StringComparison.Ordinal) is true), "The steps after it need the engine, not only the app.");
    }

    [TestMethod]
    public async Task DockerDesktopsLauncher_Should_BeStarted_NotTheToolOfTheSameNameInItsResources()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        host.Runner.On("docker", "version", 1, "failed to connect to the docker API at npipe:////./pipe/dockerDesktopLinuxEngine");
        var installation = Directory.CreateDirectory(Path.Combine(host.Root, "Apps", "Docker")).FullName;
        var launcher = Path.Combine(installation, "Docker Desktop.exe");
        File.WriteAllText(launcher, "");
        var resources = Directory.CreateDirectory(Path.Combine(installation, "resources")).FullName;
        // Docker Desktop 4.103 names it Docker desktop.exe, which Windows finds by the launcher's name.
        File.WriteAllText(Path.Combine(resources, "Docker Desktop.exe"), "");
        host.Runner.Executables["docker"] = Path.Combine(Directory.CreateDirectory(Path.Combine(resources, "bin")).FullName, "docker.exe");

        var docker = (await CheckAsync(host, new ToolNeeds { Aspire = true, ContainersRequired = true })).Single(c => c.Tool.Id == "docker");

        Assert.AreEqual($"Start-Process -FilePath '{launcher}'", docker.Action!.Commands[0].Arguments[^1], "The tool in resources exits at once and starts nothing (bitfabric#825).");
    }

    [TestMethod]
    public async Task DockerDesktopThatDoesntAnswer_Should_SayWhatItMayBeWaitingFor()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        host.Runner.On("docker", "version", 1, "failed to connect to the docker API");
        var desktop = Path.Combine(host.Environment.GetVariable("ProgramFiles")!, "Docker", "Docker", "Docker Desktop.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(desktop)!);
        File.WriteAllText(desktop, "");
        host.Runner.On("powershell", "-NoProfile -NonInteractive -Command $deadline", 2);
        var needs = new ToolNeeds { Aspire = true, ContainersRequired = true };
        var docker = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "docker");

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([docker], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        var result = steps.Reports.Single(r => r.Id == "docker").Result;
        Assert.AreEqual(StepStatus.Warning, result.Status);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Hint));
    }

    [TestMethod]
    public async Task WaitingForTheDockerEngine_Should_EndOnceItAnswers()
    {
        using var host = new TestHost();
        var bin = Directory.CreateDirectory(Path.Combine(host.Root, "fake-docker")).FullName;

        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(Path.Combine(bin, "docker.cmd"), "@exit /b 0\r\n");
        }
        else
        {
            var script = Path.Combine(bin, "docker");
            File.WriteAllText(script, "#!/bin/sh\nexit 0\n");
            File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var wait = ToolCatalog.WaitForDockerEngine(host.Environment);
        using var guard = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        var result = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(wait with { Environment = new Dictionary<string, string?> { ["PATH"] = bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH") } }, guard.Token);

        Assert.AreEqual(0, result.ExitCode, result.Output);
        Assert.IsLessThan(30.0, stopwatch.Elapsed.TotalSeconds);
    }

    [TestMethod]
    public async Task AnAspireUpdateThatFailsAfterUpdating_Should_CountAsDone()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        var needs = new ToolNeeds { Aspire = true, AspireVersion = new Version(13, 6, 5) };
        host.Runner.On("aspire", "--version", 0, "13.6.3+38294b1b31552dae42a516cffa0cbc737ec08976");
        var aspire = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "aspire");
        host.Runner.On("dotnet", "tool update --global Aspire.Cli", _ =>
        {
            host.Runner.On("aspire", "--version", 0, "13.6.5+b33d222049f1ecc3bc7257ec07b622fe550b2580");
            return new ProcessResult { ExitCode = 1, Output = "Tool 'aspire.cli' was successfully updated from version '13.6.3' to version '13.6.5'.\nUnhandled exception: Access to the path 'aspire.exe' is denied." };
        });

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([aspire], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        var result = steps.Reports.Single(r => r.Id == "aspire").Result;
        Assert.AreEqual(StepStatus.Succeeded, result.Status, "A running aspire held the old aspire.exe, after dotnet tool had put the new one in place.");
        Assert.AreEqual("13.6.5", result.Detail);
    }

    [TestMethod]
    public async Task DockerTheUserCantReach_Should_GetTheUserIntoTheDockerGroup()
    {
        using var host = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["USER"] = "jane" });
        AllInstalled(host.Runner);
        host.Runner.Executables["sudo"] = "/usr/bin/sudo";
        host.Runner.On("docker", "version", 1, "permission denied while trying to connect to the docker API at unix:///var/run/docker.sock");
        var needs = new ToolNeeds { Aspire = true, ContainersRequired = true };
        var docker = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "docker");

        Assert.AreEqual("usermod -aG docker jane", docker.Action!.Commands.Single().CommandLine, "Starting Docker doesn't let the user reach it.");

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([docker], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        var result = steps.Reports.Single(r => r.Id == "docker").Result;
        Assert.AreEqual(StepStatus.Warning, result.Status);
    }

    [TestMethod]
    public async Task DockerOnLinux_Should_BeReadyToUseOrLeftToTheDocs()
    {
        using var host = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["USER"] = "jane" });
        AllInstalled(host.Runner);
        host.Runner.NotFound("docker");
        host.Runner.Executables["pacman"] = "/usr/bin/pacman";
        var needs = new ToolNeeds { Aspire = true };

        async Task<ToolCheck> DockerOn(string? distribution) => (await ToolCatalog.CheckAsync(new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner) with { Distribution = distribution }), CancellationToken.None)).Single(c => c.Tool.Id == "docker");

        var arch = (await DockerOn("arch")).Action!;
        CollectionAssert.AreEqual(new[] { "pacman -Syu --noconfirm --needed docker docker-buildx", "usermod -aG docker jane", "systemctl enable --now docker" }, arch.Commands.Select(c => c.CommandLine).ToArray(), "A stale package database fails the download, and the daemon has to run for the user.");

        host.Runner.Executables.Remove("pacman");
        host.Runner.Executables["dnf"] = "/usr/bin/dnf";

        Assert.IsNotNull((await DockerOn("rocky")).Action);
        Assert.IsNull((await DockerOn("almalinux")).Action, "get.docker.com rejects AlmaLinux and Amazon Linux.");
    }

    [TestMethod]
    public async Task Podman_Should_CountAsTheContainerRuntime()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        host.Runner.NotFound("docker");
        host.Runner.Executables["podman"] = "podman";
        host.Runner.On("podman", "--version", 0, "podman version 6.1.4");

        var running = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker");
        Assert.AreEqual(ToolState.Installed, running.Status.State);

        host.Runner.On("podman", "container ls", 125, "Cannot connect to Podman");
        host.Runner.On("podman", "machine inspect", 125, "VM does not exist");
        var withoutMachine = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker");
        Assert.AreEqual(ToolState.NotRunning, withoutMachine.Status.State);
        CollectionAssert.AreEqual(new[] { "machine", "init", "--now" }, withoutMachine.Action!.Commands[^1].Arguments.ToArray());

        host.Runner.On("podman", "machine inspect", 0, "[{}]");
        var stopped = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker");
        CollectionAssert.AreEqual(new[] { "machine", "start" }, stopped.Action!.Commands[^1].Arguments.ToArray());
    }

    [TestMethod]
    public async Task PodmanMachineWithoutMemoryLimits_Should_MoveToWslSystemdKeepingItsVolumes()
    {
        using var host = PodmanOnWindows("6.2.0", "cgroupfs []");
        var docker = (await CheckAsync(host, new ToolNeeds { Aspire = true, ContainersRequired = true })).Single(c => c.Tool.Id == "docker");

        Assert.AreEqual(ToolState.NeedsRepair, docker.Status.State, "WSL 3 gives a machine Podman 6.1 created no memory controller, so PostgreSQL with --memory-reservation doesn't start.");
        Assert.IsTrue(docker.Needed);

        var action = docker.Action!;
        Assert.AreEqual(Elevation.None, action.Elevation);

        var commands = action.Commands.Select(c => $"{Path.GetFileNameWithoutExtension(c.FileName)} {string.Join(' ', c.Arguments.Take(4))}").ToArray();
        CollectionAssert.AreEqual(new[]
        {
            "podman machine ssh podman-machine-default sudo -n dnf -y -q upgrade podman crun containers-common",
            "podman machine ssh podman-machine-default " + action.Commands[1].Arguments[3],
            "podman machine stop podman-machine-default",
            "wsl -d podman-machine-default -u root",
            "wsl --terminate podman-machine-default",
            "podman machine start podman-machine-default"
        }, commands, "Podman in the machine is updated while it runs, and the machine is changed while it's stopped.");

        StringAssert.Contains(action.Commands[1].Arguments[3], @"cgroup_manager = \042systemd\042");
        StringAssert.Contains(action.Commands[1].Arguments[3], "/etc/containers/containers.conf.d/999-wsl3-systemd-cgroups.conf", "It overrides the image's cgroupfs setting in /usr/share/containers.");

        CollectionAssert.AreEqual(new[] { "-d", "podman-machine-default", "-u", "root", "--exec", "sh", "-c" }, action.Commands[3].Arguments.SkipLast(1).ToArray());
        var script = action.Commands[3].Arguments[^1];
        StringAssert.Contains(script, "keep=/root/podman-legacy-systemd");
        StringAssert.Contains(script, "for f in /usr/local/bin/enterns /etc/profile.d/enterns.sh; do if [ -e $f ]; then mv -f $f $keep/; fi; done", "Without enterns, Podman 6.2 treats the machine as one on WSL's systemd.");
        StringAssert.Contains(script, @"printf '[boot]\nsystemd=true\n\n'");
        StringAssert.Contains(script, "nohup sleep infinity", "Without the keep-alive, WSL idles the machine and Podman loses its connection.");
        Assert.IsFalse(script.Contains('"', StringComparison.Ordinal), "The script reaches sh through wsl.exe's command line.");
        Assert.AreEqual("1", action.Commands[3].Environment!["WSL_UTF8"]);

        Assert.IsFalse(action.Commands.Any(c => c.Arguments.Any(a => a is "rm" or "init" or "reset" or "--unregister")), "A new machine would start without the volumes, other projects' data among them.");
    }

    [TestMethod]
    public async Task PodmanMachineWithMemoryLimits_Should_BeLeftAlone()
    {
        using var host = PodmanOnWindows("6.2.0", "systemd [cpu io memory pids]");

        var docker = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker");

        Assert.AreEqual(ToolState.Installed, docker.Status.State);
        Assert.IsNull(docker.Action);

        using var linux = new TestHost(HostOs.Linux);
        AllInstalled(linux.Runner);
        linux.Runner.NotFound("docker");
        linux.Runner.Executables["podman"] = "/usr/bin/podman";
        linux.Runner.On("podman", "--version", 0, "podman version 5.4.2");
        linux.Runner.On("podman", "info", 0, "cgroupfs []");

        Assert.AreEqual(ToolState.Installed, (await CheckAsync(linux, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker").Status.State, "Only Podman's WSL machine is checked.");
    }

    [TestMethod]
    public async Task PodmanMachineOnSystemdWithoutMemoryLimits_Should_BeMovedOnlyWhenItsTheOlderKind()
    {
        using var host = PodmanOnWindows("6.2.0", "systemd []", machine: "dev");
        host.Runner.On("wsl", "-d podman-dev --exec test -e /usr/local/bin/enterns", 0);

        var older = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker");
        Assert.AreEqual("dev", older.Status.Target);
        CollectionAssert.AreEqual(new[] { "machine", "stop", "dev" }, older.Action!.Commands[2].Arguments.ToArray());
        Assert.AreEqual("podman-dev", older.Action.Commands[3].Arguments[1], "Podman puts podman- in front of the name of the machine's WSL distribution.");

        host.Runner.On("wsl", "-d podman-dev --exec test -e /usr/local/bin/enterns", 1);
        var needs = new ToolNeeds { Aspire = true };
        var unknown = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "docker");
        Assert.AreEqual(ToolState.NeedsRepair, unknown.Status.State);
        Assert.IsNull(unknown.Action, "bit knows the repair only for a machine Podman 6.1 or older created.");
    }

    [TestMethod]
    public async Task OlderPodman_Should_BeUpdatedBeforeItsMachineMoves()
    {
        using var host = PodmanOnWindows("6.1.4", "cgroupfs []");
        host.Runner.Executables["winget"] = @"C:\winget.exe";

        var action = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker").Action!;

        CollectionAssert.IsSubsetOf(new[] { "install", "--id", "Podman.CLI", "--silent" }, action.Commands[0].Arguments.ToArray());
        Assert.AreEqual("powershell.exe", action.Commands[1].FileName);
        StringAssert.Contains(action.Commands[1].Arguments[^1], "-ge [version]'6.2'", "Podman 6.1 doesn't know a machine on WSL's systemd.");
        CollectionAssert.AreEqual(new[] { "machine", "ssh", "podman-machine-default", "sudo -n dnf -y -q upgrade podman crun containers-common" }, action.Commands[2].Arguments.ToArray());

        host.Runner.Executables.Remove("winget");
        Assert.IsNull((await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker").Action);
    }

    [TestMethod]
    public async Task MovedPodmanMachine_Should_SayItKeptTheOldFiles()
    {
        using var host = PodmanOnWindows("6.2.0", "cgroupfs []");
        var needs = new ToolNeeds { Aspire = true, ContainersRequired = true };
        var docker = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "docker");
        host.Runner.On("podman", "machine start", _ =>
        {
            host.Runner.On("podman", "info", 0, "systemd [cpu io memory pids]");
            return new ProcessResult { ExitCode = 0 };
        });

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([docker], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        var result = steps.Reports.Single(r => r.Id == "docker").Result;
        Assert.AreEqual(StepStatus.Succeeded, result.Status);

        host.Runner.On("podman", "info", 0, "cgroupfs []");
        host.Runner.On("podman", "machine start", 0);
        steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([docker], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        result = steps.Reports.Single(r => r.Id == "docker").Result;
        Assert.AreEqual(StepStatus.Warning, result.Status, "The machine still gives containers no memory limits.");
    }

    private static TestHost PodmanOnWindows(string version, string cgroups, string machine = "podman-machine-default")
    {
        var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        host.Runner.NotFound("docker");
        host.Runner.Executables["podman"] = "podman";
        host.Runner.On("podman", "--version", 0, $"podman version {version}");
        host.Runner.On("podman", "info --format", 0, cgroups);
        host.Runner.On("podman", "machine inspect", 0, machine);
        host.Runner.On("wsl", $"-d {WslName(machine)} --exec test", 1);
        return host;

        static string WslName(string machine) => machine.StartsWith("podman", StringComparison.Ordinal) ? machine : "podman-" + machine;
    }

    [TestMethod]
    public async Task MacOS_Should_GetColimaAndTheDockerCli()
    {
        using var host = new TestHost(HostOs.MacOS);
        AllInstalled(host.Runner);
        host.Runner.Executables["brew"] = "/opt/homebrew/bin/brew";
        host.Runner.NotFound("docker");

        var install = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker").Action!;
        CollectionAssert.AreEqual(new[] { "install", "colima", "docker", "docker-buildx" }, install.Commands[0].Arguments.ToArray());
        StringAssert.Contains(install.Commands[^2].Arguments[1], "services start colima");

        host.Runner.On("docker", "--version", 0, "Docker version 28.5.1");
        host.Runner.Executables["colima"] = "/opt/homebrew/bin/colima";
        CollectionAssert.AreEqual(new[] { "start" }, (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker").Action!.Commands.Single().Arguments.ToArray());
    }

    [TestMethod]
    public async Task ARuntimeThatIsntRunningOnMacOS_Should_BeStartedRatherThanReplaced()
    {
        if (Directory.Exists("/Applications/Docker.app"))
            return;

        using var host = new TestHost(HostOs.MacOS);
        AllInstalled(host.Runner);
        host.Runner.On("docker", "version", 1, "Cannot connect to the Docker daemon");

        var anotherEngine = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker");
        Assert.AreEqual(ToolState.NotRunning, anotherEngine.Status.State);
        Assert.IsNull(anotherEngine.Action, "bit doesn't know what runs the engine, such as OrbStack or Rancher Desktop.");
        StringAssert.StartsWith(anotherEngine.Manual, "start ");

        host.Runner.NotFound("docker");
        host.Runner.Executables["podman"] = "/opt/podman/bin/podman";
        host.Runner.On("podman", "container ls", 125, "Cannot connect to Podman");
        host.Runner.On("podman", "machine inspect", 0, "[{}]");

        var podman = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker").Action!;
        Assert.AreEqual("Start Podman", podman.Title);
        CollectionAssert.AreEqual(new[] { "machine", "start" }, podman.Commands.Single().Arguments.ToArray());
    }

    [TestMethod]
    public async Task ToolsThatWaitForHomebrew_Should_SaySo()
    {
        using var host = new TestHost(HostOs.MacOS);
        AllInstalled(host.Runner);
        host.Runner.NotFound("gh");
        var context = new ToolContext(host.Environment, host.Runner, new ToolNeeds { GitHubRepo = true }, new PackageManagers { HasSudo = true });

        var checks = await ToolCatalog.CheckAsync(context, CancellationToken.None);

        Assert.IsTrue(checks.Single(c => c.Tool.Id == "homebrew").Needed);
        StringAssert.EndsWith(NewWorkflow.DescribeTool(checks.Single(c => c.Tool.Id == "gh")), ", after Homebrew");
    }

    [TestMethod]
    public async Task ToolsThatOnlyLackedHomebrew_Should_BeInstalledAfterIt()
    {
        using var host = new TestHost(HostOs.MacOS);
        host.Runner.NotFound("node");
        host.Runner.On("git", "--version", 0, "git version 2.47.1");
        host.Runner.On("bash", "-c", _ =>
        {
            host.Runner.Executables["brew"] = "/opt/homebrew/bin/brew";
            return new ProcessResult { ExitCode = 0 };
        });

        var context = new ToolContext(host.Environment, host.Runner, new ToolNeeds(), new PackageManagers { HasSudo = true });
        var checks = await ToolCatalog.CheckAsync(context, CancellationToken.None);
        var node = checks.Single(c => c.Tool.Id == "node");
        var steps = new StepRunner(host.Services);

        Assert.IsNull(node.Action);

        await new ToolInstaller(host.Services, steps).InstallAsync([checks.Single(c => c.Tool.Id == "homebrew"), node], context, CancellationToken.None);

        var reports = string.Join(" | ", steps.Reports.Select(r => $"{r.Id}: {r.Result.Status} {r.Result.Title}"));
        Assert.IsTrue(host.Runner.Calls.Any(c => c.FileName == "/opt/homebrew/bin/brew" && c.Arguments.SequenceEqual(["install", "node"])), reports);
        Assert.IsFalse(steps.Reports.Any(r => r.Result.Title == "Install Node.js yourself"), reports);
    }

    [TestMethod]
    public async Task Homebrew_Should_RunTheInstallerItDownloads()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var host = new TestHost(HostOs.MacOS);
        var install = ToolCatalog.Find("homebrew")!.PlanInstall(new ToolContext(host.Environment, host.Runner, new ToolNeeds(), new PackageManagers()), ToolStatus.Missing())!.Commands.Single();
        var bin = Directory.CreateDirectory(Path.Combine(host.Root, "bin")).FullName;
        var curl = Path.Combine(bin, "curl");
        var runner = new ProcessRunner(host.Environment, CliLog.None);
        var spec = install with { Interactive = false, Environment = new Dictionary<string, string?> { ["PATH"] = $"{bin}:/usr/bin:/bin" } };

        File.WriteAllText(curl, "#!/bin/sh\nprintf '#!/bin/bash\\necho installed by the downloaded script\\n'\n");
        File.SetUnixFileMode(curl, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var installed = await runner.RunAsync(spec);

        Assert.IsTrue(installed.Succeeded, installed.Output);
        StringAssert.Contains(installed.Output, "installed by the downloaded script");

        File.WriteAllText(curl, "#!/bin/sh\nexit 22\n");
        Assert.IsFalse((await runner.RunAsync(spec)).Succeeded, "A download that fails fails the step.");
    }

    [TestMethod]
    public async Task DockerAndTheAspireCli_Should_BeNeededOnlyWithAspire()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.NotFound("docker");
        host.Runner.NotFound("aspire");

        var withAspire = await CheckAsync(host, new ToolNeeds { Aspire = true });
        Assert.IsTrue(withAspire.Single(c => c.Tool.Id == "docker").Needed);
        Assert.IsTrue(withAspire.Any(c => c.Tool.Id == "aspire"));

        var withoutAspire = await CheckAsync(host, new ToolNeeds { Aspire = false });
        Assert.IsFalse(withoutAspire.Single(c => c.Tool.Id == "docker").Needed);
        Assert.IsFalse(withoutAspire.Any(c => c.Tool.Id == "aspire"));
    }

    [TestMethod]
    public async Task WindowsOnlyTools_Should_NotShowUpElsewhere()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.NotFound("wsl.exe");

        var checks = await CheckAsync(host, new ToolNeeds { Aspire = true, Platforms = new HashSet<Platform> { Platform.Web, Platform.Android } });

        Assert.IsFalse(checks.Any(c => c.Tool.Id is "long-paths" or "wsl" or "xcode" or "homebrew"));
    }

    [TestMethod]
    public async Task TheCertificatePrompt_Should_ComeBeforeTheLongInstalls()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.NotFound("aspire");
        host.Runner.On("dotnet", "dev-certs https --check", 1);
        var needs = new ToolNeeds { Aspire = true };
        var context = new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner));
        var checks = (await CheckAsync(host, needs)).Where(c => c.Tool.Id is "aspire" or "dev-cert").ToList();

        var first = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, first).InstallAsync(checks, context, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "dev-cert", "aspire" }, first.Reports.Select(r => r.Id).ToArray());

        var sdk = new ToolCheck(ToolCatalog.Find("dotnet-sdk")!, ToolStatus.Missing(), true, "", new ToolAction { ToolId = "dotnet-sdk", Title = "Install the .NET SDK", Commands = [new ProcessSpec { FileName = "dotnet-install" }] }, null);
        var afterSdk = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, afterSdk).InstallAsync([sdk, .. checks], context, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "dotnet-sdk", "aspire", "dev-cert" }, afterSdk.Reports.Select(r => r.Id).ToArray());
    }

    [TestMethod]
    [DataRow(HostOs.Windows, true)]
    [DataRow(HostOs.MacOS, true)]
    [DataRow(HostOs.Linux, false)]
    public async Task TheCertificatePrompt_Should_OpenOnlyAfterItsNotice(HostOs os, bool announced)
    {
        using var host = new TestHost(os, prompter: new ScriptedPrompter());
        host.Out.Interactive();
        AllInstalled(host.Runner);
        host.Runner.On("dotnet", "dev-certs https --check", 1);
        host.Services.PromptNotice = TimeSpan.FromSeconds(1);
        var shown = "";
        host.Runner.On("dotnet", "dev-certs https --trust", _ =>
        {
            shown = host.FlatOutput;
            return new ProcessResult { ExitCode = 0 };
        });
        var needs = new ToolNeeds();
        var devCert = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dev-cert");

        await new ToolInstaller(host.Services, new StepRunner(host.Services)).InstallAsync([devCert], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        Assert.AreEqual(announced, shown.Contains("will ask", StringComparison.Ordinal), shown);
    }

    [TestMethod]
    public async Task NuGetOrg_Should_BeAddedOrEnabledWhenItIsNotUsable()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);

        Assert.IsFalse((await CheckAsync(host, new ToolNeeds())).Single(c => c.Tool.Id == "nuget-org").Status.IsSatisfied is false);

        host.Runner.On("dotnet", "nuget list source", 0, NuGetSources("nuget.org", "Disabled") + "  3.  company [Enabled]\n      https://packages.contoso.com/v3/index.json\n");
        Assert.IsTrue((await CheckAsync(host, new ToolNeeds())).Single(c => c.Tool.Id == "nuget-org").Status.IsSatisfied, "A company's own feed stands in for nuget.org.");

        host.Runner.On("dotnet", "nuget list source", 0, NuGetSources("nuget.org", "Disabled") + "  3.  again [Enabled]\n      https://api.nuget.org/v3/index.json\n");
        Assert.IsTrue((await CheckAsync(host, new ToolNeeds())).Single(c => c.Tool.Id == "nuget-org").Status.IsSatisfied);

        host.Runner.On("dotnet", "nuget list source", 0, "No sources found.");
        var missing = (await CheckAsync(host, new ToolNeeds())).Single(c => c.Tool.Id == "nuget-org").Action!;
        Assert.AreEqual("dotnet nuget add source https://api.nuget.org/v3/index.json --name nuget.org", missing.Commands.Single().CommandLine);
        Assert.AreEqual(Elevation.None, missing.Elevation);

        host.Runner.On("dotnet", "nuget list source", 0, NuGetSources("NuGet official package source", "Disabled"));
        var disabled = (await CheckAsync(host, new ToolNeeds())).Single(c => c.Tool.Id == "nuget-org").Action!;
        CollectionAssert.AreEqual(new[] { "nuget", "enable", "source", "NuGet official package source" }, disabled.Commands.Single().Arguments.ToArray());

        host.Runner.On("dotnet", "nuget list source", 1, "dotnet isn't here yet");
        Assert.IsTrue((await CheckAsync(host, new ToolNeeds())).Single(c => c.Tool.Id == "nuget-org").Status.IsSatisfied);
    }

    [TestMethod]
    public async Task Wsl_Should_ComeFromMicrosoftsReleaseThroughWinget()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        host.Runner.On("wsl", "--status", 1);
        host.Runner.NotFound("docker");
        host.Runner.Executables["winget"] = @"C:\winget.exe";

        var wsl = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "wsl").Action!;

        Assert.AreEqual(Elevation.Admin, wsl.Elevation);
        Assert.HasCount(2, wsl.Commands);
        CollectionAssert.Contains(wsl.Commands[0].Arguments.ToArray(), "/featurename:VirtualMachinePlatform");
        CollectionAssert.IsSubsetOf(new[] { "install", "--id", "Microsoft.WSL", "--exact" }, wsl.Commands[1].Arguments.ToArray());

        host.Runner.Executables.Remove("winget");
        var fallback = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "wsl").Action!;

        Assert.AreEqual("wsl.exe --install --no-distribution", fallback.Commands.Single().CommandLine);
    }

    [TestMethod]
    public async Task Wsl_Should_OnlyBeOfferedWhenDockerIsMissingToo()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        host.Runner.On("wsl", "--status", 1);

        var dockerInstalled = await CheckAsync(host, new ToolNeeds { Aspire = true });
        Assert.IsFalse(dockerInstalled.Any(c => c.Tool.Id == "wsl"));

        host.Runner.NotFound("docker");
        var dockerMissing = await CheckAsync(host, new ToolNeeds { Aspire = true });
        Assert.IsTrue(dockerMissing.Single(c => c.Tool.Id == "wsl").Needed);

        host.Runner.Executables["podman"] = @"C:\podman.exe";
        host.Runner.On("podman", "container ls", 125);
        host.Runner.On("podman", "machine inspect", 125, "VM does not exist");
        var podmanWithoutMachine = await CheckAsync(host, new ToolNeeds { Aspire = true });
        Assert.IsTrue(podmanWithoutMachine.Any(c => c.Tool.Id == "wsl"), "Podman can't create its machine without WSL.");
        Assert.IsFalse(podmanWithoutMachine.Single(c => c.Tool.Id == "docker").Action!.Commands.Any(c => c.Arguments.FirstOrDefault() is "machine"));
    }

    [TestMethod]
    public async Task TheDotnetSdk_Should_BeWhatDotnetResolvesForTheGlobalJson()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        var needs = new ToolNeeds { Sdk = new SdkRequirement("10.0.100") };
        string? globalJson = null;

        host.Runner.On("dotnet", "--version", spec =>
        {
            globalJson = File.ReadAllText(Path.Combine(spec.WorkingDirectory!, "global.json"));
            return new ProcessResult { ExitCode = 145, Output = "A compatible .NET SDK was not found." };
        });

        var missing = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dotnet-sdk").Status;

        Assert.AreEqual(ToolState.Missing, missing.State);
        Assert.AreEqual("""{"sdk":{"version":"10.0.100"}}""", globalJson);

        host.Runner.On("dotnet", "--version", 0, "10.0.104");
        Assert.AreEqual("10.0.104", (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dotnet-sdk").Status.Version);
    }

    [TestMethod]
    public void AGlobalJson_Should_KeepItsRollForwardRules()
    {
        var sdk = SdkRequirement.FromGlobalJson("{ \"sdk\": { \"version\": \"11.0.100-rc.1.26425.128\", \"rollForward\": \"disable\", \"allowPrerelease\": true } }")!;

        Assert.AreEqual(new SdkRequirement("11.0.100-rc.1.26425.128", "disable", true), sdk);
        Assert.IsTrue(sdk.Pinned);
        Assert.IsTrue(sdk.Preview);
        Assert.AreEqual("11.0", sdk.Channel);
        Assert.AreEqual("""{"sdk":{"version":"11.0.100-rc.1.26425.128","rollForward":"disable","allowPrerelease":true}}""", sdk.GlobalJson);
        Assert.IsNull(SdkRequirement.FromGlobalJson("{ \"sdk\": { } }"));
        Assert.IsNull(SdkRequirement.FromGlobalJson(null));
    }

    [TestMethod]
    public void AGlobalJsonVersion_Should_BeAnSdkVersionAndNothingElse()
    {
        Assert.IsNull(SdkRequirement.FromGlobalJson("{ \"sdk\": { \"version\": \"1.2' || touch /tmp/pwned || '\" } }"), "It would reach a script that runs with sudo.");
        Assert.IsNull(SdkRequirement.FromGlobalJson("{ \"sdk\": { \"version\": \"10;echo INJECTED;#.0.100\" } }"), "It would reach a script that runs as administrator.");
        Assert.IsNull(SdkRequirement.FromGlobalJson("{ \"sdk\": { \"version\": \"10.0\" } }"));
        Assert.IsNotNull(SdkRequirement.FromGlobalJson("{ \"sdk\": { \"version\": \"10.0.100\" } }"));
    }

    [TestMethod]
    public void TheSdk_Should_FollowTheChosenFramework()
    {
        var net10 = new TemplateSelection(TemplateManifest.Embedded);
        var net11 = new TemplateSelection(TemplateManifest.Embedded);
        Assert.IsNull(net10.Set("framework", "net10.0"));
        Assert.IsNull(net11.Set("framework", "net11.0"));

        Assert.IsNotNull(TemplateRequirements.Embedded.Sdk, "bit reads the SDK of the template's global.json.");
        Assert.AreEqual(TemplateRequirements.Embedded.Sdk, TemplateRequirements.Embedded.For(net11).Sdk);
        Assert.AreEqual("10.0", TemplateRequirements.Embedded.For(net10).Sdk?.Channel);
        Assert.IsFalse(TemplateRequirements.Embedded.For(net10).Sdk?.Pinned);
        Assert.AreEqual(TemplateRequirements.Embedded.For(net11).Sdk, TemplateRequirements.Embedded.For(new TemplateSelection(TemplateManifest.Embedded)).Sdk);
    }

    [TestMethod]
    public async Task TheSdk_Should_InstallItsExactVersionOnMacOSAndLinux()
    {
        var sdk = new SdkRequirement("11.0.100-rc.1.26425.128", "disable");

        using var mac = new TestHost(HostOs.MacOS);
        AllInstalled(mac.Runner);
        mac.Runner.On("dotnet", "--version", 145);
        mac.Runner.Executables["dotnet"] = "/opt/tools/bin/dotnet";
        Assert.IsNull((await CheckAsync(mac, new ToolNeeds { Sdk = sdk })).Single(c => c.Tool.Id == "dotnet-sdk").Action, "Microsoft's package goes into a folder this dotnet doesn't look in.");

        mac.Runner.Executables.Remove("dotnet");
        var package = (await CheckAsync(mac, new ToolNeeds { Sdk = sdk })).Single(c => c.Tool.Id == "dotnet-sdk").Action!;

        Assert.AreEqual(Elevation.Sudo, package.Elevation);
        StringAssert.Contains(package.Commands[0].CommandLine, "https://builds.dotnet.microsoft.com/dotnet/Sdk/11.0.100-rc.1.26425.128/dotnet-sdk-11.0.100-rc.1.26425.128-osx-x64.pkg");
        StringAssert.Contains(package.Commands[0].CommandLine, "pkgutil --check-signature");
        StringAssert.Contains(package.Commands[0].CommandLine, "installer -pkg");

        using var linux = new TestHost(HostOs.Linux);
        AllInstalled(linux.Runner);
        linux.Runner.On("dotnet", "--version", 145);
        var systemRoot = DotnetRoot(Path.Combine(linux.Root, "usr", "lib", "dotnet"));
        using var systemOwned = NewWorkflowTests.DenyWrites(systemRoot);
        linux.Runner.Executables["dotnet"] = Path.Combine(systemRoot, "dotnet");
        var system = (await CheckAsync(linux, new ToolNeeds { Sdk = sdk })).Single(c => c.Tool.Id == "dotnet-sdk").Action!;

        Assert.AreEqual(Elevation.Sudo, system.Elevation);
        StringAssert.Contains(system.Commands[0].CommandLine, "https://dot.net/v1/dotnet-install.sh");
        StringAssert.Contains(system.Commands[0].CommandLine, $"--version '11.0.100-rc.1.26425.128' --install-dir '{systemRoot}'");

        linux.Runner.Executables["dotnet"] = Path.Combine(DotnetRoot(Path.Combine(linux.Home, ".dotnet")), "dotnet");
        var user = (await CheckAsync(linux, new ToolNeeds { Sdk = sdk })).Single(c => c.Tool.Id == "dotnet-sdk").Action!;

        Assert.AreEqual(Elevation.None, user.Elevation);
        StringAssert.Contains(user.Commands[0].CommandLine, $"--install-dir '{Path.Combine(linux.Home, ".dotnet")}'");
    }

    [TestMethod]
    public async Task TheCommandsBitAsksUsersToRun_Should_ReachTheirShellIntact()
    {
        using var host = new TestHost(OperatingSystem.IsWindows() ? HostOs.Windows : HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.On("dotnet", "--version", 145);
        var dotnet = DotnetRoot(Path.Combine(host.Root, "dotnet"));
        using var systemOwned = NewWorkflowTests.DenyWrites(dotnet);
        host.Runner.Executables["dotnet"] = Path.Combine(dotnet, "dotnet");
        var context = new ToolContext(host.Environment, host.Runner, new ToolNeeds { Sdk = new SdkRequirement("10.0.100") }, PackageManagers.Detect(host.Environment, host.Runner));
        var sdk = (await ToolCatalog.CheckAsync(context, CancellationToken.None)).Single(c => c.Tool.Id == "dotnet-sdk");
        var steps = new StepRunner(host.Services);

        await new ToolInstaller(host.Services, steps).InstallAsync([sdk], context, CancellationToken.None);

        var followUp = steps.Reports.Single().Result.FollowUp;
        var command = sdk.Action!.Commands.Single();
        var shell = OperatingSystem.IsWindows()
            ? new ProcessSpec { FileName = "powershell.exe", Arguments = ["-NoProfile", "-NonInteractive", "-Command", "[System.Management.Automation.Language.Parser]::ParseInput($env:FOLLOW_UP, [ref]$null, [ref]$null).EndBlock.Statements[0].PipelineElements[0].CommandElements | ForEach-Object { if ($_ -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $_.Value } elseif ($_ -is [System.Management.Automation.Language.CommandParameterAst]) { $_.Extent.Text } else { 'expanded ' + $_.Extent.Text } }"] }
            : new ProcessSpec { FileName = "/bin/sh", Arguments = ["-c", "eval \"set -- $FOLLOW_UP\"; for word in \"$@\"; do printf '%s\\n' \"$word\"; done"] };
        var words = await new ProcessRunner(CliEnvironment.FromProcess(), CliLog.None).RunAsync(shell with { Environment = new Dictionary<string, string?> { ["FOLLOW_UP"] = followUp } });
        string[] expected = OperatingSystem.IsWindows() ? [command.FileName, .. command.Arguments] : ["sudo", command.FileName, .. command.Arguments];

        CollectionAssert.AreEqual(expected, words.OutputLines.ToArray(), followUp);
    }

    [TestMethod]
    public async Task TheSdk_Should_GoOnlyWhereDotnetLooksForIt()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.On("dotnet", "--version", 145);
        var needs = new ToolNeeds { Sdk = new SdkRequirement("10.0.100") };
        var shims = Directory.CreateDirectory(Path.Combine(host.Root, "asdf", "shims")).FullName;
        File.WriteAllText(Path.Combine(shims, "dotnet"), "");
        host.Runner.Executables["dotnet"] = Path.Combine(shims, "dotnet");

        Assert.IsNull((await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dotnet-sdk").Action, "A version manager's shim folder isn't a dotnet root.");

        var root = DotnetRoot(Path.Combine(host.Root, "usr", "lib", "dotnet"));
        var bin = Directory.CreateDirectory(Path.Combine(host.Root, "usr", "bin")).FullName;
        var snap = Directory.CreateDirectory(Path.Combine(host.Root, "snap", "bin")).FullName;
        File.WriteAllText(Path.Combine(root, "dotnet"), "");
        File.WriteAllText(Path.Combine(bin, "snap"), "");

        try
        {
            File.CreateSymbolicLink(Path.Combine(bin, "dotnet"), Path.Combine(root, "dotnet"));
            File.CreateSymbolicLink(Path.Combine(snap, "dotnet-sdk.dotnet"), Path.Combine(bin, "snap"));
            File.CreateSymbolicLink(Path.Combine(snap, "dotnet"), "dotnet-sdk.dotnet");
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return;
        }

        host.Runner.Executables["dotnet"] = Path.Combine(snap, "dotnet");
        Assert.IsNull((await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dotnet-sdk").Action, "The snap's links end at the snap program, whose folder isn't a dotnet root.");

        host.Runner.Executables["dotnet"] = Path.Combine(bin, "dotnet");
        StringAssert.Contains((await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dotnet-sdk").Action!.Commands[0].CommandLine, $"--install-dir '{root}'");
    }

    [TestMethod]
    public async Task LinuxInstalls_Should_UseTheDistributionsPackageManagerWithSudo()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.Runner.Executables["sudo"] = "/usr/bin/sudo";
        host.Runner.NotFound("node");
        host.Runner.NotFound("git");

        var checks = await CheckAsync(host, new ToolNeeds());
        var node = checks.Single(c => c.Tool.Id == "node").Action!;
        var git = checks.Single(c => c.Tool.Id == "git").Action!;

        Assert.AreEqual(Elevation.Sudo, node.Elevation);
        StringAssert.Contains(node.Commands[0].CommandLine, "deb.nodesource.com");
        CollectionAssert.AreEqual(new[] { "/usr/bin/node", "/usr/bin/npm", "/usr/bin/npx" }, node.InstalledExecutables.ToArray());
        Assert.AreEqual("apt-get -o DPkg::Lock::Timeout=300 install -y git", git.Commands.Single().CommandLine, "The machine's own updates hold the lock for minutes on a new Ubuntu.");
        CollectionAssert.AreEqual(new[] { "-c", "apt-get update; apt-get -o DPkg::Lock::Timeout=300 install -y git" }, git.Fallback.Single().Arguments.ToArray(), "A package source of the user's that fails doesn't keep the rest from installing.");
    }

    [TestMethod]
    public async Task Curl_Should_BeInstalledFirstOnLinuxWhenAnotherToolNeedsIt()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.Runner.Executables.Remove("curl");

        Assert.IsFalse((await CheckAsync(host, new ToolNeeds())).Any(c => c.Tool.Id == "curl"));

        host.Runner.NotFound("node");
        var checks = (await CheckAsync(host, new ToolNeeds())).Where(c => c.Status.IsSatisfied is false).ToList();

        Assert.AreEqual("curl", checks[0].Tool.Id);
        Assert.IsTrue(checks[0].Needed);
        CollectionAssert.Contains(checks.Select(c => c.Tool.Id).ToArray(), "node");
    }

    [TestMethod]
    public async Task TheSdk_Should_GoIntoAFolderOfTheUsersOwnWithoutAdministratorRights()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        host.Runner.Executables["winget"] = @"C:\winget.exe";
        host.Runner.On("dotnet", "--version", 145);
        var root = DotnetRoot(Path.Combine(host.Home, ".dotnet"));
        host.Runner.Executables["dotnet"] = Path.Combine(root, "dotnet");
        var needs = new ToolNeeds { Sdk = new SdkRequirement("10.0.100") };

        var own = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dotnet-sdk").Action!;
        Assert.AreEqual(Elevation.None, own.Elevation);
        StringAssert.Contains(own.Commands.Single().Arguments[^1], $"-InstallDir '{root}'");
        Assert.IsFalse(own.Commands.Single().Arguments[^1].Contains("winget", StringComparison.Ordinal), "winget installs into Program Files, where this dotnet doesn't look.");

        using var systemOwned = NewWorkflowTests.DenyWrites(root);
        var system = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dotnet-sdk").Action!;
        Assert.AreEqual(Elevation.Admin, system.Elevation);
        Assert.IsFalse(system.Commands.Single().Arguments[^1].Contains("winget", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task SudoCommands_Should_RunTheExecutableBitFinds()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.Runner.Executables["sudo"] = "/usr/bin/sudo";
        host.Runner.NotFound("git");
        var needs = new ToolNeeds();
        var git = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "git");

        await new ToolInstaller(host.Services, new StepRunner(host.Services)).InstallAsync([git], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "-n", "/usr/bin/apt-get", "-o", "DPkg::Lock::Timeout=300", "install", "-y", "git" }, host.Runner.Calls.First(c => c.Arguments.Contains("git")).Arguments.ToArray());
    }

    [TestMethod]
    public void SudoCommands_Should_KeepTheProxyOfTheTerminal()
    {
        using var host = new TestHost(HostOs.Linux, variables: new Dictionary<string, string> { ["https_proxy"] = "http://proxy:3128" });

        var install = PackageManagers.Sudo("apt-get", "update").WithSudo(host.Services);

        StringAssert.StartsWith(install.Arguments[1], "--preserve-env=https_proxy");
        Assert.AreEqual("apt-get", install.Arguments[2]);
    }

    [TestMethod]
    public async Task NodeSource_Should_FailWhenItsSetupScriptCantBeDownloaded()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var host = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" });
        AllInstalled(host.Runner);
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.Runner.NotFound("node");
        var setup = (await CheckAsync(host, new ToolNeeds())).Single(c => c.Tool.Id == "node").Action!.Commands[0];
        var bin = Directory.CreateDirectory(Path.Combine(host.Root, "bin")).FullName;
        var curl = Path.Combine(bin, "curl");
        File.WriteAllText(curl, "#!/bin/sh\necho 'curl: (6) Could not resolve host: deb.nodesource.com' >&2\nexit 6\n");
        File.SetUnixFileMode(curl, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var result = await new ProcessRunner(host.Environment, CliLog.None).RunAsync(setup with { Environment = new Dictionary<string, string?> { ["PATH"] = $"{bin}:/usr/bin:/bin" } });

        Assert.IsFalse(result.Succeeded, "apt-get would install the distribution's own, older Node.js next.");
    }

    [TestMethod]
    public async Task AnInstallThatLeavesAnOldNode_Should_SaySo()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.Runner.Executables["sudo"] = "/usr/bin/sudo";
        host.Runner.NotFound("node");
        host.Runner.On("sudo", "-n /usr/bin/apt-get install", _ =>
        {
            host.Runner.On("node", "--version", 0, "v12.22.9");
            return new ProcessResult { ExitCode = 0 };
        });

        var needs = new ToolNeeds { NodeMajor = 24 };
        var node = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "node");
        var steps = new StepRunner(host.Services);

        await new ToolInstaller(host.Services, steps).InstallAsync([node], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        var result = steps.Reports.Single(r => r.Id == "node").Result;
        Assert.AreEqual(StepStatus.Warning, result.Status, result.Detail);
    }

    [TestMethod]
    public async Task NodeFromAVersionManager_Should_BeUpdatedThroughIt()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.On("node", "--version", 0, "v22.11.0");
        var needs = new ToolNeeds { NodeMajor = 24 };

        host.Runner.Executables["node"] = "/home/me/.nvm/versions/node/v22.11.0/bin/node";
        var nvm = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "node").Action!;

        Assert.AreEqual(Elevation.None, nvm.Elevation);
        StringAssert.Contains(nvm.Commands.Single().CommandLine, "/nvm.sh' >/dev/null 2>&1; nvm install --lts && nvm alias default 'lts/*'");
        StringAssert.Contains(nvm.PathProbe!.CommandLine, "nvm which default");

        host.Runner.Executables["node"] = "/home/me/.volta/bin/node";
        var volta = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "node").Action!;

        Assert.AreEqual("volta install node@lts", volta.Commands.Single().CommandLine);

        host.Runner.Executables["node"] = "/home/me/.local/state/fnm_multishells/123_456/bin/node";
        var fnm = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "node").Action!;

        CollectionAssert.AreEqual(new[] { "fnm install --lts", "fnm default lts-latest" }, fnm.Commands.Select(c => c.CommandLine).ToArray());
        StringAssert.Contains(fnm.PathProbe!.CommandLine, "--using=lts-latest");
    }

    [TestMethod]
    public async Task NvmWindows_Should_SwitchNodeInTheAdministratorBatch()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows, new Dictionary<string, string> { ["NVM_HOME"] = @"C:\Users\me\AppData\Roaming\nvm", ["NVM_SYMLINK"] = @"C:\Program Files\nodejs" });
        AllInstalled(host.Runner);
        host.Runner.On("node", "--version", 0, "v22.11.0");
        host.Runner.Executables["winget"] = @"C:\winget.exe";
        host.Runner.Executables["node"] = @"C:\Program Files\nodejs\node.exe";

        var action = (await CheckAsync(host, new ToolNeeds { NodeMajor = 24 })).Single(c => c.Tool.Id == "node").Action!;

        Assert.AreEqual(Elevation.Admin, action.Elevation);
        CollectionAssert.AreEqual(new[] { "nvm install lts", "nvm use lts" }, action.Commands.Select(c => c.CommandLine).ToArray());
    }

    [TestMethod]
    public async Task AMissingNode_Should_ComeFromTheVersionManagerTheUserHas()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.NotFound("node");
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.Runner.Executables["volta"] = "/home/me/.volta/bin/volta";

        var action = (await CheckAsync(host, new ToolNeeds())).Single(c => c.Tool.Id == "node").Action!;

        Assert.AreEqual("volta install node@lts", action.Commands.Single().CommandLine);
    }

    [TestMethod]
    public async Task TheNodeAVersionManagerInstalls_Should_BeOnThePathRightAway()
    {
        using var host = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["PATH"] = Environment.GetEnvironmentVariable("PATH") ?? "" });
        AllInstalled(host.Runner);
        var installed = Directory.CreateDirectory(Path.Combine(host.Root, "nvm", "v24.9.0", "bin")).FullName;
        host.Runner.On("node", "--version", 0, "v22.11.0");
        host.Runner.Executables["node"] = "/home/me/.nvm/versions/node/v22.11.0/bin/node";
        host.Runner.On("bash", "-c", spec => new ProcessResult { ExitCode = 0, Output = spec.Arguments[1].Contains("nvm which default", StringComparison.Ordinal) ? installed : "" });
        var needs = new ToolNeeds { NodeMajor = 24 };
        var node = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "node");
        var steps = new StepRunner(host.Services);

        await new ToolInstaller(host.Services, steps).InstallAsync([node], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        Assert.IsFalse(steps.AnyFailed);
        CollectionAssert.Contains(host.Environment.GetVariable("PATH")!.Split(Path.PathSeparator), installed);
    }

    [TestMethod]
    public async Task TheNodeAPackageManagerInstalls_Should_ComeBeforeAnOlderOneOnThePath()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var host = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["PATH"] = "/usr/bin" });
        AllInstalled(host.Runner);
        host.Runner.On("node", "--version", 0, "v22.23.3");
        host.Runner.Executables["node"] = "/usr/local/bin/node";
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.Runner.Executables["sudo"] = "/usr/bin/sudo";
        var bin = Directory.CreateDirectory(Path.Combine(host.Root, "usr", "bin")).FullName;
        string[] installed = [.. new[] { "node", "npm", "npx" }.Select(name => Path.Combine(bin, name))];

        foreach (var file in installed)
        {
            File.WriteAllText(file, "");
        }

        var needs = new ToolNeeds { NodeMajor = 24 };
        var node = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "node");
        node = node with { Action = node.Action! with { InstalledExecutables = installed } };
        var steps = new StepRunner(host.Services);

        await new ToolInstaller(host.Services, steps).InstallAsync([node], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        var result = steps.Reports.Single(r => r.Id == "node").Result;
        var links = Path.Combine(host.Environment.BitDirectory, "bin", "node");
        var path = host.Environment.GetVariable("PATH")!.Split(Path.PathSeparator).ToList();

        Assert.AreEqual(StepStatus.Warning, result.Status, "/usr/local/bin/node still comes first on the PATH of the user's shell.");
        Assert.AreEqual(links, path[0]);
        CollectionAssert.Contains(path, "/usr/local/bin");
        Assert.AreEqual(installed[1], File.ResolveLinkTarget(Path.Combine(links, "npm"), returnFinalTarget: false)!.FullName);
    }

    [TestMethod]
    public async Task WindowsInstalls_Should_UseWinget()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        host.Runner.Executables["winget"] = @"C:\winget.exe";
        host.Runner.NotFound("node");
        host.Runner.NotFound("docker");

        var checks = await CheckAsync(host, new ToolNeeds { Aspire = true });
        var node = checks.Single(c => c.Tool.Id == "node").Action!;

        Assert.AreEqual(Elevation.Admin, node.Elevation);
        CollectionAssert.IsSubsetOf(new[] { "install", "--id", "OpenJS.NodeJS.LTS", "--exact" }, node.Commands[0].Arguments.ToArray());
        var docker = checks.Single(c => c.Tool.Id == "docker").Action!;
        Assert.AreEqual(Elevation.None, docker.Elevation, "Podman installs for the user, so it needs no administrator prompt of its own.");
        CollectionAssert.IsSubsetOf(new[] { "install", "--id", "Podman.CLI", "--silent" }, docker.Commands[0].Arguments.ToArray());
        CollectionAssert.Contains(docker.Commands[1].Arguments.ToArray(), @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run");
        StringAssert.Contains(docker.Commands[1].Arguments[^2], "machine init --now", "Signing in creates the machine when there is none yet.");
        Assert.IsLessThanOrEqualTo(260, docker.Commands[1].Arguments[^2].Replace(host.Root, @"C:\Users\ANameOfTwentyLetters", StringComparison.Ordinal).Length, "Windows runs no longer entry when the user signs in.");
        CollectionAssert.AreEqual(new[] { "machine", "init", "--now" }, docker.Commands[2].Arguments.ToArray());
        StringAssert.EndsWith(docker.Commands[2].FileName, @"Programs\Podman\podman.exe");

        host.Runner.On("wsl", "--status", 1);
        var afterWsl = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "docker").Action!;
        Assert.IsFalse(afterWsl.Commands.Any(c => c.Arguments.FirstOrDefault() is "machine"), "WSL needs a restart before Podman can create its machine.");
        host.Runner.On("wsl", "--status", 0);
        Assert.IsTrue(docker.Optional, "A project that runs without its containers doesn't fail on a missing container runtime.");
        Assert.IsFalse((await CheckAsync(host, new ToolNeeds { Aspire = true, ContainersRequired = true })).Single(c => c.Tool.Id == "docker").Action!.Optional);

        host.Runner.On("dotnet", "--version", 145);
        var dotnet = DotnetRoot(Path.Combine(host.Environment.GetVariable("ProgramFiles")!, "dotnet"));
        host.Runner.Executables["dotnet"] = Path.Combine(dotnet, "dotnet.exe");
        var stable = (await CheckAsync(host, new ToolNeeds { Sdk = new SdkRequirement("11.0.100") })).Single(c => c.Tool.Id == "dotnet-sdk").Action!;
        var preview = (await CheckAsync(host, new ToolNeeds { Sdk = new SdkRequirement("11.0.100-rc.1.26425.128", "disable") })).Single(c => c.Tool.Id == "dotnet-sdk").Action!;

        Assert.AreEqual(Elevation.Admin, preview.Elevation, "Program Files is an administrator's, also when bit runs as one and can write there.");
        StringAssert.Contains(stable.Commands[0].CommandLine, "winget install --id Microsoft.DotNet.SDK.11 --exact --version '11.0.100'");
        StringAssert.Contains(preview.Commands[0].CommandLine, "winget install --id Microsoft.DotNet.SDK.Preview --exact --version '11.0.100-rc.1.26425.128'");
        StringAssert.Contains(preview.Commands[0].CommandLine, "dotnet-install.ps1");
        StringAssert.Contains(preview.Commands[0].CommandLine, $"-InstallDir '{dotnet}'");
    }

    [TestMethod]
    public async Task TheAdministratorLog_Should_KeepEveryLineWhileBitReadsIt()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        var directory = Directory.CreateTempSubdirectory("bit-cli-admin-log-").FullName;
        var log = Path.Combine(directory, "install.log");
        var scriptPath = Path.Combine(directory, "install.ps1");
        var action = new ToolAction
        {
            ToolId = "chatty",
            Title = "Print a lot",
            Elevation = Elevation.Admin,
            Commands = [new ProcessSpec { FileName = "cmd.exe", Arguments = ["/d", "/c", "for /L %i in (1,1,200) do @echo line %i"], Timeout = TimeSpan.FromSeconds(60) }]
        };
        var script = System.Text.Encoding.UTF8.GetBytes(ToolInstaller.BuildWindowsScript([action], log, Path.Combine(directory, "results.json"), Path.Combine(directory, "cancel")));
        File.WriteAllBytes(scriptPath, script);

        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -EncodedCommand {ToolInstaller.EncodeBootstrap(scriptPath, script)}") { UseShellExecute = false, CreateNoWindow = true })!;

        while (process.HasExited is false)
        {
            if (File.Exists(log))
            {
                using var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                await reader.ReadToEndAsync();
            }

            await Task.Delay(5);
        }

        var lines = File.ReadAllLines(log);
        Assert.AreEqual("== Print a lot", lines[0]);
        Assert.AreEqual(201, lines.Length, string.Join(Environment.NewLine, lines.Take(5)));
        Assert.AreEqual("line 200", lines[^1].Trim());
        Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public void TheAdministratorLog_Should_TellWhichStepRunsAndWhatAFailedOneSaid()
    {
        var log = "== Install Git\r\nFound Git [Git.Git]\r\n  -\b\\\b|\r\nSuccessfully installed\n== Install WSL\nDownloading: 10%\r Downloading: 55%\n";

        var progress = ToolInstaller.AdministratorProgress(log, 7)!;
        StringAssert.Contains(progress, "Install WSL");
        StringAssert.Contains(progress, "Downloading: 55%");
        Assert.DoesNotContain("10%", progress);
        Assert.IsNull(ToolInstaller.AdministratorProgress("", 3));
        Assert.AreEqual("Successfully installed", ToolInstaller.AdministratorOutput(log, "Install Git"));
        Assert.AreEqual("Downloading: 55%", ToolInstaller.AdministratorOutput(log, "Install WSL"));
        Assert.IsNull(ToolInstaller.AdministratorOutput(log, "Install Docker Desktop"));
    }

    [TestMethod]
    public void TheAdministratorScript_Should_QuoteEverythingAndReportEachTool()
    {
        var actions = new[]
        {
            new ToolAction
            {
                ToolId = "long-paths",
                Title = "Enable Windows long paths",
                Elevation = Elevation.Admin,
                Commands = [new ProcessSpec { FileName = "reg.exe", Arguments = ["add", @"HKLM\SYSTEM\x", "/d", "it's 1"] }]
            },
            new ToolAction
            {
                ToolId = "node",
                Title = "Install Node.js LTS",
                Elevation = Elevation.Admin,
                SuccessExitCodes = [0, 3010],
                Commands = [new ProcessSpec { FileName = "winget", Arguments = ["install", "--id", "OpenJS.NodeJS.LTS"] }]
            }
        };

        var script = ToolInstaller.BuildWindowsScript(actions, @"C:\Temp\install.log", @"C:\Temp\results.json", @"C:\Temp\cancel");

        StringAssert.Contains(script, "& 'reg.exe' 'add' 'HKLM\\SYSTEM\\x' '/d' 'it''s 1'");
        StringAssert.Contains(script, "@(0, 3010) -contains $code");
    }

    [TestMethod]
    [DataRow("sv-SE")]
    [DataRow("fa-IR")]
    [DataRow("ar-SA")]
    [DataRow("he-IL")]
    public void TheAdministratorScript_Should_BeTheSameInEveryCulture(string culture)
    {
        var action = new ToolAction
        {
            ToolId = "node",
            Title = "Install Node.js LTS",
            SuccessExitCodes = [0, -1978335189],
            Commands = [new ProcessSpec { FileName = "winget", Arguments = ["install"] }]
        };

        string Script() => ToolInstaller.BuildWindowsScript([action], @"C:\Temp\install.log", @"C:\Temp\results.json", @"C:\Temp\cancel");

        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var expected = Script();

            CultureInfo.CurrentCulture = new CultureInfo(culture, useUserOverride: false);
            Assert.AreEqual(expected, Script());
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [TestMethod]
    public void TheAdministratorScript_Should_RunACommandInItsWorkingDirectory()
    {
        var action = new ToolAction
        {
            ToolId = "android",
            Title = "Install the Android SDK and Java",
            Commands = [new ProcessSpec { FileName = "dotnet", Arguments = ["build", "-t:InstallAndroidDependencies"], WorkingDirectory = @"C:\Projects\Contoso's" }]
        };

        var script = ToolInstaller.BuildWindowsScript([action], @"C:\Temp\install.log", @"C:\Temp\results.json", @"C:\Temp\cancel");
        var push = script.IndexOf("Push-Location -LiteralPath 'C:\\Projects\\Contoso''s'", StringComparison.Ordinal);
        var run = script.IndexOf("& 'dotnet' 'build' '-t:InstallAndroidDependencies'", StringComparison.Ordinal);
        var pop = script.IndexOf("Pop-Location", StringComparison.Ordinal);

        Assert.IsTrue(push >= 0 && push < run && run < pop, script);
    }

    [TestMethod]
    public async Task TheAdministratorScript_Should_StopACommandAtItsTimeoutAndHonorCancel()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        var directory = Directory.CreateTempSubdirectory("bit-cli-admin-").FullName;
        var log = Path.Combine(directory, "install.log");
        var results = Path.Combine(directory, "results.json");
        var cancel = Path.Combine(directory, "cancel");
        var scriptPath = Path.Combine(directory, "install.ps1");

        ToolAction Action(string id, string arguments, int seconds) => new()
        {
            ToolId = id,
            Title = id,
            Elevation = Elevation.Admin,
            Commands = [new ProcessSpec { FileName = "cmd.exe", Arguments = ["/d", "/c", arguments], Timeout = TimeSpan.FromSeconds(seconds) }]
        };

        async Task<string> RunAsync(params ToolAction[] actions)
        {
            var script = System.Text.Encoding.UTF8.GetBytes(ToolInstaller.BuildWindowsScript(actions, log, results, cancel));
            File.WriteAllBytes(scriptPath, script);

            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -EncodedCommand {ToolInstaller.EncodeBootstrap(scriptPath, script)}") { UseShellExecute = false, CreateNoWindow = true })!;
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(2));
            return File.ReadAllText(results);
        }

        var timed = await RunAsync(Action("quick", "exit 0", 60), Action("slow", "ping -n 60 127.0.0.1 >nul", 3));

        StringAssert.Contains(timed, "\"quick\":  0");
        StringAssert.Contains(timed, $"\"slow\":  {ToolInstaller.TimedOutCode}");

        File.WriteAllText(cancel, "cancel");
        var cancelled = await RunAsync(Action("skipped", "exit 0", 60));

        StringAssert.Contains(cancelled, $"\"skipped\":  {ToolInstaller.CancelledCode}");

        var original = System.Text.Encoding.UTF8.GetBytes(ToolInstaller.BuildWindowsScript([Action("quick", "exit 0", 60)], log, results, cancel));
        File.WriteAllBytes(scriptPath, original);
        var bootstrap = ToolInstaller.EncodeBootstrap(scriptPath, original);
        var marker = Path.Combine(directory, "tampered");
        File.WriteAllText(scriptPath, $"Set-Content -LiteralPath '{marker}' -Value 'ran'");

        using (var tampered = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -EncodedCommand {bootstrap}") { UseShellExecute = false, CreateNoWindow = true })!)
        {
            await tampered.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(1));
            Assert.AreEqual(87, tampered.ExitCode);
        }

        Assert.IsFalse(File.Exists(marker));
        Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public void TheBootstrap_Should_RunOnlyTheScriptItWasMadeFor()
    {
        var script = System.Text.Encoding.UTF8.GetBytes("Write-Output 'hi'");
        var bootstrap = System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(ToolInstaller.EncodeBootstrap(@"C:\Temp\it's\install.ps1", script)));

        StringAssert.Contains(bootstrap, @"[IO.File]::ReadAllBytes('C:\Temp\it''s\install.ps1')");
    }

    [TestMethod]
    public async Task TheHypervisorPlatform_Should_BeCheckedOnWindowsForTheAndroidEmulator()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        var android = new ToolNeeds { Platforms = new HashSet<Platform> { Platform.Web, Platform.Android } };

        host.Runner.On("powershell", "-NoProfile -NonInteractive -Command (Get-CimInstance Win32_OptionalFeature", 0, "2\r\n");
        var hypervisor = (await CheckAsync(host, android)).Single(c => c.Tool.Id == "hypervisor-platform");
        Assert.IsTrue(hypervisor.Needed);
        Assert.AreEqual(Elevation.Admin, hypervisor.Action!.Elevation);
        CollectionAssert.Contains(hypervisor.Action.Commands[0].Arguments.ToArray(), "/featurename:HypervisorPlatform");

        host.Runner.On("powershell", "-NoProfile -NonInteractive -Command (Get-CimInstance Win32_OptionalFeature", 0, "1\r\n");
        Assert.IsTrue((await CheckAsync(host, android)).Single(c => c.Tool.Id == "hypervisor-platform").Status.IsSatisfied);

        Assert.IsFalse((await CheckAsync(host, new ToolNeeds())).Any(c => c.Tool.Id == "hypervisor-platform"));
    }


    [TestMethod]
    public async Task DeveloperMode_Should_BeOfferedForMauiWithoutBeingNeeded()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);

        var maui = await CheckAsync(host, new ToolNeeds { Platforms = new HashSet<Platform> { Platform.Web, Platform.Android } });
        Assert.IsFalse(maui.Single(c => c.Tool.Id == "developer-mode").Needed);

        Assert.IsFalse((await CheckAsync(host, new ToolNeeds())).Any(c => c.Tool.Id == "developer-mode"));
        Assert.IsFalse((await CheckAsync(host, new ToolNeeds { Platforms = new HashSet<Platform> { Platform.Web, Platform.Linux } })).Any(c => c.Tool.Id == "developer-mode"), "The Linux app isn't a MAUI one.");
    }

    [TestMethod]
    public async Task Python_Should_BeNeededOnLinuxForTheNativeWebAssemblyBuild()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.Runner.NotFound("python3");

        var python = (await CheckAsync(host, new ToolNeeds { NativeWebAssembly = true })).Single(c => c.Tool.Id == "python");
        Assert.IsTrue(python.Needed);
        Assert.AreEqual("apt-get -o DPkg::Lock::Timeout=300 install -y python3", python.Action!.Commands.Single().CommandLine);

        Assert.IsFalse((await CheckAsync(host, new ToolNeeds())).Any(c => c.Tool.Id == "python"));
    }

    [TestMethod]
    [DataRow("apt-get", "apt-get -o DPkg::Lock::Timeout=300 install -y libgtk-4-1 libwebkitgtk-6.0-4 libsecret-tools xdg-utils")]
    [DataRow("dnf", "dnf install -y gtk4 webkitgtk6.0 libsecret xdg-utils")]
    [DataRow("pacman", "pacman -Syu --noconfirm --needed gtk4 webkitgtk-6.0 libsecret xdg-utils")]
    public async Task WhatTheLinuxAppRunsOn_Should_BeInstalledOnLinuxWithTheDistributionsPackages(string manager, string install)
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.Executables[manager] = $"/usr/bin/{manager}";
        host.Runner.Executables["xdg-open"] = "/usr/bin/xdg-open";
        host.Runner.On("ldconfig", "-p", 0, "1543 libs found in cache `/etc/ld.so.cache'\n\tlibgtk-4.so.1 (libc6,x86-64) => /lib/x86_64-linux-gnu/libgtk-4.so.1\n");
        var linux = new ToolNeeds { Platforms = new HashSet<Platform> { Platform.Web, Platform.Linux } };

        var gtk = (await CheckAsync(host, linux)).Single(c => c.Tool.Id == "gtk");

        Assert.IsTrue(gtk.Needed);
        Assert.AreEqual(Elevation.Sudo, gtk.Action!.Elevation);
        Assert.AreEqual(install, gtk.Action.Commands[^1].CommandLine);

        host.Runner.On("ldconfig", "-p", 0, "\tlibgtk-4.so.1 (libc6,x86-64) => /lib/x86_64-linux-gnu/libgtk-4.so.1\n\tlibwebkitgtk-6.0.so.4 (libc6,x86-64) => /lib/x86_64-linux-gnu/libwebkitgtk-6.0.so.4\n");
        host.Runner.Executables["secret-tool"] = "/usr/bin/secret-tool";
        Assert.IsTrue((await CheckAsync(host, linux)).Single(c => c.Tool.Id == "gtk").Status.IsSatisfied);

        Assert.IsFalse((await CheckAsync(host, new ToolNeeds())).Any(c => c.Tool.Id == "gtk"));
    }

    [TestMethod]
    public async Task WhatTheLinuxAppRunsOn_Should_BeLeftAloneElsewhereAndInCi()
    {
        var linux = new ToolNeeds { Platforms = new HashSet<Platform> { Platform.Web, Platform.Linux } };

        foreach (var os in new[] { HostOs.Windows, HostOs.MacOS })
        {
            using var host = new TestHost(os);
            AllInstalled(host.Runner);
            Assert.IsFalse((await CheckAsync(host, linux)).Any(c => c.Tool.Id == "gtk"), os.ToString());
        }

        using var ci = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["GITHUB_ACTIONS"] = "true" });
        AllInstalled(ci.Runner);
        Assert.IsFalse((await CheckAsync(ci, linux)).Any(c => c.Tool.Id == "gtk"), "CI builds the Linux app and never opens it.");
    }

    [TestMethod]
    public async Task VsCode_Should_BeNeededUnlessAnotherIdeIsChosenOrItRunsInCiOrADevContainer()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);

        Assert.IsTrue((await CheckAsync(host, new ToolNeeds())).Single(c => c.Tool.Id == "vscode").Needed);
        Assert.IsFalse((await CheckAsync(host, new ToolNeeds { Ide = IdeLocator.Rider })).Single(c => c.Tool.Id == "vscode").Needed);

        using var ci = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["GITHUB_ACTIONS"] = "true" });
        AllInstalled(ci.Runner);

        Assert.IsFalse((await CheckAsync(ci, new ToolNeeds())).Single(c => c.Tool.Id == "vscode").Needed);

        foreach (var variable in new[] { "REMOTE_CONTAINERS", "CODESPACES", "DEVCONTAINER" })
        {
            using var container = new TestHost(HostOs.Linux, new Dictionary<string, string> { [variable] = "true" });
            AllInstalled(container.Runner);

            Assert.IsFalse((await CheckAsync(container, new ToolNeeds())).Single(c => c.Tool.Id == "vscode").Needed, variable);
        }
    }

    [TestMethod]
    public async Task Ci_Should_LeaveDockerWslAndTheAspireCliAloneButTrustTheCertificateOnLinux()
    {
        using var ci = new TestHost(HostOs.Linux, new Dictionary<string, string> { ["GITHUB_ACTIONS"] = "true" });
        AllInstalled(ci.Runner);
        ci.Runner.NotFound("docker");
        ci.Runner.NotFound("aspire");
        ci.Runner.On("dotnet", "dev-certs", 1);

        var inCi = await CheckAsync(ci, new ToolNeeds { Aspire = true });

        Assert.IsFalse(inCi.Any(c => c.Tool.Id is "docker" or "aspire" or "wsl"), string.Join(", ", inCi.Select(c => c.Tool.Id)));
        Assert.IsTrue(inCi.Single(c => c.Tool.Id == "dev-cert").Needed);

        using var local = new TestHost(HostOs.Linux);
        AllInstalled(local.Runner);
        local.Runner.NotFound("docker");
        local.Runner.On("dotnet", "dev-certs", 1);

        var onLinux = await CheckAsync(local, new ToolNeeds { Aspire = true });

        Assert.IsTrue(onLinux.Single(c => c.Tool.Id == "docker").Needed);
        Assert.IsTrue(onLinux.Single(c => c.Tool.Id == "dev-cert").Action!.Optional);

        using var windowsCi = new TestHost(HostOs.Windows, new Dictionary<string, string> { ["GITHUB_ACTIONS"] = "true" });
        AllInstalled(windowsCi.Runner);
        windowsCi.Runner.On("dotnet", "dev-certs", 1);

        Assert.IsFalse((await CheckAsync(windowsCi, new ToolNeeds { Aspire = true })).Any(c => c.Tool.Id is "dev-cert" or "docker" or "wsl" or "aspire"));
    }

    [TestMethod]
    public async Task TheGitHubCli_Should_OnlyBeCheckedForAGitHubRepository()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.Runner.Executables["sudo"] = "/usr/bin/sudo";
        host.Runner.NotFound("gh");

        Assert.IsFalse((await CheckAsync(host, new ToolNeeds())).Any(c => c.Tool.Id == "gh"));

        var gh = (await CheckAsync(host, new ToolNeeds { GitHubRepo = true })).Single(c => c.Tool.Id == "gh");

        Assert.IsTrue(gh.Needed);
        CollectionAssert.Contains(gh.Action!.Commands.Select(c => c.CommandLine).ToList(), "apt-get -o DPkg::Lock::Timeout=300 install -y gh");
    }

    [TestMethod]
    public async Task AToolBitInstalls_Should_HaveItsTelemetryTurnedOff()
    {
        using var host = new TestHost(HostOs.MacOS);
        AllInstalled(host.Runner);
        host.Runner.NotFound("gh");
        var needs = new ToolNeeds { GitHubRepo = true };
        var gh = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "gh");
        host.Runner.On("brew", "install gh", _ =>
        {
            host.Runner.On("gh", "--version", 0, "gh version 2.83.0 (2026-11-20)").On("gh", "config", 0);
            return new ProcessResult { ExitCode = 0 };
        });

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([gh], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        Assert.IsTrue(host.Runner.Calls.Any(c => c.FileName == "gh" && c.Arguments.SequenceEqual(["config", "set", "telemetry", "disabled"])));
        Assert.AreEqual(StepStatus.Succeeded, steps.Reports.Single(r => r.Id == "gh-telemetry").Result.Status);
    }

    [TestMethod]
    public async Task AToolThatWasAlreadyThere_Should_KeepItsTelemetry()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        var needs = new ToolNeeds { Aspire = true, AspireVersion = new Version(13, 6, 0) };
        host.Runner.On("aspire", "--version", 0, "13.5.2+5b4c1f0");
        var outdated = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "aspire");
        host.Runner.On("dotnet", "tool update --global Aspire.Cli", _ =>
        {
            host.Runner.On("aspire", "--version", 0, "13.6.0+b33d222");
            return new ProcessResult { ExitCode = 0 };
        });

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([outdated], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        Assert.AreEqual(StepStatus.Succeeded, steps.Reports.Single(r => r.Id == "aspire").Result.Status);
        Assert.IsFalse(host.Runner.Calls.Any(c => c.FileName == "setx"), "The Aspire CLI was there before bit, so its setting stays its user's.");
        Assert.IsFalse(steps.Reports.Any(r => r.Id == "aspire-telemetry"));
    }

    [TestMethod]
    public async Task TheAspireCliBitInstalls_Should_HaveItsTelemetryTurnedOffForTheUserOnWindows()
    {
        const string optOut = "ASPIRE_CLI_TELEMETRY_OPTOUT";
        var inherited = Environment.GetEnvironmentVariable(optOut);

        try
        {
            using var windows = new TestHost(HostOs.Windows);
            AllInstalled(windows.Runner);
            var needs = new ToolNeeds { Aspire = true, AspireVersion = new Version(13, 6, 5) };
            windows.Runner.NotFound("aspire");
            var aspire = (await CheckAsync(windows, needs)).Single(c => c.Tool.Id == "aspire");
            windows.Runner.On("powershell", "-NoProfile", _ =>
            {
                windows.Runner.On("aspire", "--version", 0, "13.6.5+b33d222");
                return new ProcessResult { ExitCode = 0 };
            });

            var steps = new StepRunner(windows.Services);
            await new ToolInstaller(windows.Services, steps).InstallAsync([aspire], new ToolContext(windows.Environment, windows.Runner, needs, PackageManagers.Detect(windows.Environment, windows.Runner)), CancellationToken.None);

            Assert.IsTrue(windows.Runner.Calls.Any(c => c.FileName == "setx" && c.Arguments.SequenceEqual([optOut, "true"])));
            Assert.AreEqual("true", windows.Environment.GetVariable(optOut), "The aspire commands the rest of the run starts are covered too.");
            Assert.AreEqual(StepStatus.Succeeded, steps.Reports.Single(r => r.Id == "aspire-telemetry").Result.Status);

            using var linux = new TestHost(HostOs.Linux);
            AllInstalled(linux.Runner);
            linux.Runner.NotFound("aspire");
            aspire = (await CheckAsync(linux, needs)).Single(c => c.Tool.Id == "aspire");
            linux.Runner.On("sh", "-c", _ =>
            {
                linux.Runner.On("aspire", "--version", 0, "13.6.5+b33d222");
                return new ProcessResult { ExitCode = 0 };
            });

            steps = new StepRunner(linux.Services);
            await new ToolInstaller(linux.Services, steps).InstallAsync([aspire], new ToolContext(linux.Environment, linux.Runner, needs, PackageManagers.Detect(linux.Environment, linux.Runner)), CancellationToken.None);

            Assert.AreEqual(StepStatus.Succeeded, steps.Reports.Single(r => r.Id == "aspire-telemetry").Result.Status);
            CollectionAssert.Contains(File.ReadAllLines(Path.Combine(linux.Home, ".bashrc")), $"export {optOut}=true", "With no shell profile yet, bit makes the shell's first.");
        }
        finally
        {
            Environment.SetEnvironmentVariable(optOut, inherited);
        }
    }

    [TestMethod]
    public async Task Cloudflared_Should_BeInstalledUpFrontForBitShareButNotInCi()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);

        var cloudflared = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "cloudflared");
        Assert.AreEqual(ToolState.Missing, cloudflared.Status.State);
        Assert.IsTrue(cloudflared.Needed, "bit setup and bit new install it by default, as the project's AGENTS.md has agents offer a bit share link.");
        Assert.AreEqual(Elevation.None, cloudflared.Action!.Elevation);
        Assert.IsNotNull(cloudflared.Action.Download, "It's bit share's own download, into bit's tools folder.");
        Assert.AreEqual(0, cloudflared.Action.Commands.Count);

        host.GiveCloudflared();
        var installed = (await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "cloudflared");
        Assert.AreEqual(ToolStatus.Installed(Cloudflared.Version), installed.Status);

        using var container = new TestHost(HostOs.Linux, variables: new Dictionary<string, string> { ["DEVCONTAINER"] = "true" });
        AllInstalled(container.Runner);
        Assert.IsFalse((await CheckAsync(container, new ToolNeeds { Aspire = true })).Any(c => c.Tool.Id == "cloudflared"));

        using var ci = new TestHost(HostOs.Linux, variables: new Dictionary<string, string> { ["GITHUB_ACTIONS"] = "true" });
        AllInstalled(ci.Runner);
        Assert.IsFalse((await CheckAsync(ci, new ToolNeeds { Aspire = true })).Any(c => c.Tool.Id == "cloudflared"));
    }

    [TestMethod]
    public void AToolBitDownloads_Should_ReplaceItsOlderVersion()
    {
        using var host = new TestHost();
        var tools = Path.Combine(host.Environment.BitDirectory, "tools");
        string AFile(params string[] path)
        {
            var file = Path.Combine([tools, .. path]);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "");
            return file;
        }

        var older = AFile("cloudflared", "2026.1.0", "cloudflared");
        var settings = AFile("cloudflared", "config.yml");
        var another = AFile("oasdiff", "1.0.0", "oasdiff");

        VerifiedDownload.Install(AFile("cloudflared", "2026.2.0", "cloudflared.download"), Path.Combine(tools, "cloudflared", "2026.2.0", "cloudflared"));

        Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(older)));
        Assert.IsTrue(File.Exists(settings) && File.Exists(another) && File.Exists(Path.Combine(tools, "cloudflared", "2026.2.0", "cloudflared")));
    }

    [TestMethod]
    public async Task Cloudflared_Should_FollowTheToolsOptionsLikeTheRest()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.NotFound("node");
        var needs = new ToolNeeds { Aspire = true };

        var byDefault = await NewWorkflow.ChooseToolsAsync(host.Services, needs, [], requestedGiven: false, interactive: false, hardware: null, CancellationToken.None);
        CollectionAssert.AreEquivalent(new[] { "node", "cloudflared" }, byDefault.Select(c => c.Tool.Id).ToArray());

        var named = await NewWorkflow.ChooseToolsAsync(host.Services, needs, ["node"], requestedGiven: true, interactive: false, hardware: null, CancellationToken.None);
        CollectionAssert.AreEqual(new[] { "node" }, named.Select(c => c.Tool.Id).ToArray());

        var onlyIt = await NewWorkflow.ChooseToolsAsync(host.Services, needs, ["cloudflared"], requestedGiven: true, interactive: false, hardware: null, CancellationToken.None);
        CollectionAssert.AreEqual(new[] { "cloudflared" }, onlyIt.Select(c => c.Tool.Id).ToArray());
    }

    [TestMethod]
    public async Task ACloudflaredThatDoesntDownload_Should_BeAWarningThatLeavesNothingBehind()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        var needs = new ToolNeeds { Aspire = true };
        var cloudflared = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "cloudflared");
        var planted = new byte[3 * 1024 * 1024];
        using var handler = new Download(planted);
        host.Services.Http = handler;
        var checkedCalls = host.Runner.Calls.Count;

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([cloudflared], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        var result = steps.Reports.Single(r => r.Id == "cloudflared").Result;
        Assert.AreEqual(Cloudflared.ReleaseFileUrl("cloudflared-linux-amd64"), handler.RequestedUrl);
        Assert.AreEqual(StepStatus.Warning, result.Status, "Only bit share needs it, and it downloads it again.");
        Assert.IsFalse(steps.AnyFailed);
        Assert.IsFalse(Cloudflared.IsInstalled(host.Environment));
        Assert.AreEqual(checkedCalls, host.Runner.Calls.Count, "bit runs nothing to install it, and it has no telemetry to turn off.");
    }

    [TestMethod]
    public async Task TheAspireCliBitInstalls_Should_HaveItsTelemetryTurnedOffInTheShellProfileItsInstallerEdited()
    {
        const string optOut = "ASPIRE_CLI_TELEMETRY_OPTOUT";
        var inherited = Environment.GetEnvironmentVariable(optOut);

        try
        {
            foreach (var (shell, profile, line) in new[]
            {
                ("/bin/zsh", ".zshrc", $"export {optOut}=true"),
                ("/usr/bin/fish", Path.Combine("fish", "config.fish"), $"set -gx {optOut} true"),
                ("/bin/bash", ".bashrc", $"export {optOut}=true")
            })
            {
                using var host = new TestHost(HostOs.MacOS, variables: new Dictionary<string, string> { ["SHELL"] = shell });
                AllInstalled(host.Runner);
                host.Runner.NotFound("aspire");
                var needs = new ToolNeeds { Aspire = true, AspireVersion = new Version(13, 6, 5) };
                // fish reads its profile from XDG_CONFIG_HOME, the rest from the home folder
                var path = Path.Combine(shell.EndsWith("fish", StringComparison.Ordinal) ? host.Environment.GetVariable("XDG_CONFIG_HOME")! : host.Home, profile);

                // What install.sh does: it adds its PATH line to the shell's first profile that exists, and creates one when there's none
                host.Runner.On("sh", "-c", _ =>
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.AppendAllText(path, "\n# Added by get-aspire-cli.sh\nexport PATH=\"$HOME/.aspire/bin:$PATH\"\n");
                    host.Runner.On("aspire", "--version", 0, "13.6.5+b33d222");
                    return new ProcessResult { ExitCode = 0 };
                });

                for (var run = 0; run < 2; run++)
                {
                    host.Environment.SetVariable(optOut, "");
                    host.Runner.NotFound("aspire");
                    var aspire = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "aspire");
                    var steps = new StepRunner(host.Services);
                    await new ToolInstaller(host.Services, steps).InstallAsync([aspire], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

                    Assert.AreEqual(StepStatus.Succeeded, steps.Reports.Single(r => r.Id == "aspire-telemetry").Result.Status, shell);
                    Assert.AreEqual("true", host.Environment.GetVariable(optOut), "The aspire commands the rest of the run starts are covered too.");
                }

                Assert.AreEqual(1, File.ReadAllLines(path).Count(l => l == line), $"{shell}: the line is added once, however often bit installs it.");
                Assert.IsTrue(File.ReadAllText(path).Contains("# Added by get-aspire-cli.sh", StringComparison.Ordinal), "The installer's own lines stay.");
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(optOut, inherited);
        }
    }

    [TestMethod]
    public async Task TheSdkBitInstalls_Should_HaveItsTelemetryTurnedOffWithoutTurningOffBits()
    {
        const string optOut = "DOTNET_CLI_TELEMETRY_OPTOUT";
        var inherited = Environment.GetEnvironmentVariable(optOut);

        try
        {
            using var host = new TestHost(HostOs.Linux, variables: new Dictionary<string, string> { ["SHELL"] = "/bin/bash" });
            AllInstalled(host.Runner);
            host.Runner.On("dotnet", "--version", 145);
            host.Runner.Executables["dotnet"] = Path.Combine(DotnetRoot(Path.Combine(host.Home, ".dotnet")), "dotnet");
            var needs = new ToolNeeds { Sdk = new SdkRequirement("10.0.100") };
            var sdk = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dotnet-sdk");
            host.Runner.On("sh", "-c", _ =>
            {
                host.Runner.On("dotnet", "--version", 0, "10.0.100");
                return new ProcessResult { ExitCode = 0 };
            });

            var steps = new StepRunner(host.Services);
            await new ToolInstaller(host.Services, steps).InstallAsync([sdk], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

            Assert.AreEqual(StepStatus.Succeeded, steps.Reports.Single(r => r.Id == "dotnet-sdk-telemetry").Result.Status);
            CollectionAssert.Contains(File.ReadAllLines(Path.Combine(host.Home, ".bashrc")), $"export {optOut}=1", "Microsoft's install script edits no profile, so bit makes one.");
            Assert.AreEqual("1", host.Environment.GetVariable(optOut), "The dotnet commands the rest of the run starts are covered too.");
            Assert.AreEqual(TelemetryLevel.All, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true).Level, "bit set the variable for the SDK, not for itself.");
        }
        finally
        {
            Environment.SetEnvironmentVariable(optOut, inherited);
        }
    }

    [TestMethod]
    [DataRow("1")]
    [DataRow("0")]
    public async Task TheSdkOfAUserWhoChoseItsTelemetry_Should_StayAsTheyLeftIt_AndLeaveBitsAlone(string optOut)
    {
        using var host = new TestHost(HostOs.Linux, variables: new Dictionary<string, string> { ["SHELL"] = "/bin/bash", ["DOTNET_CLI_TELEMETRY_OPTOUT"] = optOut });
        AllInstalled(host.Runner);
        host.Runner.On("dotnet", "--version", 145);
        host.Runner.Executables["dotnet"] = Path.Combine(DotnetRoot(Path.Combine(host.Home, ".dotnet")), "dotnet");
        var needs = new ToolNeeds { Sdk = new SdkRequirement("10.0.100") };
        var sdk = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dotnet-sdk");
        host.Runner.On("sh", "-c", _ =>
        {
            host.Runner.On("dotnet", "--version", 0, "10.0.100");
            return new ProcessResult { ExitCode = 0 };
        });

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([sdk], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        Assert.IsFalse(File.Exists(Path.Combine(host.Home, ".bashrc")));
        Assert.AreEqual(TelemetryLevel.All, TelemetryDecision.Resolve(host.Environment, host.Services.Settings, canSend: true).Level, "It is the .NET SDK's switch, not bit's.");
    }

    [TestMethod]
    public async Task Homebrew_Should_StopItsAnalyticsBeforeInstallingAnythingElse()
    {
        using var host = new TestHost(HostOs.MacOS);
        host.Runner.NotFound("node");
        host.Runner.On("git", "--version", 0, "git version 2.47.1");
        host.Runner.On("bash", "-c", _ =>
        {
            host.Runner.Executables["brew"] = "/opt/homebrew/bin/brew";
            return new ProcessResult { ExitCode = 0 };
        });

        var context = new ToolContext(host.Environment, host.Runner, new ToolNeeds(), new PackageManagers { HasSudo = true });
        var checks = await ToolCatalog.CheckAsync(context, CancellationToken.None);
        var steps = new StepRunner(host.Services);

        await new ToolInstaller(host.Services, steps).InstallAsync([checks.Single(c => c.Tool.Id == "homebrew"), checks.Single(c => c.Tool.Id == "node")], context, CancellationToken.None);

        var calls = host.Runner.Calls.Select(c => string.Join(' ', [c.FileName, .. c.Arguments])).ToList();
        var analyticsOff = calls.IndexOf("/opt/homebrew/bin/brew analytics off");

        Assert.AreNotEqual(-1, analyticsOff, string.Join(" | ", calls));
        Assert.IsLessThan(calls.IndexOf("/opt/homebrew/bin/brew install node"), analyticsOff);
    }

    [TestMethod]
    public async Task VsCodeBitInstalls_Should_KeepItsOwnTelemetry()
    {
        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);
        host.Runner.Executables.Remove("code");
        host.Runner.Executables["winget"] = @"C:\winget.exe";
        var vscode = (await CheckAsync(host, new ToolNeeds())).Single(c => c.Tool.Id == "vscode");
        host.Runner.On("winget", "install --id Microsoft.VisualStudioCode", _ =>
        {
            host.Runner.Executables["code"] = typeof(ToolTests).Assembly.Location;
            return new ProcessResult { ExitCode = 0 };
        });

        var steps = new StepRunner(host.Services);
        await new ToolInstaller(host.Services, steps).InstallAsync([vscode], new ToolContext(host.Environment, host.Runner, new ToolNeeds(), PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        Assert.IsFalse(File.Exists(Path.Combine(host.Root, "AppData", "Code", "User", "settings.json")), "VS Code's telemetry setting caps bit's own in its extension, so it stays as VS Code ships it.");
        Assert.IsFalse(steps.Reports.Any(r => r.Id == "vscode-telemetry"));
    }

    [TestMethod]
    public async Task TheDevelopmentCertificate_Should_BeNeededWithOrWithoutAspire()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.On("dotnet", "dev-certs", 1);

        Assert.IsTrue((await CheckAsync(host, new ToolNeeds { Aspire = false })).Single(c => c.Tool.Id == "dev-cert").Needed);
        Assert.IsTrue((await CheckAsync(host, new ToolNeeds { Aspire = true })).Single(c => c.Tool.Id == "dev-cert").Needed);
    }

    [TestMethod]
    public async Task WindowsLongPaths_Should_BeNeededForEveryProject()
    {
        if (OperatingSystem.IsWindows() is false)
            return;

        using var host = new TestHost(HostOs.Windows);
        AllInstalled(host.Runner);

        Assert.IsTrue((await CheckAsync(host, new ToolNeeds())).Single(c => c.Tool.Id == "long-paths").Needed);
    }

    [TestMethod]
    public async Task AnOptionalToolThatFails_Should_OnlyWarn()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.On("dotnet", "dev-certs https --check", 1);
        host.Runner.On("dotnet", "dev-certs https --trust", 1, "There was an error trusting the HTTPS developer certificate.");
        var needs = new ToolNeeds { Aspire = true };
        var devCert = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dev-cert");
        var steps = new StepRunner(host.Services);

        await new ToolInstaller(host.Services, steps).InstallAsync([devCert], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        Assert.AreEqual(StepStatus.Warning, steps.Reports.Single().Result.Status);
        Assert.IsFalse(steps.AnyFailed);
    }

    [TestMethod]
    public async Task ACertificateTrustedForSomeClientsOnLinux_Should_SucceedWithANote()
    {
        using var host = new TestHost(HostOs.Linux);
        AllInstalled(host.Runner);
        host.Runner.On("dotnet", "dev-certs https --check", call => new ProcessResult { ExitCode = host.Runner.Calls.Any(c => c.Arguments is ["dev-certs", "https", "--trust"]) && call.Environment?["SSL_CERT_DIR"]?.StartsWith($"{host.Home}/.aspnet/dev-certs/trust:", StringComparison.Ordinal) is true ? 0 : 7 });
        host.Runner.On("dotnet", "dev-certs https --trust", 4, "There was an error trusting the HTTPS developer certificate. It will be trusted by some clients but not by others.");
        var needs = new ToolNeeds { Aspire = true };
        var devCert = (await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dev-cert");
        var steps = new StepRunner(host.Services);

        await new ToolInstaller(host.Services, steps).InstallAsync([devCert], new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner)), CancellationToken.None);

        var result = steps.Reports.Single().Result;
        Assert.AreEqual(StepStatus.Succeeded, result.Status);
        Assert.IsNull(result.FollowUp);
        Assert.IsTrue((await CheckAsync(host, needs)).Single(c => c.Tool.Id == "dev-cert").Status.IsSatisfied, "The next run doesn't trust it again.");
    }

    private static async Task<IReadOnlyList<ToolCheck>> CheckAsync(TestHost host, ToolNeeds needs)
    {
        var context = new ToolContext(host.Environment, host.Runner, needs, PackageManagers.Detect(host.Environment, host.Runner));
        return await ToolCatalog.CheckAsync(context, CancellationToken.None);
    }

    private static string DotnetRoot(string directory)
    {
        Directory.CreateDirectory(Path.Combine(directory, "host", "fxr"));
        return directory;
    }

    private static string NuGetSources(string name, string state, string url = "https://api.nuget.org/v3/index.json")
        => $"Registered Sources:\n  1.  {name} [{state}]\n      {url}\n  2.  Microsoft Visual Studio Offline Packages [Enabled]\n      C:\\Program Files (x86)\\Microsoft SDKs\\NuGetPackages\\\n";

    private sealed class Download(byte[] content) : HttpMessageHandler
    {
        public string? RequestedUrl { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedUrl = request.RequestUri?.ToString();
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
        }
    }

    private static void AllInstalled(FakeProcessRunner runner)
    {
        runner.On("git", "--version", 0, "git version 2.47.1");
        runner.On("node", "--version", 0, "v24.9.0");
        runner.On("docker", "version", 0, "28.5.1");
        runner.On("docker", "--version", 0, "Docker version 28.5.1");
        runner.On("aspire", "--version", 0, "13.6.0+abc");
        runner.On("dotnet", "dev-certs", 0);
        runner.On("dotnet", "--list-sdks", 0, "10.0.401 [/usr/share/dotnet/sdk]");
        runner.On("dotnet", "nuget list source", 0, NuGetSources("nuget.org", "Enabled"));
        runner.On("wsl", "--status", 0);
        runner.On("xcodebuild", "-version", 0, "Xcode 26.0");
        runner.Executables["code"] = typeof(ToolTests).Assembly.Location;
        runner.Executables["brew"] = "/opt/homebrew/bin/brew";
        runner.Executables["curl"] = "/usr/bin/curl";
    }
}
