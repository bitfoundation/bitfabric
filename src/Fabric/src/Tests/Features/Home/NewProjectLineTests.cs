using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// The line the new project page hands the visitor (bitfabric-internal/specs/getting-started.md): every switch in it is
/// written with yes or no, which a visitor reads more easily than true or false or a bare flag, and a switch it leaves at
/// bit CLI's default stays out of it. The switches come first, so the --yes at its end follows an option's value.
/// </summary>
[TestClass]
public class NewProjectLineTests
{
    [TestMethod, TestCategory("FastTest")]
    public void EverySwitch_Should_BeWrittenYesOrNo()
    {
        var answers = new NewProjectAnswers
        {
            Name = "Bluebird",
            Goal = NewProjectGoal.Try,
            Computer = NewProjectComputer.Linux,
            IsMultiTenant = false,
            HasAssistant = false,
            HasPush = false,
            Errors = NewProjectErrors.Sentry,
            IsOffline = true,
            TemplateOptions = new Dictionary<string, string> { ["redis"] = "true", ["aspire"] = "false", ["framework"] = "net10.0" }
        };

        var words = answers.BitNewArguments.Split(' ');

        foreach (var (option, value) in new[] { ("--multitenant", "no"), ("--signalR", "no"), ("--notification", "no"), ("--sentry", "yes"), ("--offlineDb", "yes"), ("--sample", "yes"), ("--redis", "yes"), ("--aspire", "no"), ("--github-repo", "yes") })
        {
            Assert.AreEqual(value, words[Array.IndexOf(words, option) + 1], option);
        }

        Assert.DoesNotContain("--framework", words, "net10.0 is bit CLI's own default.");
        Assert.DoesNotContain(word => word is "true" or "false", words, answers.BitNewArguments);
        Assert.DoesNotContain("--github-repo", (answers with { HasGitHubRepo = false }).BitNewArguments.Split(' '), "No repository is bit CLI's own default.");
    }

    [TestMethod, TestCategory("FastTest")]
    public void TheSwitches_Should_ComeFirst_SoYesEndsTheLineAfterAValue()
    {
        var answers = new NewProjectAnswers { Name = "Bluebird", Computer = NewProjectComputer.Windows, IsMultiTenant = false, Look = NewProjectLook.Material };

        Assert.AreEqual("new Bluebird --multitenant no --redis yes --github-repo yes --database PostgreSQL --framework net11.0 --filesStorage S3 --theme Material --yes", answers.BitNewArguments);
        Assert.AreEqual("new Bluebird --redis yes --github-repo yes --database PostgreSQL --framework net11.0 --filesStorage S3 --platforms android --yes",
            (answers with { IsMultiTenant = true, Look = NewProjectLook.Fluent2, PickedDevices = [NewProjectDevice.Android] }).BitNewArguments);
    }
}
