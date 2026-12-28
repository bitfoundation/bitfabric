using Bit.Fabric.Shared.Features.Monitoring;

namespace Bit.Fabric.Tests.Features.Monitoring;

[TestClass, TestCategory("FastTest")]
public class ProjectConnectionProblemsTests
{
    /// <summary>The app says its reason in English, whose full stop stands before the sentence in Persian and Arabic unless the reason keeps its own direction.</summary>
    [TestMethod]
    public void TheAppsOwnReason_Should_KeepItsDirection_InARightToLeftSentence()
    {
        const string reason = "The user's security changed since the approval, such as a new password.";
        var rightToLeft = CultureInfoManager.SupportedCultures.Select(supported => supported.Culture).Where(culture => culture.TextInfo.IsRightToLeft).ToArray();

        Assert.IsNotEmpty(rightToLeft);

        foreach (var culture in rightToLeft)
        {
            Assert.EndsWith(MonitoringWords.Isolated(reason), ProjectConnectionProblems.Describe(ProjectConnectionProblems.Of(ProjectConnectionProblems.NoLongerAccepted, reason), culture)!, culture.Name);
        }
    }
}
