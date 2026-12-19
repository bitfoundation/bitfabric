using Bit.Fabric.LandingPage.Client.Infrastructure;

namespace Bit.Fabric.Tests.Features.Evaluation;

/// <summary>
/// The prompt the home page hands a visitor's own AI (bitfabric-internal/specs/home-page.md, "The AI evaluation",
/// 2026-12-01), in every language the site speaks: the translations are a machine's, and a tool name or an address it
/// changed would send the visitor's AI to a tool or a file that isn't there.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class EvaluationWordsTests
{
    /// <summary>
    /// The prompt sends the AI to bit Fabric's public MCP server, by its address and its two tools' names, and to the whole
    /// site in one file only when it can't call them.
    /// </summary>
    [TestMethod]
    public void TheHomePagesPrompt_Should_CallTheMcpServerFirst_AndReadTheSiteOnlyWhenItCant()
    {
        foreach (var (_, culture) in LandingCultures.Supported)
        {
            var translated = LandingStrings.ResourceManager.GetString(nameof(LandingStrings.AppHomeFactCheckPrompt), culture)!;
            foreach (var words in new[] { "{1}", PublicMcp.EvaluateToolName, PublicMcp.AskToolName, "{0}/llms-full.txt" })
                Assert.Contains(words, translated, $"The {culture.Name} prompt says \"{words}\".");
            Assert.IsLessThan(translated.IndexOf("{0}/llms-full.txt", StringComparison.Ordinal), translated.IndexOf(PublicMcp.EvaluateToolName, StringComparison.Ordinal), $"The MCP server comes first in {culture.Name}.");
        }
    }
}
