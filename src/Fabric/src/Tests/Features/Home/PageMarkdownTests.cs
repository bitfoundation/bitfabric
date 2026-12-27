using Bit.Fabric.LandingPage.Server.Features.Seo;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// How /llms-full.txt gives a part several pages share once, and how a page's copy writes what /llms-full.txt is made of
/// (bitfabric-internal/specs/home-page.md, "llms-full.txt gives a part several pages share once"): the file has to stay under
/// 240 KB with every page in it, so a repeat that slips through costs the room a page's growth needs.
/// </summary>
[TestClass]
public class PageMarkdownTests
{
    private static string Page(string url, string body) => $"---\ntitle: \"{url}\"\nurl: https://bitfabric.co/en-US{url}\n---\n\n{body}";

    [TestMethod, TestCategory("FastTest")]
    public void APart_Should_BeGivenOnce_InOtherMarks_AndCitingOtherSources()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);

        PageMarkdown.WithoutRepeats(Page("/", "## Starting and building\n\n- **Find out what your app is missing**\n\n  Feature Audit runs on any project. ^1^\n\n- **A faster first run**\n\n  Every start after the first is fast. ^2^"), seen);

        var release = PageMarkdown.WithoutRepeats(Page("/releases/11.1.0", "# What's new in bit Fabric 11.1.0\n\nReleased on 10 December 2026\n\n### Starting and building\n\n- ### Find out what your app is missing\n\n  Feature Audit runs on any project. ^4^\n- ### A faster first run\n\n  Every start after the first is fast. ^5^\n\n## Questions\n\nOnly this page says this."), seen);

        Assert.DoesNotContain("Feature Audit", release, "The highlights are given once, though this page marks them as headings and cites other sources.");
        Assert.DoesNotContain("Starting and building", release, "Their heading goes with them.");
        Assert.Contains("# What's new in bit Fabric 11.1.0", release);
        Assert.Contains("## Questions\n\nOnly this page says this.", release, "What only this page says stays.");
    }

    [TestMethod, TestCategory("FastTest")]
    public void ABlockOfLinks_Should_BeLeftOut_OnlyWhenEveryLinkWasGivenBefore()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        const string codex = "[Codex](https://bitfabric.co/en-US/for/codex)", cursor = "[Cursor](https://bitfabric.co/en-US/for/cursor)", junie = "[Junie](https://bitfabric.co/en-US/for/junie)";

        PageMarkdown.WithoutRepeats(Page("/for", $"## Every agent\n\n- {codex}\n- {cursor}\n- Copilot, without a page of its own"), seen);

        var given = PageMarkdown.WithoutRepeats(Page("/for/claude-code", $"## Ready for these too\n\n{cursor}{codex}"), seen);
        Assert.DoesNotContain("Ready for these too", given, "Every link in it was given before, under the same words.");

        var newOne = PageMarkdown.WithoutRepeats(Page("/for/windsurf", $"## Ready for these too\n\n{codex}{junie}"), seen);
        Assert.Contains($"## Ready for these too\n\n{codex}{junie}", newOne, "A block with a link not given before stays whole.");
    }

    /// <summary>
    /// A short line between two parts that go goes with them: /pricing's "€12 a month" was left under the band before it,
    /// whose price it then read as. One before a part that stays, like the label of a list, stays with it.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void AShortLine_Should_GoWithTheParts_ItSitsBetween()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        const string calculator = "These are this site's own monthly bills.\n\n€12 a month\n\n- **Linux VM** €5 For the database and API.\n- **Your domain** €2 Renewed once a year.";

        PageMarkdown.WithoutRepeats(Page("/", $"## What your project will probably cost\n\n{calculator}\n\n### The team\n\n- **120+** contributors and more"), seen);

        var pricing = PageMarkdown.WithoutRepeats(Page("/pricing", $"## Boards on your own computer\n\nNever sent to us.\n\n### What your project will probably cost\n\n{calculator}\n\n## The team\n\n- **120+** contributors and more\n\nIts co-founders\n\n1. [GitHub](https://github.com/yasmoradi)\n2. [GitHub](https://github.com/msynk)"), seen);

        Assert.DoesNotContain("€12", pricing, "The total goes with its heading and its list.");
        Assert.Contains("Never sent to us.\n\nIts co-founders\n\n1. [GitHub](https://github.com/yasmoradi)", pricing, "A list's label stays with the list.");
    }

    /// <summary>An agent page's Sources keeps its heading, though the words between it and its own list repeat on every such page.</summary>
    [TestMethod, TestCategory("FastTest")]
    public void AList_Should_KeepItsHeading_WhenOnlyTheWordsBetweenThemRepeat()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        const string words = "Each fact above, from the agent's own documentation.";

        PageMarkdown.WithoutRepeats(Page("/for/codex", $"## Sources\n\n{words}\n\n1. Codex pricing, read on 21 November 2026"), seen);

        var cursor = PageMarkdown.WithoutRepeats(Page("/for/cursor", $"## Sources\n\n{words}\n\n1. Cursor pricing, read on 21 November 2026"), seen);

        Assert.EndsWith("## Sources\n\n1. Cursor pricing, read on 21 November 2026", cursor);
    }

    [TestMethod, TestCategory("FastTest")]
    public void AQuotation_Should_HaveItsMarks_ApartFromTheWordsAroundIt()
    {
        var copy = PageMarkdown.ToMarkdown("<main><p>Ask your AI, for example:<q>Rename the app</q><q>Add a page</q></p></main>", new("https://bitfabric.co/en-US/new"));

        Assert.Contains("for example: “Rename the app” “Add a page”", copy);
    }

    /// <summary>
    /// A source's name, its address and the day it was read are side by side in the page, and ran together in its copy as
    /// "Bolt pricinghttps://bolt.new/pricingRead on", an address no one can open. An address the page shows without its
    /// https:// and last slash is written once, as the address.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void ASource_Should_ReadAsItsName_ItsAddress_AndTheDayItWasRead()
    {
        var markdown = PageMarkdown.ToMarkdown("""
            <html><head><title>Bolt</title></head><body><main><div class="body"><ol>
            <li><div><bdi>Bolt pricing</bdi><a href="https://bolt.new/pricing"><bdi>bolt.new/pricing</bdi></a><span>Read on 19 November 2026.</span></div></li>
            <li><div><bdi>Google Developers Blog</bdi><a href="https://developers.googleblog.com/gemini-cli/"><bdi>developers.googleblog.com/gemini-cli</bdi></a><span>Read on 19 November 2026.</span></div></li>
            </ol></div></main></body></html>
            """, new("https://bitfabric.co/en-US/compare/bolt"));

        Assert.Contains("Bolt pricing https://bolt.new/pricing Read on 19 November 2026.", markdown);
        Assert.Contains("Google Developers Blog https://developers.googleblog.com/gemini-cli/ Read on 19 November 2026.", markdown);
    }

    /// <summary>The library's switch keeps a hidden checkbox beside it, and every switch on /new and in the cost calculator read "(on)" twice.</summary>
    [TestMethod, TestCategory("FastTest")]
    public void ASwitch_Should_SayOnce_WhetherItIsOn()
    {
        var markdown = PageMarkdown.ToMarkdown("""
            <html><head><title>New</title></head><body><main><div class="body">
            <div class="bit-tgl"><label>Push notifications</label><div><button role="switch" type="button" aria-checked="true"><span aria-hidden="true"></span></button></div><div>On phones, computers and browsers.</div><input type="checkbox" tabindex="-1" aria-hidden="true" class="bit-input-hidden" checked value="true" /></div>
            </div></main></body></html>
            """, new("https://bitfabric.co/en-US/new"));

        Assert.HasCount(1, Regex.Matches(markdown, @"\(on\)"), markdown);
    }
}
