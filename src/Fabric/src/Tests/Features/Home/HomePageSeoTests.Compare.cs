namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// The pages that state facts about others, /compare and its pages (bitfabric-internal/specs/home-page.md, "The comparison
/// pages", 2026-11-19), /for and its pages ("The AI agent pages", 2026-11-21) and /cost ("The cost page", 2026-11-21): the
/// burden of proof is bit Fabric's, so a reader must be able to check each fact.
/// </summary>
public partial class HomePageSeoTests
{
    /// <summary>
    /// The hub and a page per subject, each a literal route of ComparePage. A property, as PublicPages in another part of this
    /// class reads it, and the order in which the parts' fields are set isn't defined.
    /// </summary>
    private static string[] ComparePages =>
        [PageUrls.Compare, PageUrls.CompareLovable, PageUrls.CompareBolt, PageUrls.CompareBase44, PageUrls.CompareReplit, PageUrls.CompareV0, PageUrls.CompareEmptyProject, PageUrls.CompareStarterKits];

    /// <summary>The hub and a page per agent and model, each a literal route of ForPage, and a property for the same reason.</summary>
    private static string[] ForPages =>
    [
        PageUrls.For, PageUrls.ForGitHubCopilot, PageUrls.ForCodex, PageUrls.ForClaudeCode, PageUrls.ForGeminiCli, PageUrls.ForAntigravity,
        PageUrls.ForCursor, PageUrls.ForJunie, PageUrls.ForWindsurf, PageUrls.ForLocalModels, PageUrls.ForChineseModels
    ];

    /// <summary>
    /// Every small number beside a fact leads to the entry of the page's Sources list with the same number, on the same page,
    /// every entry is cited by one, and every entry has its address and the day it was read.
    /// </summary>
    [TestMethod]
    public async Task EveryNumberOfASourcedPage_Should_LeadToASourceWithItsAddressAndTheDayItWasRead()
    {
        await using var server = await StartPrerenderingServer();
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new("en-US");
        var readOn = AppStrings.CompareReadOn.Split("{0}")[0];

        foreach (var page in ComparePages.Concat(ForPages).Append(PageUrls.Cost))
        {
            var html = await GetPage(server, Googlebot, $"/en-US{page}");

            var entries = Regex.Matches(html, "<li\\b[^>]*\\bid=\"(?<id>src-[^\"]+|source-\\d+)\"[^>]*>(?<body>.*?)</li>", RegexOptions.Singleline)
                .Select(match => (Id: match.Groups["id"].Value, Body: WebUtility.HtmlDecode(match.Groups["body"].Value)))
                .ToArray();
            Assert.IsGreaterThan(0, entries.Length, $"{page} has sources.");

            foreach (var (id, body) in entries)
            {
                Assert.MatchesRegex("href=\"https://[^\"]+\"", body, $"{page}'s source {id} links its address.");
                Assert.Contains(readOn, body, $"{page}'s source {id} says the day it was read.");
            }

            var refs = Regex.Matches(html, "<a\\b(?<attrs>[^>]*)>\\s*<sup\\b[^>]*>(?<number>\\d+)</sup>\\s*</a>")
                .Select(match => (Href: WebUtility.HtmlDecode(Regex.Match(match.Groups["attrs"].Value, "href=\"(?<href>[^\"]*)\"").Groups["href"].Value), Number: int.Parse(match.Groups["number"].Value, CultureInfo.InvariantCulture)))
                .ToArray();
            Assert.IsGreaterThan(0, refs.Length, $"{page}'s facts carry their sources' numbers.");
            foreach (var (href, number) in refs)
            {
                Assert.IsTrue(number >= 1 && number <= entries.Length, $"{page}'s number {number} is in its list of {entries.Length}.");
                Assert.AreEqual($"/en-US{page}#{entries[number - 1].Id}", href, $"{page}'s number {number} leads to its source, on this page.");
            }

            var cited = refs.Select(reference => reference.Href.Split('#')[^1]).ToArray();
            foreach (var (id, _) in entries)
            {
                Assert.Contains(id, cited, $"{page} cites its source {id}.");
            }
        }
    }
}
