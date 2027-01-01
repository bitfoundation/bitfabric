using System.Net;
using System.Text.Json;
using System.Xml.Linq;
using Bit.Fabric.LandingPage.Client.Components;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Infrastructure;
using Bit.Fabric.LandingPage.Server.Features.Seo;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// What crawlers and AI agents get from bitfabric.co besides the pages' text (bitfabric-internal/specs/home-page.md, "What
/// crawlers and agents get", 2026-11-19): the sitemap, the JSON-LD, security.txt, the company's details, links that need no
/// redirect, one address per page, language-only hreflang and the not-found page for an address that names nothing.
/// </summary>
public partial class HomePageSeoTests
{
    /// <summary>The site's public pages, which the sitemap lists under every culture.</summary>
    private static readonly string[] PublicPages =
        [LandingRoutes.Home, LandingRoutes.Features, LandingRoutes.Pricing, LandingRoutes.Trust, LandingRoutes.Cost, LandingRoutes.Cli, LandingRoutes.FeatureAudit, LandingRoutes.Contents, LandingRoutes.NewProject, LandingRoutes.SetupProject, LandingRoutes.Terms, LandingRoutes.PrivacyPolicy, LandingRoutes.About, .. ComparePages, .. ForPages, .. ReleasePages];

    /// <summary>
    /// The sitemap lists every public page of the site, those bit Fabric adds for each comparison, agent and version included, so
    /// a search engine finds it, and no other page.
    /// </summary>
    [TestMethod]
    public async Task TheSitemap_Should_ListEveryPublicPage()
    {
        await using var server = await StartPrerenderingServer();
        using var client = NoRedirectClient(server);

        var sitemap = XDocument.Parse(await client.GetStringAsync("/sitemap.xml", TestContext.CancellationToken));
        var pages = sitemap.Descendants(XName.Get("loc", "http://www.sitemaps.org/schemas/sitemap/0.9")).Select(loc => BarePath(new Uri(loc.Value).AbsolutePath)).Distinct().ToArray();

        Assert.AreSequenceEqual(PublicPages.Order(StringComparer.Ordinal).ToArray(), pages.Order(StringComparer.Ordinal).ToArray());
    }

    [TestMethod]
    public async Task TheFeaturesPagesJsonLd_Should_NameItsBands_ByTheirAddressesOnThePage()
    {
        await using var server = await StartPrerenderingServer();
        var origin = server.Address.ToString().TrimEnd('/');

        var html = await GetFeaturesPage(server, Googlebot);
        using var document = JsonDocument.Parse(JsonLdOf(html));
        var graph = document.RootElement.GetProperty("@graph").EnumerateArray().ToArray();
        Assert.AreSequenceEqual(new[] { "WebPage", "ItemList", "BreadcrumbList" }, graph.Select(node => node.GetProperty("@type").GetString()!).ToArray());

        var bands = graph[1].GetProperty("itemListElement").EnumerateArray().ToArray();
        Assert.IsGreaterThanOrEqualTo(5, bands.Length);
        foreach (var band in bands)
        {
            var url = band.GetProperty("url").GetString()!;
            Assert.StartsWith($"{origin}/en-US{LandingRoutes.Features}#", url);
            Assert.Contains($"id=\"{url.Split('#')[1]}\"", html, $"{url} leads to a band of the page.");
        }

        var crumbs = graph[2].GetProperty("itemListElement").EnumerateArray().Select(crumb => crumb.GetProperty("item").GetString()).ToArray();
        Assert.AreSequenceEqual(new[] { $"{origin}/en-US/", $"{origin}/en-US{LandingRoutes.Features}" }, crumbs);
    }

    /// <summary>
    /// Dutch law (BW 3:15d) asks a business's site to show who it is where it is easy to find: the legal page, which every page's
    /// top bar links to (bitfabric-internal/specs/home-page.md, 2026-11-19), and the About and Trust pages' company card.
    /// </summary>
    [TestMethod]
    public async Task TheLegalAboutAndTrustPages_Should_ShowTheCompany()
    {
        await using var server = await StartPrerenderingServer();

        foreach (var culture in new[] { "en-US", "fa-IR" })
        {
            foreach (var path in new[] { $"/{culture}{LandingRoutes.Terms}", $"/{culture}{LandingRoutes.Trust}", $"/{culture}{LandingRoutes.About}" })
            {
                var page = WithoutScripts(await GetPage(server, Googlebot, path));
                foreach (var text in new[] { FabricSite.LegalName, FabricSite.Address, FabricSite.KvkNumber, FabricSite.VatNumber })
                {
                    Assert.IsTrue(Contains(page, text), $"{path} shows \"{text}\".");
                }
            }
        }
    }

    /// <summary>The notice's links to the visitor's own settings, where consent is withdrawn and an account deleted, lead into the app.</summary>
    [TestMethod]
    public async Task TheLegalPages_Should_LinkTheVisitorsSettings_InTheApp()
    {
        await using var server = await StartPrerenderingServer();

        foreach (var culture in new[] { "en-US", "fa-IR" })
        {
            foreach (var page in new[] { LandingRoutes.Terms, LandingRoutes.PrivacyPolicy })
            {
                var links = Regex.Matches(await GetPage(server, Googlebot, $"/{culture}{page}"), "href=\"(?<href>[^\"]*/settings/(?<section>[a-z]+))\"");

                Assert.AreSequenceEqual(new[] { "account", "privacy", "profile", "sessions" }, links.Select(link => link.Groups["section"].Value).Distinct().Order(StringComparer.Ordinal).ToArray());
                foreach (var link in links.Select(link => link.Groups["href"].Value))
                {
                    Assert.StartsWith(new Uri(server.AppServer.WebAppAddress, $"{culture}/settings/").ToString(), link);
                }
            }
        }
    }

    [TestMethod]
    public async Task SecurityTxt_Should_NameTheSitesContact_AndExpireWithinAYear()
    {
        await using var server = await StartPrerenderingServer();
        using var client = NoRedirectClient(server);

        using var response = await client.GetAsync("/.well-known/security.txt", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.IsNotNull(response.Content.Headers.ContentType);
        Assert.AreEqual("text/plain", response.Content.Headers.ContentType.MediaType);
        var fields = (await response.Content.ReadAsStringAsync(TestContext.CancellationToken)).Split('\n')
            .Where(line => line.Length > 0 && line.StartsWith('#') is false)
            .Select(line => line.Split(": ", 2))
            .ToDictionary(field => field[0], field => field[1]);

        Assert.AreEqual($"mailto:{FabricSite.Email}", fields["Contact"]);
        Assert.AreEqual("en, fa", fields["Preferred-Languages"]);
        Assert.AreEqual(new Uri(server.Address, ".well-known/security.txt").ToString(), fields["Canonical"]);

        // RFC 9116 asks for less than a year ahead. When this fails, LandingPage.Server/Features/Seo/security.txt needs a new Expires.
        var expires = DateTimeOffset.Parse(fields["Expires"], CultureInfo.InvariantCulture);
        Assert.IsGreaterThan(DateTimeOffset.UtcNow, expires, "security.txt has expired: give LandingPage.Server/Features/Seo/security.txt a new Expires, less than a year ahead.");
        Assert.IsLessThanOrEqualTo(DateTimeOffset.UtcNow.AddYears(1), expires, "Expires is less than a year ahead.");
    }

    /// <summary>
    /// A link on a public page carries the page's culture (bitfabric-internal/specs/home-page.md, 2026-11-19): a culture-less
    /// one redirected a crawler by its own language, to the default culture, so the Persian page's links led it to English
    /// pages, through a redirect. Only the language menu leads to another language, to the same page.
    /// </summary>
    [TestMethod]
    public async Task TheLinksOfAPublicPage_Should_CarryItsCulture_AndAnswerWithoutARedirect()
    {
        await using var server = await StartPrerenderingServer();
        using var client = NoRedirectClient(server);

        var checkedPages = new HashSet<string>();

        foreach (var culture in new[] { "en-US", "fa-IR" })
        {
            foreach (var page in PublicPages)
            {
                var path = page is "/" ? $"/{culture}/" : $"/{culture}{page}";
                var html = await GetPage(server, Googlebot, path);

                var links = Regex.Matches(html, "<a\\b[^>]*?\\bhref=\"(?<href>/[^\"]*)\"").Select(match => WebUtility.HtmlDecode(match.Groups["href"].Value))
                    // A file has one address in every language
                    .Where(href => href.StartsWith("//", StringComparison.Ordinal) is false && Path.GetExtension(href.Split('?', '#')[0]) is not (".txt" or ".xml" or ".pdf" or ".png" or ".svg"))
                    .Distinct()
                    .ToArray();
                Assert.IsGreaterThan(0, links.Length, $"{path} has links of the site's own.");

                if (culture is "en-US")
                {
                    Assert.AreEqual(new Uri(server.Address, PageMarkdown.MarkdownUrl(page)).ToString(), Match(Head(html), "<link rel=\"alternate\" type=\"text/plain\" href=\"([^\"]*)\""), $"{path} names its text copy, for an AI that reads the page first.");
                }

                foreach (var link in links)
                {
                    var target = link.Split('?', '#')[0];
                    var linkCulture = LandingCultures.GetCultureInfo(target.Split('/', 3) is [_, var name, ..] ? name : null);

                    Assert.IsNotNull(linkCulture, $"{path} links to {link}, which a crawler would be redirected from.");

                    if (linkCulture.Name != culture)
                    {
                        Assert.AreEqual(page, LandingCultures.Split(target).Path, $"{path} links to {link}, another language's page.");
                        continue;
                    }
                    if (checkedPages.Add(target))
                    {
                        using var response = await client.GetAsync(target, TestContext.CancellationToken);
                        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{target}, linked from {path}, answers.");
                    }
                }
            }
        }
    }

    /// <summary>
    /// A page answers with a trailing slash too, as routing ignores it, but names the address without it as canonical, so it
    /// has one address (bitfabric-internal/specs/home-page.md, 2026-11-19). The home page keeps its slash. Each language also
    /// has a language-only hreflang, so a Spanish reader in Mexico gets the Spanish page rather than x-default's.
    /// </summary>
    [TestMethod]
    public async Task APage_Should_HaveOneAddress_AndALanguageOnlyAlternatePerLanguage()
    {
        await using var server = await StartPrerenderingServer();
        var origin = server.Address.ToString().TrimEnd('/');

        foreach (var (path, canonical, bare) in new[]
        {
            ($"/en-US{LandingRoutes.Features}/", $"{origin}/en-US{LandingRoutes.Features}", LandingRoutes.Features),
            ($"/en-US{LandingRoutes.Features}", $"{origin}/en-US{LandingRoutes.Features}", LandingRoutes.Features),
            ("/en-US", $"{origin}/en-US/", "/"),
            ("/en-US/", $"{origin}/en-US/", "/")
        })
        {
            var head = Head(await GetPage(server, Googlebot, path));

            Assert.AreEqual(canonical, Match(head, "<link rel=\"canonical\" href=\"([^\"]*)\""), $"{path}'s canonical");

            var alternates = Regex.Matches(head, "<link rel=\"alternate\" hreflang=\"(?<lang>[^\"]+)\" href=\"(?<href>[^\"]+)\"")
                .ToDictionary(match => match.Groups["lang"].Value, match => match.Groups["href"].Value);

            var afterCulture = bare is "/" ? "/" : bare;
            foreach (var (language, culture) in new[] { ("en", "en-US"), ("nl", "nl-NL"), ("es", "es-ES"), ("ar", "ar-SA"), ("fa", "fa-IR"), ("zh", "zh-CN") })
            {
                Assert.AreEqual($"{origin}/{culture}{afterCulture}", alternates.GetValueOrDefault(language), $"{path}'s {language} alternate");
            }
            Assert.AreEqual($"{origin}/en-GB{afterCulture}", alternates.GetValueOrDefault("en-GB"), $"{path}'s en-GB alternate");
            Assert.AreEqual($"{origin}{bare}", alternates.GetValueOrDefault("x-default"), $"{path}'s x-default");
        }
    }

    /// <summary>
    /// An address under /compare, /for or /releases that names no comparison, agent or version shows the not-found page with
    /// a 404, like any unknown address (bitfabric-internal/specs/home-page.md, 2026-11-20).
    /// </summary>
    [TestMethod]
    public async Task AnAddressThatNamesNoComparisonAgentOrVersion_Should_EndAtTheNotFoundPage()
    {
        await using var server = await StartPrerenderingServer();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = server.Address };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(Googlebot);

        foreach (var path in new[]
        {
            "/en-US/compare/no-such-builder", "/fa-IR/compare/no-such-builder", "/compare/no-such-builder",
            "/en-US/for/no-such-agent", "/fa-IR/for/no-such-agent", "/for/no-such-agent",
            "/en-US/releases/9.9.9", "/fa-IR/releases/11.0.0-pre-99", "/releases/no-such-version", "/en-US/releases/v-11.0.0"
        })
        {
            using var response = await client.GetAsync(path, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, $"{path} ends at {response.RequestMessage!.RequestUri} with {(int)response.StatusCode}.");
            Assert.StartsWith(path.StartsWith("/fa-IR", StringComparison.Ordinal) ? "/fa-IR/" : "/en-US/", response.RequestMessage.RequestUri!.AbsolutePath, $"{path} ends in its own language.");
            var notFoundTitle = LandingStrings.ResourceManager.GetString(nameof(LandingStrings.NotFoundTitle), LandingCultures.Split(response.RequestMessage!.RequestUri!.AbsolutePath).Culture);
            Assert.Contains(notFoundTitle!, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.CancellationToken)), $"{path} shows the not-found page.");
        }
    }

    /// <summary>A link typed with a capital letter opens the page it names, not the overview of all of them.</summary>
    [TestMethod]
    [DataRow("/en-US/compare/Lovable", "/en-US/compare/lovable")]
    [DataRow("/en-US/for/Cursor", "/en-US/for/cursor")]
    public async Task AnAddressWithACapitalLetter_Should_OpenThePageItNames(string typed, string address)
    {
        await using var server = await StartPrerenderingServer();

        Assert.AreEqual(Title(await GetPage(server, Googlebot, address)), Title(await GetPage(server, Googlebot, typed)));

        static string Title(string html) => Regex.Match(html, "<title>.*?</title>").Value;
    }

    /// <summary>
    /// The font a page's text is written in is named in its head, at the address the styles take it from, so it comes with
    /// them and the text is painted once.
    /// </summary>
    [TestMethod]
    [DataRow("/en-US/", "fonts/inter/inter-latin.woff2")]
    [DataRow("/fa-IR/", "fonts/vazirmatn/vazirmatn-arabic.woff2")]
    public async Task APagesHead_Should_NameTheFontOfItsText(string path, string font)
    {
        await using var server = await StartPrerenderingServer();
        using var client = new HttpClient { BaseAddress = server.Address };

        Assert.MatchesRegex($"<link rel=\"preload\" as=\"font\"[^>]*href=\"{Regex.Escape(font)}\"", Head(await GetPage(server, Googlebot, path)));
        Assert.Contains($"../{font}", await client.GetStringAsync("styles/landing.css", TestContext.CancellationToken));
        using var file = await client.GetAsync(font, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, file.StatusCode);
    }

    private static HttpClient NoRedirectClient(LandingTestServer server) =>
        new(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server.Address };

    /// <summary>The path without its culture segment: /en-US/features is /features, and /en-US/ is /.</summary>
    private static string BarePath(string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var rest = segments.Length > 0 && LandingCultures.GetCultureInfo(segments[0]) is not null ? segments[1..] : segments;
        return $"/{string.Join('/', rest)}";
    }

    private static string Head(string html) => html[..html.IndexOf("</head>", StringComparison.Ordinal)];

    private static string JsonLdOf(string html)
    {
        // Blazor writes the + of the type as &#x2B;, which an HTML parser reads back as +, and a page with scoped styles adds
        // its scope's attribute
        var match = Regex.Match(WebUtility.HtmlDecode(html), "<script type=\"application/ld\\+json\"[^>]*>(?<json>.*?)</script>", RegexOptions.Singleline);
        Assert.IsTrue(match.Success, "The page has JSON-LD.");
        return match.Groups["json"].Value;
    }

    private static string WithoutScripts(string html) => Regex.Replace(html, "<script\\b.*?</script>", string.Empty, RegexOptions.Singleline);
}
