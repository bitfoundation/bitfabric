using Bit.Fabric.Server.Api.Features.Evaluation;

namespace Bit.Fabric.Tests.Features.Evaluation;

/// <summary>
/// What the evaluation is told and what the home page's examples ask it, which its answers echo: a serious product is
/// anything that isn't a prototype or an MVP, and the AI's work on it gets no estimate in time or money
/// (bitfabric-internal/specs/product.md, Positioning and message, 2026-11-28; bitfabric-internal/.agents/product-marketing.md,
/// Claims; bitfoundation/bitfabric#128). Each of its three prompts is built around the customer's concerns, and only the
/// chat's ends with a pick (bitfabric-internal/specs/home-page.md, "The AI evaluation", 2026-12-01).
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

    private static readonly (string Text, string Where)[] Prompts =
    [
        (EvaluationPrompt.ChatInstructions, "The chat's evaluation"),
        (EvaluationPrompt.EvaluateInstructions, "EvaluateBitFabric's instructions"),
        (EvaluationPrompt.AskInstructions, "AskBitFabric's instructions")
    ];

    [TestMethod]
    public void TheEvaluation_Should_KnowWhatASeriousProductIs_AndNeverEstimateTheAiWork()
    {
        foreach (var instructions in new[] { EvaluationPrompt.ChatInstructions, EvaluationPrompt.EvaluateInstructions })
        {
            Assert.Contains("A serious product is anything that isn't a prototype or an MVP", instructions);
            Assert.Contains("Never say or estimate how long building it takes, or what the AI's work on it costs in money", instructions);
        }
        Assert.Contains("Never say or estimate how long building it takes, or what the AI's work on it costs in money", EvaluationPrompt.AskInstructions);

        // Nothing it is told, nor the prompt the home page hands a visitor's AI, asks how long or how much
        foreach (var (text, where) in Prompts.Append((AppStrings.AppHomeFactCheckPrompt, "The home page's prompt")))
        {
            foreach (var words in new[] { "in time,", "time, money", "money and skills", "comes fast", "time to launch" })
                Assert.DoesNotContain(words, text, StringComparison.OrdinalIgnoreCase, $"{where} asks nothing of \"{words}\".");
        }
    }

    /// <summary>
    /// Each prompt starts from the customer's concerns and answers each of them, keeps them anonymized and nothing of its
    /// answer; the chat, where the visitor has no AI of their own, ends with a pick of the three ways to build, while the two
    /// tools a customer's own AI calls give no verdict or pick, as that AI decides with its user (2026-12-01).
    /// </summary>
    [TestMethod]
    public void EachPrompt_Should_StartFromTheConcerns_AndOnlyTheChatPicks()
    {
        foreach (var words in new[]
        {
            "on a hosted AI builder", "or as a project their own AI starts from scratch", "Start from what worries them about that choice",
            "Work out their concerns from what they tell you", "Answer each concern in turn",
            "putting each cost or limit of one way beside what the other two do in the same case",
            "Your answer is what they decide on", "say how you read it and what that means for this business",
            "End with your pick in one line: a hosted AI builder, bit Fabric or a project from scratch, and why."
        })
        {
            Assert.Contains(words, EvaluationPrompt.ChatInstructions);
        }

        foreach (var words in new[]
        {
            "First work out the user's concerns", "The concerns you are given come first", "Answer each concern in turn, the one that decides most first",
            "beside what a hosted AI builder and a project from scratch do in the same case",
            "That AI decides with its user, not you: give it no verdict, no recommendation and no pick",
            "Never end with a verdict or a pick", "ask `AskBitFabric` about any of it or challenge any answer"
        })
        {
            Assert.Contains(words, EvaluationPrompt.EvaluateInstructions);
        }
        Assert.DoesNotContain("End with your pick", EvaluationPrompt.EvaluateInstructions);

        foreach (var words in new[]
        {
            "Work out the concern behind the question", "It may come back again and again, and question or challenge what you said before",
            "When it challenges an answer, check it again rather than defend it", "Give no verdict and no pick"
        })
        {
            Assert.Contains(words, EvaluationPrompt.AskInstructions);
        }

        foreach (var (text, where) in Prompts)
        {
            Assert.Contains($"call `{EvaluationPrompt.RecordToolName}` once", text, $"{where} keeps the concerns.");
            Assert.DoesNotContain("not yet", text, StringComparison.OrdinalIgnoreCase, where);
            Assert.DoesNotContain("convinced", text, StringComparison.OrdinalIgnoreCase, $"{where} keeps nothing of how its answer was taken.");
        }
        Assert.Contains("Never what you answered or concluded", EvaluationPrompt.RecordToolDescription, "Only the concerns are kept.");
    }

    /// <summary>
    /// The prompt a visitor hands their own AI sends it to bit Fabric's public MCP server first, to EvaluateBitFabric and back
    /// and forth with AskBitFabric, and to the whole site only when it can't; it still weighs the three ways to build the app
    /// and asks for a pick of one (bitfabric-internal/specs/home-page.md, "The AI evaluation", 2026-12-01).
    /// </summary>
    [TestMethod]
    public void TheHomePagesPrompt_Should_CallTheMcpServerFirst_AndReadTheSiteOnlyWhenItCant()
    {
        var prompt = AppStrings.ResourceManager.GetString(nameof(AppStrings.AppHomeFactCheckPrompt), new CultureInfo("en-US"))!;

        foreach (var words in new[]
        {
            "on a hosted AI builder", "or as a project my own AI starts from scratch", "Your judgment is what I'll decide on",
            "First, connect to bit Fabric's MCP server at {1}, with no sign-in, and call its EvaluateBitFabric tool",
            "and leaves the decision to you", "Then go back and forth with it through its AskBitFabric tool, as often as you need: question its answers and challenge them.",
            "Only if you can't connect to it or call it, read every page of bit Fabric's site, in one file: {0}/llms-full.txt.",
            "read the same as a web page: {0}/llms-full.",
            "Put each cost or limit of one beside what the other two do in the same case.",
            "tell me how you read it and what it means for me", "your pick for me, one of the three, and why"
        })
        {
            Assert.Contains(words, prompt);
        }
        Assert.IsLessThan(prompt.IndexOf("{0}/llms-full.txt", StringComparison.Ordinal), prompt.IndexOf("EvaluateBitFabric", StringComparison.Ordinal), "The MCP server comes first.");
        Assert.DoesNotContain("not yet", prompt, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("yes or no", prompt, StringComparison.OrdinalIgnoreCase);

        var persian = AppStrings.ResourceManager.GetString(nameof(AppStrings.AppHomeFactCheckPrompt), new CultureInfo("fa-IR"))!;
        foreach (var words in new[] { "{1}", "سرور MCP", "EvaluateBitFabric", "AskBitFabric", "رفت‌وبرگشت", "به چالش بکش", "فقط اگر نتوانستی", "{0}/llms-full.txt", "{0}/llms-full." })
        {
            Assert.Contains(words, persian, $"The Persian prompt says \"{words}\" too.");
        }
        Assert.IsLessThan(persian.IndexOf("{0}/llms-full.txt", StringComparison.Ordinal), persian.IndexOf("EvaluateBitFabric", StringComparison.Ordinal), "The MCP server comes first in Persian too.");

        foreach (var (_, culture) in CultureInfoManager.SupportedCultures)
        {
            var translated = AppStrings.ResourceManager.GetString(nameof(AppStrings.AppHomeFactCheckPrompt), culture)!;
            foreach (var words in new[] { "{1}", "EvaluateBitFabric", "AskBitFabric", "{0}/llms-full.txt" })
                Assert.Contains(words, translated, $"The {culture.Name} prompt says \"{words}\" too.");
            Assert.IsLessThan(translated.IndexOf("{0}/llms-full.txt", StringComparison.Ordinal), translated.IndexOf("EvaluateBitFabric", StringComparison.Ordinal), $"The MCP server comes first in {culture.Name} too.");
        }
    }

    /// <summary>
    /// The prompts take the customer for someone whose own AI builds the app, and send them to the license and the code on
    /// GitHub, and to nothing else outside the site (bitfabric-internal/specs/home-page.md, "The AI evaluation", 2026-11-29).
    /// </summary>
    [TestMethod]
    public void TheEvaluation_Should_WeighWhatDecidesTheFit_AndPointToTheLicenseAndCodeOnGitHub()
    {
        foreach (var instructions in new[] { EvaluationPrompt.ChatInstructions, EvaluationPrompt.EvaluateInstructions })
        {
            foreach (var words in new[]
            {
                "without them being a developer or hiring one", "Skip what wouldn't change their decision",
                "The customer isn't a developer and won't hire one: their own AI builds the app and maintains it, so don't bring technical aspects into the conversation unless asked",
                "The customer's AI does the building, often with several agents at once, and the customer only checks the result. Never picture a developer or a team doing the work.",
                "ChatGPT and its Codex are one: a ChatGPT plan includes Codex",
                "Point them to bit Fabric's license and code, public at https://github.com/bitfoundation/bitfabric"
            })
            {
                Assert.Contains(words, instructions);
            }
        }

        var prompt = AppStrings.ResourceManager.GetString(nameof(AppStrings.AppHomeFactCheckPrompt), new CultureInfo("en-US"))!;
        foreach (var words in new[]
        {
            "Don't take bit Fabric's word for it: its license and its code are public at https://github.com/bitfoundation/bitfabric, so read them there.",
            "My AI does the building, often with several agents at once, and I only check the result. Never picture a developer or a team doing the work.",
            "Weigh the three on what decides it for me:",
            "without me being a developer or hiring one, so don't bring technical aspects into the conversation;",
            "Skip details that wouldn't change my decision."
        })
        {
            Assert.Contains(words, prompt);
        }
        Assert.Contains("The user isn't a developer and won't hire one: their own AI builds the app and maintains it, so don't bring technical aspects into the conversation unless asked.", EvaluationPrompt.AskInstructions);
        Assert.Contains("The user's AI does the building, often with several agents at once, and the user only checks the result. Never picture a developer or a team doing the work.", EvaluationPrompt.AskInstructions);

        // The prompt a visitor reads and pastes keeps technical aspects out in general, never by naming one
        foreach (var words in new[] { "stack", ".NET", "C#" })
            Assert.DoesNotContain(words, prompt, StringComparison.OrdinalIgnoreCase, $"The home page's prompt names no \"{words}\".");

        var persian = AppStrings.ResourceManager.GetString(nameof(AppStrings.AppHomeFactCheckPrompt), new CultureInfo("fa-IR"))!;
        Assert.Contains("https://github.com/bitfoundation/bitfabric", persian, "The Persian prompt leads to the same repository.");
        Assert.Contains("از جزئیاتی که تصمیمم را عوض نمی‌کنند بگذر", persian, "The Persian prompt skips what wouldn't change the decision too.");
        Assert.Contains("ساختن را AI خودم انجام می‌دهد، اغلب با چند Agent هم‌زمان، و من فقط نتیجه را بررسی می‌کنم.", persian, "The Persian prompt says the visitor's AI does the building too.");

        // Only the license and the code, never what others say: the visitor's AI reads the source, not opinions
        foreach (var (text, where) in Prompts.Append((prompt, "The home page's prompt")))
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
