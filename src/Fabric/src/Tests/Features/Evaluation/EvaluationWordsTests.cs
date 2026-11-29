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
            (EvaluationMcpServer.AskDefinition.Description!, "The question tool"),
            (EvaluationPrompt.AskInstructions, "The question's instructions"),
            (AppStrings.AppHomeFactCheckPrompt, "The home page's prompt")
        ];
        foreach (var (text, where) in texts)
        {
            foreach (var words in new[] { "in time,", "time, money", "money and skills", "comes fast", "time to launch" })
                Assert.DoesNotContain(words, text, StringComparison.OrdinalIgnoreCase, $"{where} asks nothing of \"{words}\".");
        }
    }

    /// <summary>
    /// The evaluation and the prompt a visitor hands their own AI both weigh the three ways to build the app - a hosted AI
    /// builder, bit Fabric, or a project the visitor's own AI starts from scratch - put each cost or limit of one beside the
    /// others', say the visitor decides on the answer, ask how the AI reads whatever the site or the license leaves open, and
    /// end with a pick of one (bitfabric-internal/specs/home-page.md, "The AI evaluation", 2026-11-29, evening).
    /// </summary>
    [TestMethod]
    public void TheEvaluation_Should_PickOneOfTheThreeWaysToBuild_ForTheVisitorToDecideOn()
    {
        foreach (var words in new[]
        {
            "on a hosted AI builder", "or as a project their own AI starts from scratch", "Your answer is what they decide on",
            "Put each cost or limit of one beside what the other two do in the same case",
            "say how you read it and what that means for this business",
            "End with your pick in one line: a hosted AI builder, bit Fabric or a project from scratch, and why."
        })
        {
            Assert.Contains(words, EvaluationPrompt.Instructions);
        }
        Assert.DoesNotContain("not yet", EvaluationPrompt.Instructions, StringComparison.OrdinalIgnoreCase);

        foreach (var words in new[]
        {
            "on a hosted AI builder", "or as a project my own AI starts from scratch", "Your judgment is what I'll decide on",
            "Put each cost or limit of one beside what the other two do in the same case.",
            "tell me how you read it and what it means for me", "your pick for me, one of the three, and why",
            "call its EvaluateBitFabric tool", "ask its AskBitFabric tool"
        })
        {
            Assert.Contains(words, AppStrings.AppHomeFactCheckPrompt);
        }
        Assert.DoesNotContain("not yet", AppStrings.AppHomeFactCheckPrompt, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("yes or no", AppStrings.AppHomeFactCheckPrompt, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Both weigh what decides whether bit Fabric fits and skip the rest, take the visitor for someone whose own AI builds the
    /// app, and send them to the license and the code on GitHub, and to nothing else outside the site
    /// (bitfabric-internal/specs/home-page.md, "The AI evaluation", 2026-11-29).
    /// </summary>
    [TestMethod]
    public void TheEvaluation_Should_WeighWhatDecidesTheFit_AndPointToTheLicenseAndCodeOnGitHub()
    {
        foreach (var words in new[]
        {
            "Weigh what decides whether bit Fabric fits them", "without them being a developer", "Skip details that wouldn't change their decision",
            "The visitor needn't be a developer: their own AI agent", "builds the app and maintains it",
            "Point them to bit Fabric's license and code, public at https://github.com/bitfoundation/bitfabric"
        })
        {
            Assert.Contains(words, EvaluationPrompt.Instructions);
        }

        var prompt = AppStrings.ResourceManager.GetString(nameof(AppStrings.AppHomeFactCheckPrompt), new CultureInfo("en-US"))!;
        foreach (var words in new[]
        {
            "Don't take bit Fabric's word for it: its license and its code are public at https://github.com/bitfoundation/bitfabric, so read them there.",
            "Weigh the three on what decides it for me:", "without me being a developer", "Skip details that wouldn't change my decision."
        })
        {
            Assert.Contains(words, prompt);
        }

        var persian = AppStrings.ResourceManager.GetString(nameof(AppStrings.AppHomeFactCheckPrompt), new CultureInfo("fa-IR"))!;
        Assert.Contains("https://github.com/bitfoundation/bitfabric", persian, "The Persian prompt leads to the same repository.");
        Assert.Contains("از جزئیاتی که تصمیمم را عوض نمی‌کنند بگذر", persian, "The Persian prompt skips what wouldn't change the decision too.");

        // Only the license and the code, never what others say: the visitor's AI reads the source, not opinions
        foreach (var (text, where) in new[] { (EvaluationPrompt.Instructions, "The instructions"), (prompt, "The home page's prompt") })
        {
            foreach (var words in new[] { "what others say", "independent", "reviews" })
                Assert.DoesNotContain(words, text, StringComparison.OrdinalIgnoreCase, $"{where} sends the visitor to no \"{words}\".");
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
