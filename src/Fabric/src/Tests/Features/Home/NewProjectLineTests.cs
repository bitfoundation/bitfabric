using Bit.Fabric.Client.Core.Components.Pages.NewProject.Data;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// The bit new line on the new project page (bitfabric-internal/specs/getting-started.md, The wizard): each yes/no option
/// it writes says yes or no, never true, false or a bare flag.
/// </summary>
[TestClass]
public class NewProjectLineTests
{
    [TestMethod, TestCategory("FastTest")]
    public void EveryYesNoOption_Should_SayYesOrNo()
    {
        var answers = new NewProjectAnswers
        {
            Name = "Bluebird",
            Computer = NewProjectComputer.Linux,
            IsMultiTenant = false,
            HasAssistant = false,
            HasPush = false,
            Errors = NewProjectErrors.Sentry,
            IsOffline = true,
            TemplateOptions = new Dictionary<string, string> { ["aspire"] = "false", ["ads"] = "true" }
        };

        var words = answers.BitNewArguments.Split(' ');

        foreach (var (option, value) in new[] { ("--multitenant", "no"), ("--signalR", "no"), ("--notification", "no"), ("--sentry", "yes"), ("--offlineDb", "yes"), ("--aspire", "no"), ("--ads", "yes"), ("--github-repo", "yes") })
        {
            Assert.AreEqual(value, words.SkipWhile(w => w != option).Skip(1).FirstOrDefault(), answers.BitNewArguments);
        }

        Assert.DoesNotContain("true", words, answers.BitNewArguments);
        Assert.DoesNotContain("false", words, answers.BitNewArguments);
        var tryLine = (answers with { Goal = NewProjectGoal.Try }).BitNewArguments;
        Assert.AreEqual("yes", tryLine.Split(' ').SkipWhile(w => w != "--sample").Skip(1).FirstOrDefault(), tryLine);
    }
}
