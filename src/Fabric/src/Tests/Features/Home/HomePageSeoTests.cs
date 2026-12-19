using System.Net;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Infrastructure;
using Bit.Fabric.LandingPage.Films.Components;
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// Search engines read the films of the home page and of /features (bitfabric-internal/specs/home-page.md, "Search engines
/// read the films, and the interactive page doesn't build them"): the prerendered page carries each film's text in its
/// card, hidden, and the interactive page builds a film only when its info button is pressed. Since 2026-11-18 the
/// catalogue, with most films, is on /features, and the home page has eight of them, and a ninth card with a note. The app runs with prerendering on
/// here, as production has it: only a prerendered page has anything for a
/// crawler.
/// </summary>
[TestClass]
public partial class HomePageSeoTests
{
    private const string Googlebot = "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)";
    private const string TelegramBot = "TelegramBot (like TwitterBot)";

    /// <summary>
    /// A few films from different sections, enough to tell the page carries them all, and the ones the cards split or added on
    /// 2026-11-10: magic links and quick sign-in, single sign-on, reCAPTCHA and the firewall, human in the loop, MCP, dev-mcp,
    /// the Workbench's side by side, store screenshots and flows, and zero downtime deployment, which had a note before.
    /// </summary>
    private static readonly string[] Films =
    [
        "website", "admin-panel", "social", "offline", "rtl", "troubleshoot",
        "magic", "quick-sign-in", "sso", "recaptcha", "firewall", "human-in-the-loop", "mcp", "dev-mcp", "side-by-side", "screenshots", "flows", "zero-downtime"
    ];

    /// <summary>The films of the home page's cards (bitfabric-internal/specs/home-page.md, 2026-11-18); the ninth, the status notice's, has a note.</summary>
    private static readonly string[] HomeFilms = ["website", "two-step", "tenants", "admin-panel", "focused", "rtl", "offline", "gdpr"];

    /// <summary>
    /// The cards with a "More info" today (bitfabric-internal/specs/home-page.md, "A card's More info"), by their feature's id,
    /// and what it says, in English.
    /// </summary>
    private static readonly (string Card, string[] Lines)[] MoreInfos =
    [
        ("libraries", [LandingStrings.AppHomeAnyLibraryLead, LandingStrings.AppHomeAnyLibraryCSharp, LandingStrings.AppHomeAnyLibraryJavaScript, LandingStrings.AppHomeAnyLibraryJavaAndKotlin, LandingStrings.AppHomeAnyLibraryObjectiveC, LandingStrings.AppHomeAddingALibraryTakesALittleSetup])
    ];

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A crawler, which runs no script and opens nothing, reads what the pages keep closed or build only on a click: the films'
    /// text of /features and of the home page, and the status notice's note, hidden in their cards; the pictures' words; the
    /// components showcase, closed; a card's More info, closed but in the page as hidden="until-found" and in /features.txt;
    /// and the answers to the home page's closed questions.
    /// </summary>
    [TestMethod]
    public async Task ACrawler_Should_ReadWhatThePagesKeepClosed()
    {
        await using var server = await StartPrerenderingServer();
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new("en-US");

        var features = await GetFeaturesPage(server, Googlebot);

        Assert.DoesNotContain("<blazor-ssr", features, "A crawler runs no script, so nothing of the page may be left to streaming.");
        AssertHasFilmsText(server, features, Films);
        AssertHasStatusNoticeNote(features);

        // The pictures come once the page is interactive and their band nears the screen, so a crawler reads what they say as a plain list
        Assert.IsTrue(Contains(features, LandingStrings.AppHomeGoingLiveServedText), "The going live picture's words are in the page.");
        Assert.IsTrue(Contains(features, LandingStrings.AppHomeProtectionFrontText), "The protection picture's words are in the page.");

        // Closed, the showcase's accordion hands its panel to the browser as hidden="until-found", so its cards are in the page
        Assert.Contains("hidden=\"until-found\"", features, "The showcase's panel is in the page, closed.");
        foreach (var title in new[] { LandingStrings.AppHomeDataGrid, LandingStrings.AppHomeFullCalendar, LandingStrings.AppHomeMap, LandingStrings.AppHomePdfViewer, LandingStrings.AppHomeCharts, LandingStrings.AppHomeFileUpload, LandingStrings.AppHomeResourceTimeline })
        {
            Assert.IsTrue(Contains(features, title), $"The {title} card is in the page.");
        }

        // A card's More info: a toggle that says it is closed and which part it opens, and that part, closed but in the page
        var page = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(features);
        using var client = new HttpClient { BaseAddress = server.Address };
        var markdown = await client.GetStringAsync($"{LandingRoutes.Features}.txt", TestContext.CancellationToken);
        foreach (var (card, lines) in MoreInfos)
        {
            var id = $"ah-more-{card}";

            var toggle = page.GetElementById($"{id}-toggle");
            Assert.IsNotNull(toggle, $"The {card} card has its More info toggle.");
            Assert.AreEqual("false", toggle.GetAttribute("aria-expanded"), $"The {card} card's More info says it is closed: {toggle.OuterHtml}");
            Assert.AreEqual($"{id}-content", toggle.GetAttribute("aria-controls"), $"The {card} card's More info names the part it opens.");

            var part = page.GetElementById($"{id}-content");
            Assert.IsNotNull(part, $"The {card} card's More info is in the page.");
            Assert.AreEqual("until-found", part.GetAttribute("hidden"), $"The {card} card's More info is in the page, closed.");
            Assert.IsFalse(part.HasAttribute("aria-hidden"), "Closed, it isn't hidden from the Markdown copy, which leaves aria-hidden parts out.");

            foreach (var line in lines)
            {
                Assert.Contains(line, part.TextContent, $"The {card} card's More info has \"{line}\" inside it, in the prerendered page.");
                Assert.Contains(line, markdown, $"/features.txt has the {card} card's \"{line}\".");
            }
        }

        var home = await GetHomePage(server, Googlebot);

        AssertHasFilmsText(server, home, HomeFilms);
        AssertHasStatusNoticeNote(home);
        // The numbers in the answers are AppHomeNumbers', the ones under the hero, not a copy in each language
        var builtOn = string.Format(LandingStrings.AppHomeAnswerBuiltOn, AppHomeNumbers.GitHubStars, AppHomeNumbers.Contributors, AppHomeNumbers.Downloads);
        foreach (var answer in new[] { LandingStrings.AppHomeAnswerAISeesCode, LandingStrings.AppHomeAnswerDeveloper, LandingStrings.AppHomeAnswerSetup, LandingStrings.AppHomeAnswerRunning, builtOn, LandingStrings.AppHomeAnswerMac })
        {
            Assert.IsTrue(Contains(home, answer), $"The answer \"{answer}\" is in the page, though its question is closed.");
        }
    }

    /// <summary>
    /// A link to the home page, the project wizard or any other page, pasted in a messenger or on a social network, shows the
    /// page's own title and description and bit Fabric's picture (bitfabric-internal/specs/home-page.md, 2026-11-11):
    /// AppPageData renders the preview on every page. Those bots run no script and read only the document's head, so all of
    /// it has to be there in the first response, the picture included.
    /// </summary>
    [TestMethod]
    public async Task ASharedLink_Should_ShowThePagesTitleDescriptionAndPicture()
    {
        await using var server = await StartPrerenderingServer();
        using var client = new HttpClient();
        var titles = new HashSet<string>();

        foreach (var path in new[]
        {
            "/en-US/", $"/en-US{LandingRoutes.Contents}", $"/en-US{LandingRoutes.Features}", $"/en-US{LandingRoutes.Pricing}", $"/en-US{LandingRoutes.Trust}", $"/en-US{LandingRoutes.Cli}",
            $"/en-US{LandingRoutes.About}", $"/en-US{LandingRoutes.Compare}", $"/en-US{LandingRoutes.CompareLovable}", $"/en-US{LandingRoutes.NewProject}", $"/en-US{LandingRoutes.SetupProject}", $"/en-US{LandingRoutes.Terms}"
        })
        {
            var head = Head(await GetPage(server, TelegramBot, path));

            var title = Match(head, "<title>([^<]*)</title>");
            var description = Meta(head, "name", "description");
            Assert.IsFalse(string.IsNullOrWhiteSpace(title), $"{path} has a title.");
            Assert.IsTrue(titles.Add(title), $"{path} has a title of its own: \"{title}\".");
            Assert.IsFalse(string.IsNullOrWhiteSpace(description), $"{path} has a description.");
            Assert.AreEqual(title, Meta(head, "property", "og:title"), $"{path}'s title where it is shared");
            Assert.AreEqual(description, Meta(head, "property", "og:description"), $"{path}'s description where it is shared");
            Assert.AreEqual("summary_large_image", Meta(head, "name", "twitter:card"), $"{path} is shared with its picture large");

            var picture = Meta(head, "property", "og:image");
            Assert.IsNotNull(picture, $"{path} names its picture.");
            using var response = await client.GetAsync(picture, TestContext.CancellationToken);
            Assert.IsTrue(response.IsSuccessStatusCode, $"{path}'s picture, {picture}, answers {response.StatusCode}.");
            Assert.IsNotNull(response.Content.Headers.ContentType, $"{path}'s picture has a type.");
            Assert.AreEqual("image/png", response.Content.Headers.ContentType.MediaType, $"{path}'s picture is a png.");
        }
    }

    private async Task<LandingTestServer> StartPrerenderingServer()
    {
        var server = new LandingTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true")
            .Start(TestContext.CancellationToken);
        return server;
    }

    private Task<string> GetHomePage(LandingTestServer server, string userAgent) => GetPage(server, userAgent, "/en-US/");

    private Task<string> GetFeaturesPage(LandingTestServer server, string userAgent) => GetPage(server, userAgent, $"/en-US{LandingRoutes.Features}");

    private async Task<string> GetPage(LandingTestServer server, string userAgent, string path)
    {
        using var client = new HttpClient { BaseAddress = server.Address };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);

        using var response = await client.GetAsync(path, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
    }

    /// <summary>
    /// Every scene's caption of a few films, in English. The page runs one caption into the next (See HomePage.TextOf), so
    /// each is looked for without the dots it ends or starts with.
    /// </summary>
    private static void AssertHasFilmsText(LandingTestServer server, string html, string[] films)
    {
        foreach (var film in films)
        {
            foreach (var scene in ScenesOf(server, film))
            {
                Assert.IsTrue(Contains(html, scene.Caption), $"The {film} film's caption \"{scene.Caption}\" is not in the page.");
            }
        }
    }

    private static AppHomeFilmScene[] ScenesOf(LandingTestServer server, string film)
    {
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new("en-US");

        return new AppHomeFilms(server.App.Services.GetRequiredService<IStringLocalizer<LandingStrings>>()).Of(film);
    }

    private static string? Match(string html, string pattern) =>
        Regex.Match(html, pattern) is { Success: true } match ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;

    private static string? Meta(string head, string attribute, string name) =>
        Match(head, $"<meta {attribute}=\"{Regex.Escape(name)}\" content=\"([^\"]*)\"");

    /// <summary>The status notice's card has a note rather than a film, and a crawler reads it the same way.</summary>
    private static void AssertHasStatusNoticeNote(string html)
    {
        foreach (var line in new[] { LandingStrings.AppHomeDayOneStatusNotice, LandingStrings.AppHomeStatusNoticeLead, LandingStrings.AppHomeStatusNoticeWhen, LandingStrings.AppHomeStatusNoticeAfter })
        {
            Assert.IsTrue(Contains(html, line), $"The status notice's \"{line}\" is in the page.");
        }
    }

    private static bool Contains(string html, string caption) =>
        WebUtility.HtmlDecode(html).Contains(caption.Trim().Trim('.', '…').Trim(), StringComparison.Ordinal);

}
