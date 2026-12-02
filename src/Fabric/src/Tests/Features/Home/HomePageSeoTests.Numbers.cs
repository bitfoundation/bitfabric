using AngleSharp.Dom;
using Bit.Fabric.Client.Core.Components.Pages.Home;
using Bit.Fabric.Server.Web.Infrastructure.Services;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// The improvements a month link where they are counted, bit platform's monthly Pulse (2026-12-01), as the stars link the
/// repository they count: a visitor, or the AI they ask, that checks the figure finds it there rather than taking it on trust.
/// </summary>
public partial class HomePageSeoTests
{
    [TestMethod]
    public async Task TheImprovementsAMonth_Should_LinkWhereTheyAreCounted_WhereverAVisitorCanClickThem()
    {
        await using var server = await StartPrerenderingServer();
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new("en-US");
        using var client = new HttpClient { BaseAddress = server.WebAppAddress };
        var parser = new AngleSharp.Html.Parser.HtmlParser();
        var pulse = AppHomeNumbers.ImprovementsUrl;

        // The page's links to the Pulse, each opening it in a new tab
        async Task<IElement[]> PulseLinks(string page)
        {
            IElement[] links = [.. parser.ParseDocument(await GetPage(server, Googlebot, page)).QuerySelectorAll($"a[href='{pulse}']")];
            foreach (var link in links)
            {
                Assert.AreEqual("_blank", link.GetAttribute("target"), $"{page}'s link to the Pulse opens it in a new tab.");
            }
            return links;
        }

        // The figure among the numbers, where the stars link GitHub too
        void AssertTheNumberLinks(IElement[] links, string list, string page) =>
            Assert.Contains(link => link.Closest(list) is not null && link.TextContent.Contains(AppHomeNumbers.ImprovementsAMonth, StringComparison.Ordinal), links,
                $"{page}'s {AppHomeNumbers.ImprovementsAMonth} among the numbers links the Pulse.");

        // The figure in the upgrades line, under the band on what happens if bit Fabric stops
        void AssertTheUpgradesLineLinks(IElement[] links, string page) =>
            Assert.Contains(link => link.Closest("#ah-if-we-stop") is not null && link.TextContent.Contains(AppHomeNumbers.ImprovementsAMonth, StringComparison.Ordinal), links,
                $"{page}'s upgrades line links its {AppHomeNumbers.ImprovementsAMonth} to the Pulse.");

        var home = await PulseLinks("/en-US/");
        AssertTheNumberLinks(home, ".ah-proof-list", "The home page");
        AssertTheUpgradesLineLinks(home, "The home page");

        var trust = await PulseLinks($"/en-US{PageUrls.Trust}");
        AssertTheNumberLinks(trust, ".ahco-numbers", PageUrls.Trust);
        AssertTheUpgradesLineLinks(trust, PageUrls.Trust);

        AssertTheNumberLinks(await PulseLinks($"/en-US{PageUrls.About}"), ".ahco-numbers", PageUrls.About);

        // On /features, among the numbers and as the Always up to date card's Learn more, which its film ends with too
        var features = await PulseLinks($"/en-US{PageUrls.Features}");
        AssertTheNumberLinks(features, ".ah-numbers", PageUrls.Features);
        Assert.Contains(link => link.ClassList.Contains("ah-card-more")
                && link.Closest("article.ah-card")?.QuerySelector(".ah-card-title")?.TextContent.Trim() == AppStrings.AppHomeAlwaysUpToDate, features,
            "The Always up to date card's Learn more opens the Pulse.");

        // The Persian line, whose figure sits between its words in another order, links it too
        AssertTheUpgradesLineLinks(await PulseLinks("/fa-IR/"), "The Persian home page");

        // The text copies an AI reads keep the address, the upgrades line with its figure linked inside the sentence
        var upgrades = string.Format(AppStrings.AppHomeUpgradesAreYours, $"[{AppHomeNumbers.ImprovementsAMonth}]({pulse})");
        var homeCopy = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.Home), TestContext.CancellationToken);
        Assert.Contains($"[**{AppHomeNumbers.ImprovementsAMonth}** {AppStrings.AppHomeImprovementsAMonth}]({pulse})", homeCopy, "/index.txt's improvements a month link the Pulse.");
        Assert.Contains(upgrades, homeCopy, "So does /index.txt's upgrades line.");
        Assert.Contains(upgrades, await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.Trust), TestContext.CancellationToken), "And /trust.txt's.");
        Assert.Contains($"[{AppHomeNumbers.ImprovementsAMonth}]({pulse})", await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.Features), TestContext.CancellationToken),
            "/features.txt's improvements a month link the Pulse.");
        Assert.Contains(upgrades, await client.GetStringAsync(EvaluationBrief.MarkdownUrl, TestContext.CancellationToken), "/evaluate.txt's upgrades line links the Pulse.");
    }
}
