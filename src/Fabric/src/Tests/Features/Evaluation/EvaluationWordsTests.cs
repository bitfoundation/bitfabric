using Bit.Fabric.Server.Api.Features.Evaluation;

namespace Bit.Fabric.Tests.Features.Evaluation;

/// <summary>
/// What the evaluation is told and what the home page's examples ask it, which its answers echo: a serious product is
/// anything that isn't a prototype or an MVP, and building one never takes months (bitfabric-internal/specs/product.md,
/// Positioning and message, 2026-11-28; bitfoundation/bitfabric#128).
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class EvaluationWordsTests
{
    private static readonly string[] Examples =
    [
        nameof(AppStrings.AppHomeFactCheckStoreNeeds),
        nameof(AppStrings.AppHomeFactCheckCrmNeeds),
        nameof(AppStrings.AppHomeFactCheckPosNeeds),
        nameof(AppStrings.AppHomeFactCheckBookingsNeeds),
        nameof(AppStrings.AppHomeFactCheckFieldServiceNeeds)
    ];

    [TestMethod]
    public void TheEvaluation_Should_KnowWhatASeriousProductIs_AndNeverEstimateABuildInMonths()
    {
        Assert.Contains("A serious product is anything that isn't a prototype or an MVP", EvaluationPrompt.Instructions);
        Assert.Contains("Never say or estimate that building it takes months", EvaluationPrompt.Instructions);
        Assert.DoesNotContain("in time,", EvaluationPrompt.Instructions, "It isn't asked what building costs in time.");
        Assert.DoesNotContain("in time,", EvaluationMcpServer.Definition.Description!, "Nor does the tool promise it.");
    }

    [TestMethod]
    [DataRow("en-US", new[] { "prototype or an MVP" }, new[] { "years", "long run", "months" })]
    [DataRow("fa-IR", new[] { "Prototype یا MVP" }, new[] { "سال‌ها", "ماه‌ها" })]
    public void TheExamples_Should_SayNotAPrototypeOrAnMvp_AndNothingOfYears(string culture, string[] say, string[] neverSay)
    {
        foreach (var key in Examples)
        {
            var text = AppStrings.ResourceManager.GetString(key, new CultureInfo(culture))!;

            foreach (var words in say)
                Assert.Contains(words, text, $"{key} in {culture}");

            foreach (var words in neverSay)
                Assert.DoesNotContain(words, text, StringComparison.OrdinalIgnoreCase, $"{key} in {culture} says nothing of \"{words}\".");
        }
    }
}
