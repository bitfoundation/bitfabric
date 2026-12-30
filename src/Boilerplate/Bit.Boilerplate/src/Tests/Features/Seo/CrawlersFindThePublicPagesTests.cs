using System.Xml.Linq;

namespace Boilerplate.Tests.Features.Seo;

// DoNotParallelize: its server runs as Production, the one environment offered to search engines, and the environment is
// one for the whole process.
[TestClass, DoNotParallelize]
public partial class CrawlersFindThePublicPagesTests
{
    private static readonly XNamespace sitemapNamespace = "http://www.sitemaps.org/schemas/sitemap/0.9";

    /// <summary>Public pages: anonymous, indexable and more than a form to sign in.</summary>
    private static readonly string[] publicPages = [PageUrls.Home, PageUrls.Terms, PageUrls.PrivacyPolicy, PageUrls.About];

    /// <summary>Pages that only exist to sign in, or that need an account to show anything.</summary>
    private static readonly string[] accountPages = [PageUrls.SignIn, PageUrls.SignUp, PageUrls.Settings, PageUrls.Users, PageUrls.Roles];

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Search engines and AI agents find every public page - robots.txt lets them in and names the sitemap index, which
    /// names every sitemap, and llms.txt names the app as configured - each under an address that answers as it is, since
    /// an entry that redirects is flagged rather than indexed. They are told to leave out what needs an account or is a step
    /// of a flow, so a page a customer adds without <c>[Authorize]</c> is published and one with it isn't.
    /// </summary>
    [TestMethod]
    public async Task CrawlersFindThePublicPages()
    {
        await using var server = new AppTestServer { EnvironmentName = Environments.Production };
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["LlmsTxt:Name"] = "Contoso Bikes";
            configuration["LlmsTxt:Summary"] = "Contoso Bikes rents bikes by the hour.";
        }).Start(TestContext.CancellationToken);

        using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { BaseAddress = server.WebAppAddress };

        var robots = await GetText(httpClient, "robots.txt");
        Assert.Contains("User-agent: *", robots, "robots.txt doesn't let crawlers in.");
        Assert.Contains($"Sitemap: {new Uri(server.WebAppAddress, "sitemap_index.xml")}", robots, "robots.txt doesn't point crawlers at the sitemaps.");

        var sitemaps = XDocument.Parse(await GetText(httpClient, "sitemap_index.xml")).Descendants(sitemapNamespace + "loc").Select(loc => new Uri(loc.Value)).ToArray();
        Assert.Contains(new Uri(server.WebAppAddress, "sitemap.xml"), sitemaps, "The sitemap index doesn't name the pages' sitemap.");

        foreach (var sitemap in sitemaps)
        {
            var locs = XDocument.Parse(await GetText(httpClient, sitemap.PathAndQuery)).Descendants(sitemapNamespace + "loc").Select(loc => new Uri(loc.Value)).ToArray();
            Assert.IsNotEmpty(locs, $"{sitemap} lists nothing.");

            if (sitemap.AbsolutePath is "/sitemap.xml")
            {
                var pages = locs.Select(loc => BarePath(loc.AbsolutePath)).Distinct().ToArray();

                foreach (var page in publicPages)
                {
                    Assert.Contains(page, pages, $"The sitemap misses the public page {page}.");
                }

                foreach (var page in accountPages.Concat(PageUrls.NotInSitemapUrls))
                {
                    Assert.DoesNotContain(page, pages, $"The sitemap publishes {page}, which needs an account or isn't for search results.");
                }
            }

            // In every culture, so in the default one at least; each once a culture, as it is served.
            foreach (var loc in locs.Where(loc => CultureInfoManager.InvariantGlobalization || loc.AbsolutePath.StartsWith($"/{CultureInfoManager.DefaultCulture.Name}/", StringComparison.Ordinal)))
            {
                using var response = await httpClient.GetAsync(loc, TestContext.CancellationToken);
                Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{loc}, listed in {sitemap}, answered {(int)response.StatusCode} {response.Headers.Location}.");
            }

            if (CultureInfoManager.InvariantGlobalization is false)
            {
                var cultures = CultureInfoManager.SupportedCultures.Select(supported => supported.Culture.Name).ToArray();

                foreach (var loc in locs)
                {
                    Assert.Contains(loc.Segments[1].TrimEnd('/'), cultures, $"{sitemap} lists {loc}, which names no culture and so always redirects.");
                }
            }
        }

        foreach (var file in sitemaps.Select(sitemap => sitemap.AbsolutePath).Concat(["/robots.txt", "/sitemap_index.xml", "/llms.txt"]))
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, file);
            using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"A tool that only asks for its headers takes {file} for missing.");
        }

        var llms = await GetText(httpClient, "llms.txt");
        Assert.StartsWith("# Contoso Bikes\n\n> Contoso Bikes rents bikes by the hour.\n", llms, "llms.txt doesn't name the app as configured (https://llmstxt.org).");

        var links = PageLine().Matches(llms).ToArray();
        var listed = links.Select(link => link.Groups["path"].Value).ToArray();

        foreach (var page in publicPages)
        {
            Assert.Contains(page, listed, $"llms.txt misses the public page {page}.");
        }

        foreach (var page in accountPages)
        {
            Assert.DoesNotContain(page, listed, $"llms.txt lists {page}, which an agent can't use without an account.");
        }

        foreach (var link in links)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(link.Groups["description"].Value), $"llms.txt lists {link.Groups["path"].Value} without saying what it is.");

            var url = new Uri(link.Groups["url"].Value);
            using var page = await httpClient.GetAsync(url, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.OK, page.StatusCode, $"{url}, listed in llms.txt, answered {(int)page.StatusCode} {page.Headers.Location}.");
        }

        // With pre-rendering off, the default, a page's own tags only exist once its scripts run, so a crawler that runs
        // none learns from the header alone to leave a step of a flow out.
        using (var forgotPassword = await httpClient.GetAsync(Localized(PageUrls.ForgotPassword), TestContext.CancellationToken))
        {
            Assert.IsTrue(forgotPassword.Headers.Contains("X-Robots-Tag"), "The forgot password page is offered to search engines.");
        }

        using (var signIn = await httpClient.GetAsync(Localized(PageUrls.SignIn), TestContext.CancellationToken))
        {
            Assert.IsFalse(signIn.Headers.Contains("X-Robots-Tag"), "People search for the sign-in page, and it is kept out of search results.");
        }
    }

    private async Task<string> GetText(HttpClient httpClient, string path)
    {
        using var response = await httpClient.GetAsync(path.TrimStart('/'), TestContext.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{path} answered {(int)response.StatusCode}.");

        return body;
    }

    private static string Localized(string page) => CultureInfoManager.InvariantGlobalization ? page : $"/{CultureInfoManager.DefaultCulture.Name}{page}";

    /// <summary>The path without its culture segment: /en-US/terms is /terms, and /en-US/ is /.</summary>
    private static string BarePath(string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var rest = segments.Length > 0 && CultureInfoManager.GetCultureInfo(segments[0]) is not null ? segments[1..] : segments;
        return $"/{string.Join('/', rest)}";
    }

    /// <summary>"- [/terms](https://myapp.com/en-US/terms): Legal terms, ..." (See UseSiteMap's llms.txt).</summary>
    [GeneratedRegex(@"^- \[(?<path>[^\]]+)\]\((?<url>[^)]+)\): (?<description>.*)$", RegexOptions.Multiline)]
    private static partial Regex PageLine();
}
