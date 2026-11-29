using System.Net;
using Bit.Fabric.Client.Core.Components.Pages.Home;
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

        // /pricing.md, /cost.md and /cli.md are written by hand, and their own tests read them.
        string[] handWritten = [AppPricing.MarkdownUrl, AppCostCase.MarkdownUrl, AppCliGuide.MarkdownUrl];

        foreach (var page in pages.Where(page => handWritten.Contains(PageMarkdown.MarkdownUrl(page)) is false))
        {
            var url = PageMarkdown.MarkdownUrl(page);
            using var response = await client.GetAsync(url, TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{url} answers.");
            var type = response.Content.Headers.ContentType;
            Assert.IsNotNull(type);
            Assert.AreEqual("text/markdown", type.MediaType, $"{url} is Markdown.");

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
            Assert.Contains(line, wizard, $"/new.md has \"{line}\".");
        }

        var company = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.Trust), TestContext.CancellationToken);
        Assert.Contains("- **Name**: BitPlatform", company, "A list of facts reads as term and value.");

        // What describes this running app rather than bit Fabric stays out, and a switch says whether it is on.
        var about = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.About), TestContext.CancellationToken);
        Assert.DoesNotContain(AppStrings.AboutThisAppTitle, about, "The installed app's version is no part of what bit Fabric is.");
        var home = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.Home), TestContext.CancellationToken);
        Assert.Contains("(off)", home, "The cost calculator's optional items say they are off, so a reader doesn't add them to the bill.");
        Assert.Contains($"**{AppStrings.AppHomeQuestionAISeesCode}**", home, "A question of the FAQ is kept above its answer, though it is the title of a button.");

        var full = await client.GetStringAsync("/llms-full.txt", TestContext.CancellationToken);

        if (Environment.GetEnvironmentVariable("PAGE_MARKDOWN_DUMP") is { Length: > 0 } dump)
        {
            await File.WriteAllTextAsync(Path.Combine(dump, "llms-full.txt"), full, TestContext.CancellationToken);
        }

        foreach (var page in pages.Where(page => PageMarkdown.RepeatedPages.Contains(page) is false))
        {
            Assert.Contains($"url: {origin}/en-US{(page is "/" ? "/" : page)}\n", full, $"/llms-full.txt has {page}.");
        }

        // /privacy-policy is /terms again, so the whole site has it once; its own copy still answers above.
        Assert.DoesNotContain($"url: {origin}/en-US{PageUrls.PrivacyPolicy}\n", full, "/llms-full.txt has the terms page once.");

        // An AI that reads only the start of the file still reads what bit Fabric is, its price, the company and its terms.
        var starts = PageMarkdown.FirstPages.Select(page => full.IndexOf($"url: {origin}/en-US{(page is "/" ? "/" : page)}\n", StringComparison.Ordinal)).ToArray();
        var others = pages.Where(page => PageMarkdown.FirstPages.Contains(page) is false && PageMarkdown.RepeatedPages.Contains(page) is false)
                          .Min(page => full.IndexOf($"url: {origin}/en-US{page}\n", StringComparison.Ordinal));
        Assert.AreSequenceEqual(starts.Order().ToArray(), starts, "/llms-full.txt starts with the home, pricing, trust and terms pages, in that order.");
        Assert.IsLessThan(others, starts[^1], "Every other page comes after them.");

        // The pages for starting a project come last, so their commands don't come before what bit Fabric is for.
        var ends = PageMarkdown.LastPages.Select(page => full.IndexOf($"url: {origin}/en-US{page}\n", StringComparison.Ordinal)).ToArray();
        var middle = pages.Where(page => PageMarkdown.FirstPages.Contains(page) is false && PageMarkdown.LastPages.Contains(page) is false && PageMarkdown.RepeatedPages.Contains(page) is false)
                          .Max(page => full.IndexOf($"url: {origin}/en-US{page}\n", StringComparison.Ordinal));
        Assert.AreSequenceEqual(ends.Order().ToArray(), ends, "/llms-full.txt ends with the new project, setup and bit CLI pages, in that order.");
        Assert.IsGreaterThan(middle, ends[0], "They come after every other page.");

        var bytes = System.Text.Encoding.UTF8.GetByteCount(full);
        Assert.IsLessThan(LlmsFullMaxBytes, bytes, $"/llms-full.txt is {bytes} bytes.");

        // The band most pages end with is there once, where it first appears, its heading with it.
        Assert.Contains($"{server.ApiAppAddress.ToString().TrimEnd('/')}/evaluate-mcp", full[..2000], "/llms-full.txt names bit Fabric's own agent at its head.");
        Assert.HasCount(1, Regex.Matches(full, Regex.Escape(AppStrings.AppHomeFinalText)), "/llms-full.txt gives a part several pages share once.");
        Assert.HasCount(1, Regex.Matches(full, $"# {Regex.Escape(AppStrings.AppHomeFinalTitle)}\n"), "Its heading goes with it.");

        var llms = await client.GetStringAsync("/llms.txt", TestContext.CancellationToken);
        Assert.Contains($"{origin}/llms-full.txt", llms, "llms.txt leads to the whole site in one file.");

        // A question the pages don't settle goes to the agent behind /evaluate-mcp, at the api's own address, and an AI weighs
        // bit Fabric beside the other two ways to build an app (bitfabric-internal/specs/home-page.md, 2026-11-29, evening)
        Assert.Contains($"{server.ApiAppAddress.ToString().TrimEnd('/')}/evaluate-mcp", llms, "llms.txt leads to bit Fabric's own agent.");
        Assert.Contains("AskBitFabric", llms);
        Assert.Contains("a hosted AI builder or a project its own AI starts from scratch", llms);
        Assert.DoesNotContain("{{", llms, "Every address in llms.txt is filled in.");
    }
}
