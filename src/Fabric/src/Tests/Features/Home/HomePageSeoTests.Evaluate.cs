using System.Net;
using System.Text;
using Bit.Fabric.Client.Core.Components.Pages.Home;
using Bit.Fabric.Server.Web.Infrastructure.Services;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// /evaluate.md, the short brief an AI evaluating bit Fabric reads first (bitfabric-internal/specs/home-page.md, "What crawlers and agents get", 2026-11-29):
/// small enough for any reader, with the plans and their prices as /pricing has them, every line leading to a page that
/// answers, and nothing the site doesn't say.
/// </summary>
public partial class HomePageSeoTests
{
    /// <summary>The most /evaluate.md may hold: far less than /llms-full.txt, so a reader that can't take the whole site reads all of it.</summary>
    private const int EvaluationBriefMaxBytes = 30 * 1024;

    [TestMethod]
    public async Task TheEvaluationBrief_Should_BeShort_SayThePlans_AndLeadToItsPages()
    {
        await using var server = await StartPrerenderingServer();
        using var client = NoRedirectClient(server);
        var origin = server.WebAppAddress.ToString().TrimEnd('/');

        using var response = await client.GetAsync(EvaluationBrief.MarkdownUrl, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.IsNotNull(response.Content.Headers.ContentType);
        Assert.AreEqual("text/markdown", response.Content.Headers.ContentType.MediaType);
        var brief = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        // To read it as an AI would, without running the app
        if (Environment.GetEnvironmentVariable("PAGE_MARKDOWN_DUMP") is { Length: > 0 } dump)
        {
            await File.WriteAllTextAsync(Path.Combine(dump, "evaluate.md"), brief, TestContext.CancellationToken);
        }

        Assert.IsLessThan(EvaluationBriefMaxBytes, Encoding.UTF8.GetByteCount(brief), $"/evaluate.md is {Encoding.UTF8.GetByteCount(brief)} bytes.");

        // The plans by their names, with the prices, the trial and the line between Pro and Scale as AppPricing has them
        foreach (var fact in new[]
        {
            AppStrings.PricingPlanCoreName, AppStrings.PricingPlanProName, AppStrings.PricingPlanScaleName,
            $"{AppPricing.Euros(AppPricing.ProMonthly)} {AppStrings.PricingPerMonth}", $"{AppPricing.Euros(AppPricing.ScaleMonthly)} {AppStrings.PricingPerMonth}",
            string.Format(AppStrings.PricingOrAYear, AppPricing.Euros(AppPricing.ProYearly)), string.Format(AppStrings.PricingPlansNote, AppPricing.TrialDays),
            "€1 million", "and so does C# .NET: in the browser through WebAssembly, natively in the apps"
        })
        {
            Assert.Contains(fact, brief, $"/evaluate.md says \"{fact}\".");
        }

        // A question the brief doesn't settle goes to the agent behind /evaluate-mcp, at the api's own address
        Assert.Contains($"{server.ApiAppAddress.ToString().TrimEnd('/')}/evaluate-mcp", brief, "/evaluate.md leads to bit Fabric's own agent.");
        Assert.Contains("AskBitFabric", brief);

        // Every line leads to the page it comes from, and every such page answers
        var lines = brief.Split('\n').Where(line => line.StartsWith("- ", StringComparison.Ordinal)).ToArray();
        Assert.IsGreaterThan(20, lines.Length, "It has the facts an evaluation needs.");
        var links = Regex.Matches(brief, @"\]\((?<url>[^)]+)\)").Select(match => match.Groups["url"].Value).Distinct().ToArray();
        foreach (var line in lines)
        {
            Assert.IsTrue(Regex.IsMatch(line, @"\]\([^)]+\.(md|txt)\)"), $"\"{line}\" links to where it comes from.");
        }
        foreach (var link in links)
        {
            if (link == EvaluationBrief.LicenseUrl)
                continue;

            Assert.StartsWith(origin, link, $"{link} is this site's own.");
            using var page = await client.GetAsync(link, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.OK, page.StatusCode, $"{link} answers.");
        }

        // Nothing the site no longer says: no beta, and no time or money figures for an AI's work
        Assert.DoesNotMatchRegex(@"(?i)\bbeta\b", brief, "It says nothing of a beta.");
        Assert.DoesNotMatchRegex(@"(?i)per (solved )?task|per prompt|a task takes|takes (\w+ )?(hours|days|weeks|months)|in (hours|days|weeks|months)\b", brief,
            "It gives no time or money figures for an AI's work.");
    }
}
