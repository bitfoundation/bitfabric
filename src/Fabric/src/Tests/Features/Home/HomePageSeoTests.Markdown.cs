using System.Net;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data;
using Bit.Fabric.LandingPage.Client.Infrastructure;
using Bit.Fabric.LandingPage.Server.Features.Seo;
using Bit.Fabric.Server.Shared.Features.ReleaseNotes;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// Every public page as clean Markdown, and all of them in /llms-full.txt (bitfabric-internal/specs/home-page.md, "The AI
/// evaluation"): made from what the page pre-renders, with the page's own words and none of the app's chrome.
/// </summary>
public partial class HomePageSeoTests
{
    /// <summary>What belongs to the app's chrome or controls, and never to a page's copy.</summary>
    private static readonly string[] MarkdownChrome = ["Update ready to install", "(opens in a new tab)", "Copy the link to this section", "<div", "<span", "<button", "<svg"];

    /// <summary>
    /// The most /llms-full.txt may weigh in UTF-8: an AI's web fetch refuses a file over 256 KB, and the cold read of
    /// 2026-11-29 found every first read of the site's 264 KB refused, so it stays under that with room to grow.
    /// </summary>
    private const int LlmsFullMaxBytes = 240 * 1024;

    [TestMethod]
    public async Task EveryPage_Should_HaveACleanMarkdownCopy_AndLlmsFullAllOfThem()
    {
        await using var server = await StartPrerenderingServer();

        using var client = new HttpClient { BaseAddress = server.Address };
        var origin = server.Address.ToString().TrimEnd('/');

        var pages = SitemapPages.All();
        Assert.IsNotEmpty(pages, "The sitemap's pages are the ones with a copy.");

        // /pricing.txt, /cost.txt and /cli.txt are written by hand rather than made from what the page pre-renders.
        string[] handWritten = [AppPricing.MarkdownUrl, AppCostCase.MarkdownUrl, AppCliGuide.MarkdownUrl];

        foreach (var page in pages.Where(page => handWritten.Contains(PageMarkdown.MarkdownUrl(page)) is false))
        {
            var url = PageMarkdown.MarkdownUrl(page);
            using var response = await client.GetAsync(url, TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{url} answers.");
            var type = response.Content.Headers.ContentType;
            Assert.IsNotNull(type);
            Assert.AreEqual("text/plain", type.MediaType, $"{url} is plain text, which every browser shows and every AI reads.");

            var markdown = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

            foreach (var chrome in MarkdownChrome)
            {
                Assert.DoesNotContain(chrome, markdown, $"{url} has none of the app's chrome or controls: \"{chrome}\".");
            }

            Assert.MatchesRegex(@"(?m)^#{1,6} \S", markdown, $"{url} keeps its page's headings.");
            Assert.DoesNotMatchRegex(@"\]\(/", markdown, $"{url}'s links are absolute, so an agent can follow them.");
        }

        var features = await client.GetStringAsync(PageMarkdown.MarkdownUrl(LandingRoutes.Features), TestContext.CancellationToken);
        Assert.StartsWith("---\ntitle: ", features, "A copy starts with its page's title, description and address.");
        Assert.Contains($"url: {origin}/en-US{LandingRoutes.Features}", features);

        var full = await client.GetStringAsync("/llms-full.txt", TestContext.CancellationToken);

        foreach (var page in pages.Where(page => PageMarkdown.LeftOutPages.Contains(page) is false))
        {
            Assert.Contains($"url: {origin}/en-US{(page is "/" ? "/" : page)}\n", full, $"/llms-full.txt has {page}.");
        }

        // An AI that reads only the start of the file still reads what bit Fabric is, its price, the company and its terms.
        var starts = PageMarkdown.FirstPages.Select(page => full.IndexOf($"url: {origin}/en-US{(page is "/" ? "/" : page)}\n", StringComparison.Ordinal)).ToArray();
        var others = pages.Where(page => PageMarkdown.FirstPages.Contains(page) is false && PageMarkdown.LeftOutPages.Contains(page) is false)
                          .Min(page => full.IndexOf($"url: {origin}/en-US{page}\n", StringComparison.Ordinal));
        Assert.IsLessThan(others, starts.Max(), "/llms-full.txt starts with the home, pricing, trust and terms pages, and every other page comes after them.");

        var bytes = System.Text.Encoding.UTF8.GetByteCount(full);
        Assert.IsLessThan(LlmsFullMaxBytes, bytes, $"/llms-full.txt is {bytes} bytes.");

        // Its head names bit Fabric's public MCP server, which an evaluating AI asks first (2026-12-01)
        var publicMcpLine = EvaluationBrief.PublicMcpLine(PublicMcp.Address(server.AppServer.ApiAppAddress));
        Assert.Contains(publicMcpLine, full);
        Assert.IsLessThan(full.IndexOf("\n---\n", StringComparison.Ordinal), full.IndexOf(publicMcpLine, StringComparison.Ordinal), "It is in the head, before the first page.");

        var llms = await client.GetStringAsync("/llms.txt", TestContext.CancellationToken);
        Assert.Contains($"{origin}/llms-full.txt", llms, "llms.txt leads to the whole site in one file.");
        Assert.Contains(PublicMcp.Address(server.AppServer.ApiAppAddress), llms, "llms.txt sends an evaluating AI to bit Fabric's public MCP server.");
    }

    /// <summary>
    /// /llms.txt, /llms-full.txt and /evaluate.txt end their heads with the day the server made them, so an AI with no date of
    /// its own reads the dates they cite as past (bitfabric-internal/specs/home-page.md, 2026-12-07; bitfoundation/bitfabric#425).
    /// </summary>
    [TestMethod]
    public async Task TheAiFiles_Should_SayInTheirHeads_TheDayTheyWereMade()
    {
        await using var server = await StartPrerenderingServer();
        using var client = NoRedirectClient(server);

        foreach (var url in new[] { "/llms.txt", "/llms-full.txt", EvaluationBrief.MarkdownUrl })
        {
            var before = DateTimeOffset.UtcNow;
            var text = await client.GetStringAsync(url, TestContext.CancellationToken);
            var after = DateTimeOffset.UtcNow;

            var head = text.Split('\n').Skip(1).SkipWhile(string.IsNullOrEmpty).TakeWhile(line => line.StartsWith('>')).ToArray();
            Assert.IsNotEmpty(head, $"{url} has a head under its title.");
            Assert.IsTrue(head[^1] == $"> {EvaluationBrief.MadeOnLine(before)}" || head[^1] == $"> {EvaluationBrief.MadeOnLine(after)}",
                $"{url}'s head ends with the day it was made, not \"{head[^1]}\".");
        }
    }

    /// <summary>
    /// /llms-full.txt keeps a list whole or leaves it out whole (bitfoundation/bitfabric#262): every agent and model page keeps
    /// each tile of What it costs, each under its own heading, and each step of How to start, though the page before it has
    /// bit Fabric's tile, the server's and the first steps too.
    /// </summary>
    [TestMethod]
    public async Task LlmsFull_Should_KeepEveryCostTileAndStep_OnEveryAgentPage()
    {
        await using var server = await StartPrerenderingServer();
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new("en-US");
        using var client = new HttpClient { BaseAddress = server.Address };
        var origin = server.Address.ToString().TrimEnd('/');
        var localizer = server.App.Services.GetRequiredService<IStringLocalizer<LandingStrings>>();

        var full = await client.GetStringAsync("/llms-full.txt", TestContext.CancellationToken);

        var sharedTiles = $"- ### bit Fabric\n\n  {LandingStrings.ForCostFabricText}\n- ### {LandingStrings.ForCostServerTitle}\n\n  {string.Format(LandingStrings.ForCostServerValue, AppPricing.Server)}\n\n  {LandingStrings.ForCostServerText}\n";

        foreach (var subject in ForHub.Pages(localizer))
        {
            var page = subject.Url;
            var start = full.IndexOf($"url: {origin}/en-US{page}\n", StringComparison.Ordinal);
            Assert.IsGreaterThanOrEqualTo(0, start, $"/llms-full.txt has {page}.");
            var end = full.IndexOf("\n---\n\n---\n", start, StringComparison.Ordinal);
            var part = end < 0 ? full[start..] : full[start..end];

            Assert.Contains($"## {LandingStrings.ForCostTitle}\n", part, $"{page} keeps What it costs in /llms-full.txt.");
            Assert.Contains(subject.Cost.Text, part, $"{page} keeps its own tile.");
            Assert.Contains(sharedTiles, part, $"{page} keeps bit Fabric's tile and the server's, each tile's words under its own heading.");

            Assert.Contains($"## {LandingStrings.ForSetupTitle}\n", part, $"{page} keeps How to start in /llms-full.txt.");
            foreach (var step in ForShared.FirstSteps(localizer).Concat(subject.Steps))
            {
                Assert.Contains($"### {step.Title}\n\n   {step.Text}", part, $"{page} keeps the step \"{step.Title}\".");
            }
        }
    }

    /// <summary>
    /// /llms-full.txt gives a part several pages share once, whatever Markdown marks it as (bitfoundation/bitfabric#522): the
    /// stories, which the home page and /new both show, are read once. And every source's address stands apart from its name
    /// and the day it was read, so an AI can open it.
    /// </summary>
    [TestMethod]
    public async Task LlmsFull_Should_GiveTheStoriesOnce_AndEverySourcesAddressApart()
    {
        await using var server = await StartPrerenderingServer();
        using var client = new HttpClient { BaseAddress = server.Address };

        var full = await client.GetStringAsync("/llms-full.txt", TestContext.CancellationToken);

        var highlights = ReleaseNotesCatalog.All.SelectMany(notes => notes.Highlights).Select(highlight => highlight.Text.En).ToHashSet(StringComparer.Ordinal);
        foreach (var story in ReleaseStoriesCatalog.Stories.Stories)
        {
            Assert.Contains(story.Text.En, full, $"/llms-full.txt gives the story \"{story.Title.En}\".");
        }

        var ownWords = ReleaseStoriesCatalog.Stories.Stories.Where(story => highlights.Contains(story.Text.En) is false).ToArray();
        Assert.IsNotEmpty(ownWords, "Some stories have words of their own, not a version's.");
        foreach (var story in ownWords)
        {
            Assert.HasCount(1, Regex.Matches(full, Regex.Escape(story.Text.En)), $"\"{story.Title.En}\" is read once.");
        }

        Assert.DoesNotMatchRegex(@"\SRead on \d", full, "A source's address doesn't run into the day it was read.");
        Assert.DoesNotMatchRegex(@"[a-z]https?://", full, "Nor into its name.");
    }

    /// <summary>
    /// /llms-full is /llms-full.txt as a page (bitfabric-internal/specs/home-page.md, "The AI evaluation", 2026-11-29): every
    /// page the file holds, each under its title and address, for the visitor to read and for an AI that reads web pages but
    /// not a text file; out of search, since each of those pages is indexed at its own address.
    /// </summary>
    [TestMethod]
    public async Task LlmsFull_Should_BeAPageToo_OutOfSearch()
    {
        await using var server = await StartPrerenderingServer();
        using var client = new HttpClient { BaseAddress = server.Address };

        var full = await client.GetStringAsync("/llms-full.txt", TestContext.CancellationToken);
        var parts = LlmsFullPage.Parts(full);
        Assert.HasCount(Regex.Matches(full, @"(?m)^url: ").Count, parts, "Each page of the file is a part of the page.");
        Assert.IsTrue(parts.All(part => part.Title.Length > 0 && part.Markdown.Length > 0 && part.Markdown.StartsWith("---", StringComparison.Ordinal) is false), "Each part has its title and its own text, without the rule before the next.");

        using var response = await client.GetAsync($"/en-US{LandingRoutes.LlmsFull}", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("noindex", string.Join(",", response.Headers.GetValues("X-Robots-Tag")), "Search engines index each page at its own address, not here.");
        var html = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.Contains($"id=\"page-{parts.Length}\"", html, "Every page of the file is on the page.");
        Assert.Contains("href=\"/llms-full.txt\"", html, "It leads to the file itself.");
    }
}
