using Bit.Fabric.Client.Core.Components.Pages.NewProject.Data;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// The line the new project page hands the visitor (bitfabric-internal/specs/getting-started.md): every switch in it is
/// written with yes or no, which a visitor reads more easily than true or false or a bare flag, and a switch it leaves at
/// bit CLI's default stays out of it.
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
}
