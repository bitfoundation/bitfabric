using System.Net;
using Bit.Fabric.Client.Core.Components.Pages.Home;
using Bit.Fabric.Client.Core.Components.Pages.Home.For.Data;
using Bit.Fabric.Server.Web.Infrastructure.Services;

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

    /// <summary>The languages a page names beside C# .NET whenever it names it.</summary>
    private static readonly string[] ProjectLanguages = ["Java", "Swift", "Objective-C", "Kotlin", "JavaScript"];

    /// <summary>
    /// The site never names .NET alone: only as C# .NET, beside the other languages the project's architecture lets it use
    /// (bitfabric-internal/specs/product.md, Decisions, 2026-11-29). ASP.NET or a bare .NET in <paramref name="text"/> fails.
    /// </summary>
    private static void AssertNoDotNetAlone(string text, string where)
    {
        Assert.DoesNotMatchRegex(@"(?<!C# )\.NET\b", text, $"{where} names .NET only as C# .NET.");

        if (text.Contains("C# .NET", StringComparison.Ordinal) is false)
            return;

        foreach (var language in ProjectLanguages)
        {
            Assert.Contains(language, text, $"{where} names {language} beside C# .NET.");
        }
    }

    [TestMethod]
    public async Task EveryPage_Should_HaveACleanMarkdownCopy_AndLlmsFullAllOfThem()
    {
        await using var server = await StartPrerenderingServer();

        using var client = new HttpClient { BaseAddress = server.WebAppAddress };
        var origin = server.WebAppAddress.ToString().TrimEnd('/');

        var pages = SitemapPages.All();
        Assert.IsGreaterThan(20, pages.Length, "The sitemap's pages are the ones with a copy.");

        // /pricing.txt, /cost.txt and /cli.txt are written by hand, and their own tests read them.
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

            if (Environment.GetEnvironmentVariable("PAGE_MARKDOWN_DUMP") is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
                await File.WriteAllTextAsync(Path.Combine(folder, url.Trim('/').Replace('/', '_')), markdown, TestContext.CancellationToken);
            }

            foreach (var chrome in MarkdownChrome)
            {
                Assert.DoesNotContain(chrome, markdown, $"{url} has none of the app's chrome or controls: \"{chrome}\".");
            }

            Assert.MatchesRegex(@"(?m)^#{1,6} \S", markdown, $"{url} keeps its page's headings.");
            AssertNoDotNetAlone(markdown, url);
            Assert.DoesNotMatchRegex(@"\]\(/", markdown, $"{url}'s links are absolute, so an agent can follow them.");
        }

        var features = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.Features), TestContext.CancellationToken);
        Assert.StartsWith("---\ntitle: ", features, "A copy starts with its page's title, description and address.");
        Assert.Contains($"url: {origin}/en-US{PageUrls.Features}", features);
        Assert.Contains("Keycloak", features, "The features' words are in their copy.");
        Assert.Contains("kiosk", features, StringComparison.OrdinalIgnoreCase);

        // /new pre-renders every step and every question's help, not only the first step, so its copy has the whole wizard.
        var wizard = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.NewProject), TestContext.CancellationToken);
        // A switch's visible line on what it does stays, and the technical choices are there while they are closed.
        foreach (var line in new[] { AppStrings.NewProjectCustomersTitle, AppStrings.NewProjectErrorsTitle, AppStrings.NewProjectDevicesTitle, AppStrings.NewProjectHelpErrorsTitle, AppStrings.NewProjectHelpDevicesAdvice, AppStrings.NewProjectAssistantText, AppStrings.NewProjectPushText, AppStrings.NewProjectOfflineTitle, AppStrings.NewProjectGitHubTitle })
        {
            Assert.Contains(line, wizard, $"/new.txt has \"{line}\".");
        }
        // The release's highlights are in the copy too, though the pill that opens them is a button (2026-11-30), from the release notes api
        var latest = Bit.Fabric.Server.Shared.Features.ReleaseNotes.ReleaseNotesCatalog.Latest;
        Assert.Contains($"## {latest.Stories!.Title.En}", wizard, "/new.txt says bit Fabric 11 has been released.");
        Assert.Contains(latest.Highlights.Last().Text.En, wizard, "And its highlights.");

        var company = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.Trust), TestContext.CancellationToken);
        Assert.Contains("- **Name**: BitPlatform", company, "A list of facts reads as term and value.");

        // What describes this running app rather than bit Fabric stays out, and a switch says whether it is on.
        var about = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.About), TestContext.CancellationToken);
        Assert.DoesNotContain(AppStrings.AboutThisAppTitle, about, "The installed app's version is no part of what bit Fabric is.");
        var home = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.Home), TestContext.CancellationToken);
        Assert.Contains("(off)", home, "The cost calculator's optional items say they are off, so a reader doesn't add them to the bill.");
        Assert.Contains($"**{AppStrings.AppHomeQuestionAISeesCode}**", home, "A question of the FAQ is kept above its answer, though it is the title of a button.");
        // The stars keep the address of the repository they count, so an AI that checks them finds bit platform's, not bit Fabric's.
        Assert.Contains($"[**{AppHomeNumbers.GitHubStars}** {AppStrings.AppHomeGitHubStars}]({AppHomeNumbers.GitHubUrl})", home, "The home page's stars link bit platform's repository.");
        Assert.Contains($"[{AppHomeNumbers.GitHubStars}]({AppHomeNumbers.GitHubUrl})", features, "So do /features'.");
        Assert.Contains($"[**{AppHomeNumbers.GitHubStars}** {AppStrings.AppHomeGitHubStars}]({AppHomeNumbers.GitHubUrl})", company, "And /trust's.");

        var full = await client.GetStringAsync("/llms-full.txt", TestContext.CancellationToken);

        if (Environment.GetEnvironmentVariable("PAGE_MARKDOWN_DUMP") is { Length: > 0 } dump)
        {
            await File.WriteAllTextAsync(Path.Combine(dump, "llms-full.txt"), full, TestContext.CancellationToken);
        }

        foreach (var page in pages.Where(page => PageMarkdown.LeftOutPages.Contains(page) is false))
        {
            Assert.Contains($"url: {origin}/en-US{(page is "/" ? "/" : page)}\n", full, $"/llms-full.txt has {page}.");
        }

        // /privacy-policy is /terms again, so the whole site has it once; its own copy still answers above.
        Assert.DoesNotContain($"url: {origin}/en-US{PageUrls.PrivacyPolicy}\n", full, "/llms-full.txt has the terms page once.");
        // /feature-audit is a free skill for any project rather than bit Fabric, and its own copy keeps it.
        Assert.DoesNotContain($"url: {origin}/en-US{PageUrls.FeatureAudit}\n", full, "/llms-full.txt leaves out the Feature Audit page.");

        // An AI that reads only the start of the file still reads what bit Fabric is, its price, the company and its terms.
        var starts = PageMarkdown.FirstPages.Select(page => full.IndexOf($"url: {origin}/en-US{(page is "/" ? "/" : page)}\n", StringComparison.Ordinal)).ToArray();
        var others = pages.Where(page => PageMarkdown.FirstPages.Contains(page) is false && PageMarkdown.LeftOutPages.Contains(page) is false)
                          .Min(page => full.IndexOf($"url: {origin}/en-US{page}\n", StringComparison.Ordinal));
        Assert.AreSequenceEqual(starts.Order().ToArray(), starts, "/llms-full.txt starts with the home, pricing, trust and terms pages, in that order.");
        Assert.IsLessThan(others, starts[^1], "Every other page comes after them.");

        // The pages for starting a project come last, so their commands don't come before what bit Fabric is for.
        var ends = PageMarkdown.LastPages.Select(page => full.IndexOf($"url: {origin}/en-US{page}\n", StringComparison.Ordinal)).ToArray();
        var middle = pages.Where(page => PageMarkdown.FirstPages.Contains(page) is false && PageMarkdown.LastPages.Contains(page) is false && PageMarkdown.LeftOutPages.Contains(page) is false)
                          .Max(page => full.IndexOf($"url: {origin}/en-US{page}\n", StringComparison.Ordinal));
        Assert.AreSequenceEqual(ends.Order().ToArray(), ends, "/llms-full.txt ends with the new project, setup and bit CLI pages, in that order.");
        Assert.IsGreaterThan(middle, ends[0], "They come after every other page.");

        var bytes = System.Text.Encoding.UTF8.GetByteCount(full);
        Assert.IsLessThan(LlmsFullMaxBytes, bytes, $"/llms-full.txt is {bytes} bytes.");

        // The band most pages end with is there once, where it first appears, its heading with it.
        Assert.DoesNotContain("evaluate-mcp", full, "/llms-full.txt names no address that is gone.");

        // Its head names bit Fabric's public MCP server, which an evaluating AI asks first (2026-12-01)
        var publicMcpLine = EvaluationBrief.PublicMcpLine(PublicMcp.Address(server.ApiAppAddress));
        Assert.Contains(publicMcpLine, full);
        Assert.IsLessThan(full.IndexOf("\n---\n", StringComparison.Ordinal), full.IndexOf(publicMcpLine, StringComparison.Ordinal), "It is in the head, before the first page.");
        Assert.HasCount(1, Regex.Matches(full, Regex.Escape(AppStrings.AppHomeFinalText)), "/llms-full.txt gives a part several pages share once.");
        Assert.HasCount(1, Regex.Matches(full, $"# {Regex.Escape(AppStrings.AppHomeFinalTitle)}\n"), "Its heading goes with it.");

        var llms = await client.GetStringAsync("/llms.txt", TestContext.CancellationToken);
        Assert.Contains($"{origin}/llms-full.txt", llms, "llms.txt leads to the whole site in one file.");

        // An AI weighs bit Fabric beside the other two ways to build an app, from the pages alone
        // (bitfabric-internal/specs/home-page.md, 2026-11-29, evening)
        Assert.Contains("a hosted AI builder or a project its own AI starts from scratch", llms);
        foreach (var words in new[] { $"on its MCP server at {PublicMcp.Address(server.ApiAppAddress)}, with no sign-in", PublicMcp.EvaluateToolName, PublicMcp.AskToolName, "no verdict" })
        {
            Assert.Contains(words, llms, "llms.txt sends an evaluating AI to bit Fabric's public MCP server first (2026-12-01).");
        }
        Assert.IsLessThan(llms.IndexOf("evaluate.txt", StringComparison.Ordinal), llms.IndexOf(PublicMcp.EvaluateToolName, StringComparison.Ordinal), "Before the brief.");
        Assert.DoesNotContain(".md)", llms, "Every copy it links is plain text.");
        Assert.DoesNotContain("{{", llms, "Every address in llms.txt is filled in.");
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
        using var client = new HttpClient { BaseAddress = server.WebAppAddress };
        var origin = server.WebAppAddress.ToString().TrimEnd('/');
        var localizer = server.WebApp.Services.GetRequiredService<IStringLocalizer<AppStrings>>();

        var full = await client.GetStringAsync("/llms-full.txt", TestContext.CancellationToken);

        var sharedTiles = $"- ### bit Fabric\n\n  {AppStrings.ForCostFabricText}\n- ### {AppStrings.ForCostServerTitle}\n\n  {string.Format(AppStrings.ForCostServerValue, AppPricing.Server)}\n\n  {AppStrings.ForCostServerText}\n";

        foreach (var subject in ForHub.Pages(localizer))
        {
            var page = subject.Url;
            var start = full.IndexOf($"url: {origin}/en-US{page}\n", StringComparison.Ordinal);
            Assert.IsGreaterThanOrEqualTo(0, start, $"/llms-full.txt has {page}.");
            var end = full.IndexOf("\n---\n\n---\n", start, StringComparison.Ordinal);
            var part = end < 0 ? full[start..] : full[start..end];

            Assert.Contains($"## {AppStrings.ForCostTitle}\n", part, $"{page} keeps What it costs in /llms-full.txt.");
            Assert.Contains(subject.Cost.Text, part, $"{page} keeps its own tile.");
            Assert.Contains(sharedTiles, part, $"{page} keeps bit Fabric's tile and the server's, each tile's words under its own heading.");

            Assert.Contains($"## {AppStrings.ForSetupTitle}\n", part, $"{page} keeps How to start in /llms-full.txt.");
            foreach (var step in ForShared.FirstSteps(localizer).Concat(subject.Steps))
            {
                Assert.Contains($"### {step.Title}\n\n   {step.Text}", part, $"{page} keeps the step \"{step.Title}\".");
            }
        }
    }

    /// <summary>
    /// /llms-full is /llms-full.txt as a page (bitfabric-internal/specs/home-page.md, "The AI evaluation", 2026-11-29): every
    /// page the file holds, each under its title and address, for the visitor to read and for an AI that reads web pages but
    /// not a text file; out of search, since each of those pages is indexed at its own address. The home page's fact-check
    /// band leads to it.
    /// </summary>
    [TestMethod]
    public async Task LlmsFull_Should_BeAPageToo_OutOfSearch()
    {
        await using var server = await StartPrerenderingServer();
        using var client = new HttpClient { BaseAddress = server.WebAppAddress };

        var full = await client.GetStringAsync("/llms-full.txt", TestContext.CancellationToken);
        var parts = LlmsFullPage.Parts(full);
        Assert.HasCount(Regex.Matches(full, @"(?m)^url: ").Count, parts, "Each page of the file is a part of the page.");
        Assert.IsTrue(parts.All(part => part.Title.Length > 0 && part.Markdown.Length > 0 && part.Markdown.StartsWith("---", StringComparison.Ordinal) is false), "Each part has its title and its own text, without the rule before the next.");

        using var response = await client.GetAsync($"/en-US{PageUrls.LlmsFull}", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("noindex", string.Join(",", response.Headers.GetValues("X-Robots-Tag")), "Search engines index each page at its own address, not here.");
        var html = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.Contains($">{AppStrings.LlmsFullPageTitle}</h1>", html);
        Assert.Contains($"id=\"page-{parts.Length}\"", html, "Every page of the file is on the page.");
        Assert.Contains("Keycloak", html, "The features' words are there.");
        Assert.Contains("href=\"/llms-full.txt\"", html, "It leads to the file itself.");

        var home = await client.GetStringAsync("/en-US/", TestContext.CancellationToken);
        Assert.Contains($"/en-US{PageUrls.LlmsFull}\"", home, "The prompt's llms-full.txt address leads to it.");
        Assert.Contains($"{server.WebAppAddress.GetLeftPart(UriPartial.Authority)}{PageUrls.LlmsFull}.", home, "The prompt hands it to an AI that can't read the file.");
    }
}
