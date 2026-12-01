using System.Net;
using Bit.Fabric.Server.Api.Features.Evaluation;
using Bit.Fabric.Server.Web.Infrastructure.Services;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// That bit Fabric's own code becomes MIT is said once, quietly, as a question of the home page's FAQ, about our code and never
/// the visitor's, and is no part of what an evaluation is told (bitfabric-internal/specs/product.md, Decisions, 2026-11-29).
/// </summary>
public partial class HomePageSeoTests
{
    [TestMethod]
    public async Task TheOpenSourceQuestion_Should_BeInTheHomePagesQuestions_AndNotInAnEvaluationsPrompt()
    {
        await using var server = await StartPrerenderingServer();
        using var client = new HttpClient { BaseAddress = server.WebAppAddress };

        var english = WebUtility.HtmlDecode(await GetPage(server, Googlebot, "/en-US/"));
        Assert.Contains(AppStrings.AppHomeQuestionOpenSource, english, "The home page asks it.");
        Assert.Contains(AppStrings.AppHomeAnswerOpenSource, english, "The home page answers it.");
        Assert.Contains("the MIT license", AppStrings.AppHomeAnswerOpenSource, "It names the MIT license, never a bare MIT.");
        Assert.DoesNotContain("bit CLI", AppStrings.AppHomeAnswerOpenSource, "It never ties the license to one tool a visitor could drop.");
        Assert.Contains("The code you and your AI write is yours", AppStrings.AppHomeAnswerOpenSource, "It says the visitor's own code is theirs.");

        var persian = WebUtility.HtmlDecode(await GetPage(server, Googlebot, "/fa-IR/"));
        var fa = new CultureInfo("fa-IR");
        foreach (var key in new[] { nameof(AppStrings.AppHomeQuestionOpenSource), nameof(AppStrings.AppHomeAnswerOpenSource) })
        {
            var line = AppStrings.ResourceManager.GetString(key, fa)!;
            Assert.AreNotEqual(AppStrings.ResourceManager.GetString(key, CultureInfo.InvariantCulture), line, $"{key} has its Persian.");
            Assert.Contains(line, persian, $"The Persian home page has {key}.");
        }

        var markdown = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.Home), TestContext.CancellationToken);
        Assert.Contains($"**{AppStrings.AppHomeQuestionOpenSource}**", markdown, "An AI reading the home page finds it.");

        // Quietly: what an evaluation is told and the home page's prompt say nothing of MIT
        foreach (var (prompt, name) in new[] { (EvaluationPrompt.ChatInstructions, "The chat's evaluation"), (EvaluationPrompt.EvaluateInstructions, "EvaluateBitFabric's instructions"), (EvaluationPrompt.AskInstructions, "AskBitFabric's instructions") })
        {
            Assert.DoesNotContain("MIT", prompt, $"{name} say nothing of MIT.");
        }
        foreach (var culture in new[] { CultureInfo.InvariantCulture, fa })
        {
            Assert.DoesNotContain("MIT", AppStrings.ResourceManager.GetString(nameof(AppStrings.AppHomeFactCheckPrompt), culture)!, $"The home page's prompt says nothing of MIT ({culture.Name}).");
        }
    }
}
