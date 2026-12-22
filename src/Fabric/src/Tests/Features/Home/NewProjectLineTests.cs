using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// The line the new project page hands the visitor (bitfabric-internal/specs/getting-started.md) carries each of their
/// answers to bit CLI.
/// </summary>
[TestClass]
public class NewProjectLineTests
{
    [TestMethod, TestCategory("FastTest")]
    public void EveryAnswer_Should_ReachTheLine()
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
            PickedDevices = [NewProjectDevice.Android],
            TemplateOptions = new Dictionary<string, string> { ["redis"] = "true", ["aspire"] = "false", ["framework"] = "net10.0" }
        };

        var words = answers.BitNewArguments.Split(' ');

        foreach (var (option, value) in new[] { ("--multitenant", "no"), ("--signalR", "no"), ("--notification", "no"), ("--sentry", "yes"), ("--offlineDb", "yes"), ("--sample", "yes"), ("--redis", "yes"), ("--aspire", "no"), ("--github-repo", "yes"), ("--platforms", "android") })
        {
            Assert.AreEqual(value, words[Array.IndexOf(words, option) + 1], option);
        }

        var real = (answers with { Goal = NewProjectGoal.Real, PickedDatabase = NewProjectDatabase.SqlServer }).BitNewArguments.Split(' ');
        Assert.AreEqual("SqlServer", real[Array.IndexOf(real, "--database") + 1]);
    }
}
