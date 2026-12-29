//+:cnd:noEmit
using System.Buffers.Text;
using System.Reflection;
using System.Security.Cryptography;
using System.Xml.Linq;
using Microsoft.AspNetCore.Components;
using Boilerplate.LandingPage.Client.Infrastructure.Services;
using Boilerplate.LandingPage.Server.Features.Email;
using Boilerplate.LandingPage.Server.Features.Waitlist;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace Boilerplate.LandingPage.Tests.Features;

[TestClass]
public partial class PageTests
{
    private static readonly Regex scriptTagWithSource = new(@"<script[^>]*\ssrc=");
    private static readonly XNamespace sitemapNamespace = "http://www.sitemaps.org/schemas/sitemap/0.9";
    private const string noIndexTag = "<meta name=\"robots\" content=\"noindex\"";
    private static readonly string[] headTags = ["<title>", "name=\"description\"", "rel=\"canonical\"", "property=\"og:title\"", "name=\"twitter:card\"", .. LandingCultures.InvariantGlobalization ? Array.Empty<string>() : ["hreflang=\"x-default\""]];

    private const string googlebot = "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)";
    private const string lighthouse = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Chrome-Lighthouse";
    private const string pageSpeed = "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko; Google Page Speed Insights) Chrome/75.0.3777.100 Safari/537.36 Chrome-Lighthouse";
    private const string browser = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
    private const string duckDuckGoBrowser = "Mozilla/5.0 (Linux; Android 13; K) AppleWebKit/537.36 (KHTML, like Gecko) Version/4.0 Chrome/116.0.0.0 Mobile DuckDuckGo/5 Safari/537.36";
    private const string linuxBrowser = "Mozilla/5.0 (X11; Linux x86_64; rv:133.0) Gecko/20100101 Firefox/133.0";
    private const string chromeOsBrowser = "Mozilla/5.0 (X11; CrOS x86_64 14541.0.0; Linux) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private static LandingTestServer server = default!;
    private static HttpClient client = default!;

    [ClassInitialize]
    public static async Task Start(TestContext testContext)
    {
        server = await new LandingTestServer().Start();
        client = server.CreateClient();
    }

    [ClassCleanup]
    public static async Task Stop()
    {
        client.Dispose();
        await server.DisposeAsync();
    }

    [TestMethod]
    public async Task EveryPageInTheSitemap_Should_BePrerenderedWithItsOwnHead()
    {
        List<string> failures = [];
        HashSet<string> previews = [];

        foreach (var url in await SitemapUrls())
        {
            using var response = await client.GetAsync(url);
            var html = await response.Content.ReadAsStringAsync();

            if (response.StatusCode is not HttpStatusCode.OK)
            {
                failures.Add($"{url} answered {(int)response.StatusCode}");
                continue;
            }

            failures.AddRange(headTags.Where(tag => html.Contains(tag, StringComparison.Ordinal) is false).Select(tag => $"{url} has no {tag}"));

            if (html.Contains($"rel=\"canonical\" href=\"{url}\"", StringComparison.Ordinal) is false)
                failures.Add($"{url} names another page as its canonical address");

            var (culture, _) = LandingCultures.Split(new Uri(url).AbsolutePath);
            if (html.Contains($"<html lang=\"{culture.Name}\" dir=\"{(culture.TextInfo.IsRightToLeft ? "rtl" : "ltr")}\"", StringComparison.Ordinal) is false)
                failures.Add($"{url} has the wrong language or direction");

            if (html.Contains(noIndexTag, StringComparison.Ordinal))
                failures.Add($"{url} is noindex");

            if (Regex.Count(html, "<h1[ >]") is not 1)
                failures.Add($"{url} has {Regex.Count(html, "<h1[ >]")} h1 elements");

            if (Regex.Count(html, "class=\"lp-site ") is not 1)
                failures.Add($"{url} renders {Regex.Count(html, "class=\"lp-site ")} layouts");

            if (Regex.Match(html, "<meta property=\"og:image\" content=\"([^\"]+)\"") is { Success: true } preview && previews.Add(preview.Groups[1].Value))
            {
                using var image = await client.GetAsync(preview.Groups[1].Value);

                if (image.StatusCode is not HttpStatusCode.OK || image.Content.Headers.ContentType?.MediaType is not "image/png")
                    failures.Add($"{url} has a preview image that doesn't load: {preview.Groups[1].Value}");
            }

            if (html.Contains("lp-waitlist-fields", StringComparison.Ordinal))
            {
                var sitePath = LandingSites.FromPath(new Uri(url).AbsolutePath)!.Path;

                foreach (var action in (string[])["confirm", "unsubscribe"])
                {
                    using var page = await client.GetAsync($"{sitePath}/waitlist/{action}");

                    if (page.StatusCode is not HttpStatusCode.OK)
                        failures.Add($"{url} has the waitlist's form, but {sitePath}/waitlist/{action}, which its emails link to, is missing");
                }
            }

            foreach (Match script in Regex.Matches(html, "<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline))
            {
                try
                {
                    JsonDocument.Parse(script.Groups[1].Value).Dispose();
                }
                catch (JsonException exp)
                {
                    failures.Add($"{url} has structured data that isn't JSON: {exp.Message}");
                }
            }
        }

        Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
    }

    [TestMethod]
    public async Task EverySample_Should_BeInTheSitemapInEveryLanguage()
    {
        var paths = (await SitemapUrls()).Select(url => new Uri(url).AbsolutePath.TrimEnd('/')).ToHashSet(StringComparer.Ordinal);

        foreach (var site in LandingSites.All)
        {
            foreach (var (_, culture) in LandingCultures.Supported)
            {
                var path = LandingCultures.Localize(site.Path.Length is 0 ? LandingRoutes.Home : site.Path, culture).TrimEnd('/');

                Assert.Contains(path, paths, $"{path} isn't in the sitemap");
            }
        }
    }

    [TestMethod]
    public async Task EverySample_Should_BeInstallableAsItself()
    {
        foreach (var site in LandingSites.All)
        {
            foreach (var (_, culture) in LandingCultures.Supported)
            {
                var home = LandingCultures.Localize(site.Path.Length is 0 ? LandingRoutes.Home : site.Path, culture);
                var link = Regex.Match(await client.GetStringAsync(home), "<link rel=\"manifest\" href=\"([^\"]+)\"");

                Assert.IsTrue(link.Success, $"{home} links no manifest");

                using var manifest = JsonDocument.Parse(await client.GetStringAsync(link.Groups[1].Value));

                Assert.AreEqual(site.Name, manifest.RootElement.GetProperty("name").GetString(), home);
                Assert.AreEqual(home, manifest.RootElement.GetProperty("start_url").GetString(), home);
            }
        }
    }

    /// <summary>
    /// The sitemap leaves a page out by its <see cref="NoIndexAttribute"/>, while the robots meta tag comes from the
    /// page's own head, so the two have to agree on every page.
    /// </summary>
    [TestMethod]
    public async Task EveryNoIndexPage_Should_BeMarkedSoTheSitemapLeavesItOut()
    {
        List<string> failures = [];

        var pages = typeof(LandingRoutes).Assembly.ExportedTypes
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>().Select(route => (Type: type, route.Template)))
            .Where(page => page.Template.Contains('{') is false);

        foreach (var (type, template) in pages)
        {
            using var response = await client.GetAsync(template);
            var rendersNoIndex = (await response.Content.ReadAsStringAsync()).Contains(noIndexTag, StringComparison.Ordinal);
            var markedNoIndex = type.GetCustomAttribute<NoIndexAttribute>() is not null;

            if (rendersNoIndex != markedNoIndex)
                failures.Add($"{template} ({type.Name}) {(rendersNoIndex ? "is noindex but not marked [NoIndex]" : "is marked [NoIndex] but indexable")}");
        }

        Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
    }

    [TestMethod]
    public async Task EveryChatToggle_Should_SayWhetherItIsOpen()
    {
        List<string> failures = [];
        var toggles = 0;

        foreach (var site in LandingSites.All)
        {
            var html = await client.GetStringAsync(site.Path.Length is 0 ? LandingRoutes.Home : site.Path);

            // BitButtons, whose own classes come first
            foreach (Match toggle in Regex.Matches(html, "<button[^>]*class=\"[^\"]*\\blp-chat-(bubble|concierge-tab)\\b[^\"]*\"[^>]*>"))
            {
                toggles++;

                if (toggle.Value.Contains("aria-expanded=\"false\"", StringComparison.Ordinal) is false)
                {
                    failures.Add($"{site.Key}: {toggle.Value}");
                }
            }
        }

        if (toggles is 0)
        {
            Assert.Inconclusive("No sample has a chat bubble or side tab to check.");
        }

        Assert.IsEmpty(failures, $"A screen reader can't tell these chats are closed: {string.Join(Environment.NewLine, failures)}");
    }

    [TestMethod]
    public async Task EveryLazyImage_Should_SayItIsLazyBeforeItsSource()
    {
        HashSet<string> failures = [];
        var lazy = 0;

        foreach (var url in await SitemapUrls())
        {
            var html = await client.GetStringAsync(url);

            foreach (Match tag in Regex.Matches(html, "<(img|iframe)\\b[^>]*\\bloading=\"lazy\"[^>]*>"))
            {
                lazy++;

                if (tag.Value.IndexOf(" src=", StringComparison.Ordinal) < tag.Value.IndexOf(" loading=", StringComparison.Ordinal))
                {
                    failures.Add(tag.Value);
                }
            }
        }

        if (lazy is 0)
        {
            Assert.Inconclusive("No page has a lazy image to check.");
        }

        Assert.IsEmpty(failures, $"Once the page hydrates, these download right away, because Blazor sets their src before their loading: {string.Join(Environment.NewLine, failures)}");
    }

    [TestMethod]
    [DataRow(linuxBrowser, LandingPlatform.Linux)]
    [DataRow(duckDuckGoBrowser, LandingPlatform.Android)]
    [DataRow(chromeOsBrowser, LandingPlatform.Web)]
    public async Task TheDownloadLink_Should_SendEachDeviceToItsOwnApp(string userAgent, LandingPlatform platform)
    {
        foreach (var site in LandingSites.All)
        {
            if (site.Find(platform) is not { Status: LandingPlatformStatus.Live, Url: { } url })
                continue;

            using var response = await GetAs(client, userAgent, $"{site.Path}/download");

            Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode, site.Key);
            Assert.StartsWith(url, response.Headers.Location!.ToString(), site.Key);
        }
    }

    [TestMethod]
    [DataRow("/en-US//evil.example")]
    [DataRow("/EN-us//evil.example")]
    [DataRow("/en-US///evil.example")]
    [DataRow("/en-US/%5Cevil.example")]
    public async Task TheRedirectOfADefaultLanguageAddress_Should_StayOnTheSite(string url)
    {
        using var response = await client.GetAsync(new Uri($"{server.Address.GetLeftPart(UriPartial.Authority)}{url}", new UriCreationOptions { DangerousDisablePathAndQueryCanonicalization = true }));
        var location = response.Headers.Location?.OriginalString ?? "";

        // Browsers read // and /\ as the start of another host
        Assert.IsFalse(location.StartsWith("//", StringComparison.Ordinal) || location.StartsWith("/\\", StringComparison.Ordinal), location);
    }

    [TestMethod]
    public async Task TheSkipLink_Should_TakeTheFocusPastTheNavigation()
    {
        await using var landing = await new LandingTestServer().Start();

        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var chromium = await playwright.Chromium.LaunchAsync();
        var page = await chromium.NewPageAsync();
        await page.GotoAsync(new Uri(landing.Address, $"fr-FR{LandingSites.All[0].Path}").ToString());
        // Shows once the page runs
        await page.Locator(".lp-consent").WaitForAsync();

        await page.Locator(".lp-skip").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Tab");

        Assert.IsTrue(await page.EvaluateAsync<bool>("() => document.activeElement.closest('main') !== null"), "The next stop is in the page's content.");
        Assert.Contains("fr-FR", page.Url, "The page stays in its language.");
    }

    [TestMethod]
    public async Task TheNextVisitsFiles_Should_StandIdleUntilThePageRuns()
    {
        await using var auto = await new LandingTestServer().Start(before: builder => builder.Configuration["WebAppRender:BlazorMode"] = "BlazorAuto");
        using var autoClient = auto.CreateClient();

        var html = await autoClient.GetStringAsync(SamplePath());

        Assert.Contains("rel=\"prefetch\"", html);
        Assert.DoesNotContain("rel=\"prefetch\"", Regex.Replace(html, "<template.*?</template>", "", RegexOptions.Singleline));
    }

    [TestMethod]
    [DataRow(googlebot)]
    [DataRow(lighthouse)]
    [DataRow(pageSpeed)]
    public async Task ACrawlerOrABenchmark_Should_GetThePageWithoutItsScripts(string userAgent)
    {
        using var response = await GetAs(client, userAgent, SamplePath());
        var html = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<h1", html);
        Assert.DoesNotMatchRegex(scriptTagWithSource, html);
        Assert.DoesNotContain("Blazor.start", html);
    }

    [TestMethod]
    [DataRow(browser)]
    [DataRow(duckDuckGoBrowser)]
    public async Task AVisitor_Should_GetThePageWithItsScripts(string userAgent)
    {
        using var response = await GetAs(client, userAgent, SamplePath());
        var html = await response.Content.ReadAsStringAsync();

        Assert.MatchesRegex(scriptTagWithSource, html);
        Assert.Contains("Blazor.start", html);
    }

    [TestMethod]
    public async Task AFile_Should_BeKeptOnlyAsItsOwnVersion()
    {
        await using var production = await new LandingTestServer().Start(environment: "Production");
        using var productionClient = production.CreateClient();

        const string file = "/_framework/bit.blazor.web.es2019.js";
        var version = Base64Url.EncodeToString(SHA256.HashData(await productionClient.GetByteArrayAsync(file)));

        using var own = await GetAs(productionClient, browser, $"{file}?v=sha256-{version}");
        using var other = await GetAs(productionClient, browser, $"{file}?v=sha256-{new string('A', version.Length)}");

        Assert.AreEqual(TimeSpan.FromDays(7), own.Headers.CacheControl!.MaxAge);
        Assert.IsTrue(other.Headers.CacheControl is { NoCache: true, MaxAge: null }, other.Headers.CacheControl?.ToString());
    }

    [TestMethod]
    [DataRow(googlebot)]
    [DataRow(lighthouse)]
    [DataRow(pageSpeed)]
    public async Task AScriptLessPage_Should_NeverBeOfferedToACdn(string userAgent)
    {
        await using var production = await new LandingTestServer().Start(environment: "Production");
        using var productionClient = production.CreateClient();

        using var scriptLess = await GetAs(productionClient, userAgent, SamplePath());
        using var visitors = await GetAs(productionClient, browser, SamplePath());

        Assert.IsTrue(scriptLess.Headers.CacheControl!.Private, scriptLess.Headers.CacheControl.ToString());
        Assert.IsFalse(scriptLess.Headers.CacheControl.Public, scriptLess.Headers.CacheControl.ToString());
        Assert.IsNull(scriptLess.Headers.CacheControl.SharedMaxAge, scriptLess.Headers.CacheControl.ToString());

        Assert.IsTrue(visitors.Headers.CacheControl!.Public, "A visitor's page stays cacheable, so the check above isn't just caching being off.");
        Assert.IsNotNull(visitors.Headers.CacheControl.SharedMaxAge);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("en-US/no-such-page")]
    [DataRow("robots.txt")]
    [DataRow("sitemap.xml")]
    [DataRow("styles/landing.css")]
    public async Task OutsideProduction_EveryAnswer_Should_TellSearchEnginesNotToIndex(string url)
    {
        using var response = await client.GetAsync(url is "" ? SamplePath() : url);

        Assert.AreEqual("noindex, nofollow", string.Join(", ", response.Headers.GetValues("X-Robots-Tag")));
    }

    [TestMethod]
    [DataRow("http/protobuf", "https://otlp.example.invalid:4318", true)]
    [DataRow("HTTP/JSON", "https://otlp.example.invalid:4318", true)]
    [DataRow(null, "https://otlp.example.invalid:4318", false)]
    [DataRow("grpc", "https://otlp.example.invalid:4318", false)]
    [DataRow("http/protobuf", "https://user:password@otlp.example.invalid:4318", false)]
    public async Task TheOtlpEndpoint_Should_ReachTheBrowserOnlyOverHttp(string? protocol, string endpoint, bool reachesTheBrowser)
    {
        await using var production = await new LandingTestServer().Start(environment: "Production", before: builder =>
        {
            builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] = endpoint;
            builder.Configuration["OTEL_EXPORTER_OTLP_PROTOCOL"] = protocol;
            builder.Configuration["OTEL_EXPORTER_OTLP_HEADERS"] = "x-otlp-api-key=k3y-n0t-for-pages";
        });
        using var productionClient = production.CreateClient();

        using var response = await productionClient.GetAsync(LandingSites.All[0].Path);
        var html = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(reachesTheBrowser, ConnectSources(response).Contains(endpoint));
        Assert.AreEqual(reachesTheBrowser, html.Contains(endpoint, StringComparison.Ordinal));
        Assert.DoesNotContain("k3y-n0t-for-pages", html);
    }

    [TestMethod]
    [DataRow("https://landing.example.invalid", true)]
    [DataRow("https://user:password@landing.example.invalid", false)]
    [DataRow("ftp://landing.example.invalid", false)]
    public async Task TheBelemetryOtlpEndpoint_Should_ReachTheBrowserWhileTheServerSendsOverGrpc(string endpoint, bool reachesTheBrowser)
    {
        await using var production = await new LandingTestServer().Start(environment: "Production", before: builder =>
        {
            builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] = "http://compose-dashboard:18889";
            builder.Configuration["OTEL_EXPORTER_OTLP_PROTOCOL"] = "grpc";
            builder.Configuration["Belemetry:OtlpEndpoint"] = endpoint;
        });
        using var productionClient = production.CreateClient();

        using var response = await productionClient.GetAsync(LandingSites.All[0].Path);
        var html = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(reachesTheBrowser, ConnectSources(response).Contains(endpoint));
        Assert.AreEqual(reachesTheBrowser, html.Contains(endpoint, StringComparison.Ordinal));
        Assert.DoesNotContain("compose-dashboard", html);
    }

    [TestMethod]
    public async Task TheOtlpEndpoint_Should_ReachTheWebAssemblyRuntime()
    {
        await using var landing = await new LandingTestServer().Start(before: builder =>
        {
            builder.Configuration["Belemetry:OtlpEndpoint"] = "https://landing.example.invalid";
            // Development runs on Blazor Server, where no WebAssembly runtime starts.
            builder.Configuration["WebAppRender:BlazorMode"] = "BlazorWebAssembly";
        });

        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var chromium = await playwright.Chromium.LaunchAsync();
        var page = await chromium.NewPageAsync();

        await page.GotoAsync(new Uri(landing.Address, LandingSites.All[0].Path).ToString());
        await page.WaitForFunctionAsync("() => globalThis.getDotnetRuntime?.(0) !== undefined", null, new() { Timeout = 60_000 });

        var runtimeVariables = await page.EvaluateAsync<Dictionary<string, string>>("() => globalThis.getDotnetRuntime(0).getConfig().environmentVariables");

        Assert.AreEqual("https://landing.example.invalid", runtimeVariables.GetValueOrDefault("OTEL_EXPORTER_OTLP_ENDPOINT"), "Belemetry reads the endpoint from the runtime's own variables, not from the page.");
        Assert.AreEqual("http/protobuf", runtimeVariables.GetValueOrDefault("OTEL_EXPORTER_OTLP_PROTOCOL"));
    }

    /// <summary>The samples are made up, so a site that still opens on their gallery has nothing of its own to be found by.</summary>
    [TestMethod, DoNotParallelize]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AProductionSite_Should_BeIndexed_OnlyOnceASampleIsItsHomePage(bool hasHomePage)
    {
        LandingSite[] sites = [.. LandingSites.All];
        try
        {
            for (var i = 0; i < sites.Length; i++)
            {
                LandingSites.All[i] = sites[i] with { Path = hasHomePage && i is 0 ? string.Empty : $"/{sites[i].Key}" };
            }

            await using var production = await new LandingTestServer().Start(environment: "Production");
            using var productionClient = production.CreateClient();

            using var response = await productionClient.GetAsync("alive");

            Assert.AreEqual(hasHomePage, response.Headers.Contains("X-Robots-Tag") is false);
        }
        finally
        {
            sites.CopyTo(LandingSites.All, 0);
        }
    }

    [TestMethod]
    public async Task ThePublicAddress_Should_ComeFromTheRequest()
    {
        await using var indexed = await new LandingTestServer().Start(before: builder =>
        {
            builder.Configuration["Site:AllowIndexing"] = "true";
            builder.Configuration["TrustedOrigins:0"] = "http://www.example.com";
        });
        using var indexedClient = indexed.CreateClient();
        var path = SamplePath();

        using var response = await GetFrom(indexedClient, "www.example.com", path);
        using var sitemapResponse = await GetFrom(indexedClient, "www.example.com", "sitemap.xml");
        var html = await response.Content.ReadAsStringAsync();
        var sitemap = await sitemapResponse.Content.ReadAsStringAsync();

        Assert.Contains($"rel=\"canonical\" href=\"http://www.example.com{path}\"", html);
        Assert.IsFalse(response.Headers.Contains("X-Robots-Tag"));
        Assert.IsTrue(XDocument.Parse(sitemap).Descendants(sitemapNamespace + "loc").All(loc => loc.Value.StartsWith("http://www.example.com/", StringComparison.Ordinal)));
    }

    /// <summary>
    /// <c>aspire publish</c> sets <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> on every project, which runs ASP.NET Core's own
    /// forwarded headers ahead of the site's: from any peer, it took <c>X-Forwarded-For</c> off the request, and the site's
    /// pass, seeing the visitor as the peer, left <c>X-Forwarded-Host</c> unapplied.
    /// </summary>
    [TestMethod]
    public async Task ThePublicAddress_Should_ComeFromTheForwardedHost_WhenTheHostTurnsOnForwardedHeaders()
    {
        await using var server = await new LandingTestServer().Start(before: builder =>
        {
            // What ASPNETCORE_FORWARDEDHEADERS_ENABLED=true sets.
            builder.Configuration["ForwardedHeaders_Enabled"] = "true";
            builder.Configuration["TrustedOrigins:0"] = "http://www.example.com";
        });
        using var client = server.CreateClient();

        using var request = LandingTestServer.From("203.0.113.7", HttpMethod.Get, "sitemap.xml");
        request.Headers.Add("X-Forwarded-Host", "www.example.com");
        using var response = await client.SendAsync(request);
        var sitemap = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, sitemap);
        var locations = XDocument.Parse(sitemap).Descendants(sitemapNamespace + "loc").Select(loc => loc.Value).ToArray();
        Assert.IsNotEmpty(locations);
        Assert.IsTrue(locations.All(loc => loc.StartsWith("http://www.example.com/", StringComparison.Ordinal)), string.Join(Environment.NewLine, locations));
    }

    /// <summary>No proxy of the template sends it, so a visitor could put a path of their own into every address of the page.</summary>
    [TestMethod]
    public async Task AForwardedPrefix_Should_NotChangeThePagesAddresses()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, SamplePath());
        request.Headers.Add("X-Forwarded-Prefix", "/evil");

        using var response = await client.SendAsync(request);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("/evil", await response.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Out of process, the ASP.NET Core Module appends IIS's own hop to <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c>,
    /// and the forwarded headers pass of IIS integration takes that hop off before the site's pass reads the proxy's. Behind
    /// a proxy that reaches IIS over http, such as a Cloudflare Tunnel, the site with that pass turned off took IIS's http
    /// for the visitor's scheme, and sent every https request to the address it was already on.
    /// </summary>
    [TestMethod]
    public async Task AnHttpsRequest_Should_ReachTheSite_WhenIisHostsItOutOfProcess()
    {
        await using var server = await new LandingTestServer().Start(environment: "Production", before: builder =>
        {
            builder.Configuration["ANCM_HTTPS_PORT"] = "443";
            // What UseIISIntegration registers when the ASP.NET Core Module starts the site.
            builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(options => options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto);
            builder.Services.AddSingleton<IStartupFilter, IisForwardedHeadersFilter>();
        });
        using var client = server.CreateClient();

        using (var http = await client.GetAsync("sitemap.xml"))
        {
            Assert.AreEqual(HttpStatusCode.TemporaryRedirect, http.StatusCode, "An http request isn't sent to https, so this test proves nothing.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, "sitemap.xml");
        // What a proxy on the same host sends IIS over http, and the hop the ASP.NET Core Module adds.
        request.Headers.Add("X-Forwarded-For", "203.0.113.7, 127.0.0.1");
        request.Headers.Add("X-Forwarded-Proto", "https, http");
        using var https = await client.SendAsync(request);

        Assert.AreEqual(HttpStatusCode.OK, https.StatusCode, $"An https request is sent to {https.Headers.Location}.");
    }

    private sealed class IisForwardedHeadersFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.UseForwardedHeaders();
            next(app);
        };
    }

    [TestMethod]
    public async Task TheSeoFiles_Should_NeverHandOneHostsAddressesToAnother()
    {
        await using var cached = await new LandingTestServer().Start(before: builder => builder.Configuration["TrustedOrigins:0"] = "http://*.example.com");
        using var cachedClient = cached.CreateClient();

        foreach (var file in new[] { "robots.txt", "sitemap.xml", "llms.txt" })
        {
            using var first = await GetFrom(cachedClient, "one.example.com", file);
            using var second = await GetFrom(cachedClient, "one.example.com", file);
            using var madeUpQuery = await GetFrom(cachedClient, "one.example.com", $"{file}?a=1");
            using var otherHost = await GetFrom(cachedClient, "two.example.com", file);

            Assert.AreEqual(HttpStatusCode.OK, first.StatusCode);
            Assert.IsTrue(second.Headers.Age.HasValue, $"{file} should come from the output cache the second time, or nothing here is tested.");
            Assert.IsTrue(madeUpQuery.Headers.Age.HasValue, $"A made-up query should get the cached {file}.");
            Assert.Contains("two.example.com", await otherHost.Content.ReadAsStringAsync(), file);
        }
    }

    [TestMethod]
    public async Task TheHealthEndpoint_Should_SayDegraded_WithoutAnSmtpServer()
    {
        using var response = await client.GetAsync("health");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("Degraded", await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task TheHealthEndpoint_Should_FailWhenTheSmtpServerDoes_AndLeaveAliveAlone()
    {
        await using var noMail = await new LandingTestServer().Start(before: builder => builder.Configuration["ConnectionStrings:smtp"] = "Endpoint=smtp://127.0.0.1:1");
        using var noMailClient = noMail.CreateClient();

        using var health = await noMailClient.GetAsync("health");
        using var alive = await noMailClient.GetAsync("alive");

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, health.StatusCode);
        Assert.AreEqual("Unhealthy", await health.Content.ReadAsStringAsync(), "The answer stays the bare status: this endpoint is public.");
        Assert.AreEqual(HttpStatusCode.OK, alive.StatusCode, "Deployments check /alive, and a mail outage must not restart the site.");
    }

    [TestMethod]
    [DataRow(HealthStatus.Healthy)]
    [DataRow(HealthStatus.Unhealthy)]
    public async Task TheMailServer_Should_BeSignedInToOnce_HoweverOftenHealthIsAsked(HealthStatus status)
    {
        var check = new CountingHealthCheck(status);
        var kept = new KeptHealthCheck(check);

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => kept.CheckHealthAsync(new())));

        Assert.IsTrue(results.All(result => result.Status == status));
        Assert.AreEqual(1, check.Checks);
    }

    private sealed class CountingHealthCheck(HealthStatus status) : IHealthCheck
    {
        public int Checks;

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Checks);
            await Task.Yield();
            return new(status);
        }
    }

    [TestMethod]
    [DataRow("Production", true)]
    [DataRow("Development", false)]
    public async Task TheHealthOfAWaitlistKeptInMemory_Should_BeDegraded_OutsideDevelopment(string environment, bool reported)
    {
        await using var landing = await new LandingTestServer().Start(environment: environment);
        await using var scope = landing.Services.CreateAsyncScope();

        if (scope.ServiceProvider.GetRequiredService<IWaitlistStore>() is not InMemoryWaitlistStore)
        {
            Assert.Inconclusive("The waitlist is kept somewhere else.");
        }

        var health = await landing.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        Assert.AreEqual(reported, health.Entries.TryGetValue("waitlist", out var waitlist));
        if (reported)
        {
            Assert.AreEqual(HealthStatus.Degraded, waitlist.Status);
        }
    }

    [TestMethod]
    [DataRow("Email:DefaultFromEmail", "")]
    [DataRow("Email:DefaultFromEmail", "not-an-email")]
    [DataRow("Email:DefaultFromName", "")]
    [DataRow("AI:OpenAI:ChatModel", "")]
    public async Task InvalidSettings_Should_StopTheStart(string key, string value)
    {
        await using var invalid = new LandingTestServer();

        await Assert.ThrowsAsync<Microsoft.Extensions.Options.OptionsValidationException>(() => invalid.Start(before: builder => builder.Configuration[key] = value));
    }

    [TestMethod]
    public async Task ASmtpPortThatNoEmailCanUse_Should_StopTheStart()
    {
        await using var invalid = new LandingTestServer();

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => invalid.Start(before: builder => builder.Configuration["ConnectionStrings:smtp"] = "Endpoint=smtp://mail.example:465;UserName=a;Password=b"));

        Assert.Contains("465", refused.Message);
    }

    [TestMethod]
    public async Task AFailureWhilePrerendering_Should_AnswerAnErrorThatNoCdnKeeps_AndBeLoggedOnce()
    {
        if (LandingSites.Find("minimal") is not { } sample)
        {
            Assert.Inconclusive("The sample that shows the waitlist is gone.");
            return;
        }

        const string failure = "The waitlist failed.";
        var log = new RecordingErrorLog();
        await using var failing = await new LandingTestServer().Start(builder => builder.Logging.AddProvider(log), services => services.AddScoped<IWaitlistClient>(_ => throw new InvalidOperationException(failure)), "Production");
        using var failingClient = failing.CreateClient();

        using var response = await failingClient.GetAsync(sample.Path);

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.IsFalse(response.Headers.CacheControl?.Public ?? false, "A CDN must not keep it.");
        Assert.ContainsSingle(log.Errors.Where(error => error == failure));
        Assert.IsEmpty(log.Warnings.Where(warning => warning == failure), $"{log.Warnings.Count} warnings for one failed request.");
    }

    private static string SamplePath() => LandingSites.All[0].Path.Length is 0 ? LandingRoutes.Home : LandingSites.All[0].Path;

    private static async Task<HttpResponseMessage> GetFrom(HttpClient httpClient, string host, string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Host = host;

        return await httpClient.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> GetAs(HttpClient httpClient, string userAgent, string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);

        return await httpClient.SendAsync(request);
    }

    private static string[] ConnectSources(HttpResponseMessage response) =>
        string.Join(", ", response.Headers.GetValues("Content-Security-Policy"))
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Single(directive => directive.StartsWith("connect-src ", StringComparison.Ordinal))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static async Task<string[]> SitemapUrls()
    {
        var sitemap = XDocument.Parse(await client.GetStringAsync("sitemap.xml"));

        return [.. sitemap.Descendants(sitemapNamespace + "loc").Select(loc => loc.Value)];
    }
}
