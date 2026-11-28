using Bit.Fabric.Server.Api.Features.Evaluation;

namespace Bit.Fabric.Tests.Features.Evaluation;

/// <summary>
/// What the evaluation is told and what the home page's examples ask it, which its answers echo: a serious product is
/// anything that isn't a prototype or an MVP, and the AI's work on it gets no estimate in time or money
/// (bitfabric-internal/specs/product.md, Positioning and message, 2026-11-28; bitfabric-internal/.agents/product-marketing.md,
/// Claims; bitfoundation/bitfabric#128).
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
    public void TheEvaluation_Should_KnowWhatASeriousProductIs_AndNeverEstimateTheAiWork()
    {
        Assert.Contains("A serious product is anything that isn't a prototype or an MVP", EvaluationPrompt.Instructions);
        Assert.Contains("Never say or estimate how long building it takes, or what the AI's work on it costs in money", EvaluationPrompt.Instructions);

        // Nothing it is told, nor the tool, nor the prompt the home page hands a visitor's AI, asks how long or how much
        (string Text, string Where)[] texts =
        [
            (EvaluationPrompt.Instructions, "The instructions"),
            (EvaluationMcpServer.Definition.Description!, "The tool"),
            (EvaluationMcpServer.Definition.InputSchema.GetRawText(), "The tool's input"),
            (AppStrings.AppHomeFactCheckPrompt, "The home page's prompt")
        ];
        foreach (var (text, where) in texts)
        {
            foreach (var words in new[] { "in time,", "time, money", "money and skills", "comes fast", "time to launch" })
                Assert.DoesNotContain(words, text, StringComparison.OrdinalIgnoreCase, $"{where} asks nothing of \"{words}\".");
        }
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
