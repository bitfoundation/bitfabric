using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;
using Bit.Cli.Tests.Infrastructure;
using Bit.Cli.Tools;

namespace Bit.Cli.Tests;

[TestClass]
public class DoctorTests
{
    [TestMethod]
    public async Task Fix_Should_CheckAgainAndListWhatIsLeftToTheUser()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.NotFound("node");
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("doctor", "--fix"), "Nobody gave bit the rights to install Node.js.");

        StringAssert.Contains(host.Output, "sudo apt-get -o DPkg::Lock::Timeout=300 install -y nodejs");
        StringAssert.Contains(host.FlatOutput, "Still missing Node.js");
    }

    [TestMethod]
    public async Task Fix_Should_PassOnceTheToolIsThere()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.NotFound("node");
        host.Runner.Executables["apt-get"] = "/usr/bin/apt-get";
        host.Runner.Executables["sudo"] = "/usr/bin/sudo";
        host.Runner.On("sudo", "-n /usr/bin/apt-get -o DPkg::Lock::Timeout=300 install -y nodejs", _ =>
        {
            host.Runner.On("node", "--version", 0, "v99.0.0");
            return new ProcessResult { ExitCode = 0 };
        });

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("doctor", "--fix"), host.Output);
    }

    [TestMethod]
    public async Task WhatIsOnlyRecommended_Should_NotFailTheCheck()
    {
        using var host = new TestHost(HostOs.Linux);
        host.AllToolsInstalled();
        host.Runner.Executables.Remove("code");
        File.Delete(Cloudflared.ExecutablePath(host.Environment));

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("doctor", "--platforms", "android"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Install what's recommended with bit doctor --platforms android --fix");
    }

    [TestMethod]
    public void WhatIsLeft_Should_StandUnderTheStepItBelongsTo()
    {
        using var host = new TestHost();
        var steps = new StepRunner(host.Services);
        steps.Add("docker", StepResult.Warning("Install Docker Engine needs sudo", "run it yourself", "sudo systemctl start docker"));
        steps.Add("node", StepResult.Failed("Couldn't install Node.js LTS", "exit code 6", "apt-get install -y nodejs", hint: "Could not resolve host"));
        host.Services.HasNewPath = true;

        NewWorkflow.WriteToFinish(host.Services, steps);

        StringAssert.Contains(host.FlatOutput, "Could not resolve host");
        StringAssert.Contains(host.FlatOutput, "Install Docker Engine needs sudo: sudo systemctl start docker");
        StringAssert.Contains(host.FlatOutput, "Couldn't install Node.js LTS: apt-get install -y nodejs Open a new terminal");
    }
}
