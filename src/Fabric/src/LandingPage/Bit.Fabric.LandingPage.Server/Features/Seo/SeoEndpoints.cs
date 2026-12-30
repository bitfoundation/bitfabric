using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.LandingPage.Server.Features.Seo;

/// <summary>
/// What search engines and AI agents read of the site besides its pages: the sitemap, robots.txt, llms.txt, each page as
/// Markdown, llms-full.txt, the evaluation brief and security.txt.
/// </summary>
public static partial class SeoEndpoints
{
    /// <summary>How the crawler files are asked for: some tools send HEAD, which only asks whether a file is there.</summary>
    private static readonly string[] getAndHead = [HttpMethods.Get, HttpMethods.Head];

    extension(WebApplication app)
    {
        public WebApplication MapLandingSeo()
        {
            const string siteMapHeader = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<urlset xmlns=""http://www.sitemaps.org/schemas/sitemap/0.9"">";

            app.MapMethods("/sitemap_index.xml", getAndHead, [LandingResponseCache(SharedMaxAge = 3600 * 24 * 7)] async (context) =>
            {
                var sitemapIndex = @$"<?xml version=""1.0"" encoding=""UTF-8""?>
<sitemapindex xmlns=""http://www.sitemaps.org/schemas/sitemap/0.9"">
    <sitemap><loc>{new Uri(context.Request.GetBaseUrl(), "sitemap.xml")}</loc></sitemap>
</sitemapindex>";

                context.Response.Headers.ContentType = "application/xml";

                await context.Response.WriteAsync(sitemapIndex, context.RequestAborted);
            }).CacheOutput(LandingOutputCaches.ResponseCache).ExcludeFromDescription();

            app.MapMethods("/sitemap.xml", getAndHead, [LandingResponseCache(SharedMaxAge = 3600 * 24 * 7)] async (context) =>
            {
                var urls = SitemapPages.All();

                // Culture-prefixed urls only: the bare url always 302s (See UseLandingCultureUrls), and a sitemap
                // entry that always redirects is one crawlers flag rather than index.
                urls = LandingCultures.InvariantGlobalization is false
                        ? [.. LandingCultures.Supported.SelectMany(sc => urls.Select(url => $"{sc.Culture.Name}{url}"))]
                        : urls;

                var baseUrl = context.Request.GetBaseUrl();

                var siteMap = @$"{siteMapHeader}
    {string.Join(Environment.NewLine, urls.Select(u => $"<url><loc>{new Uri(baseUrl, u)}</loc></url>"))}
</urlset>";

                context.Response.Headers.ContentType = "application/xml";

                await context.Response.WriteAsync(siteMap, context.RequestAborted);
            }).CacheOutput(LandingOutputCaches.ResponseCache).ExcludeFromDescription();

            app.MapMethods("/robots.txt", getAndHead, [LandingResponseCache(SharedMaxAge = 3600 * 24 * 7)] async (context) =>
            {
                var robots = "User-agent: *\nDisallow:\n";

                if (app.Environment.IsProduction())
                {
                    robots += $"\nSitemap: {new Uri(context.Request.GetBaseUrl(), "sitemap_index.xml")}\n";
                }

                context.Response.Headers.ContentType = "text/plain; charset=utf-8";

                await context.Response.WriteAsync(robots, context.RequestAborted);
            }).CacheOutput(LandingOutputCaches.ResponseCache).ExcludeFromDescription();

            // https://llmstxt.org - a markdown file that tells AI agents what the site is and which of its pages to read.
            // Written by hand for bit Fabric (Seo/llms.txt). Its links carry this host's own address, so the Test
            // site's lead to the Test site. Its {{Releases}} is a link to each version's release notes, newest first, and its prices are AppPricing's.
            var llmsTxt = ReadSeoFile("llms.txt").Replace("{{Releases}}",
                string.Join(", ", LandingReleases.All.Select(release => $"[{release.Version}]({{{{Origin}}}}/en-US{LandingRoutes.Release(release.Version)})")),
                StringComparison.Ordinal)
                .Replace("{{Pro}}", $"€{AppPricing.ProMonthly:0}", StringComparison.Ordinal)
                .Replace("{{ProProjects}}", $"{AppPricing.ProProjects}", StringComparison.Ordinal)
                .Replace("{{Scale}}", $"€{AppPricing.ScaleMonthly:0}", StringComparison.Ordinal)
                .Replace("{{TrialDays}}", $"{AppPricing.TrialDays}", StringComparison.Ordinal)
                .Replace("{{Server}}", $"€{AppPricing.ServerMonthly}", StringComparison.Ordinal);

            app.MapMethods("/llms.txt", getAndHead, [LandingResponseCache(SharedMaxAge = 3600 * 24 * 7)] async (HttpContext context, IStringLocalizer<LandingStrings> localizer, TimeProvider timeProvider, LandingAddresses addresses) =>
            {
                context.Response.Headers.ContentType = "text/plain; charset=utf-8";

                // bit Fabric's public MCP server is on the api's address, which an evaluating AI asks first (See PublicMcp).
                var text = WithOrigin(llmsTxt, context).Replace("{{PublicMcp}}", PublicMcp.Address(addresses.Api), StringComparison.Ordinal)
                    .Replace("{{OwnBill}}", $"€{AppHomeCostCalculator.PaidOf(localizer).Where(item => item.StartsOn).Sum(item => item.Euros)}", StringComparison.Ordinal)
                    .Replace("{{MadeOn}}", EvaluationBrief.MadeOnLine(timeProvider.GetUtcNow()), StringComparison.Ordinal);

                await context.Response.WriteAsync(text, context.RequestAborted);
            }).CacheOutput(LandingOutputCaches.ResponseCache).ExcludeFromDescription();

            // /pricing as Markdown for AI agents, which the page links from its head. AppPricing writes it from the texts and
            // the bill the page renders, so the two can't say different things; in English, the language agents read, with
            // links that carry this host's own address.
            app.MapMethods(AppPricing.MarkdownUrl, getAndHead, [LandingResponseCache(SharedMaxAge = 3600 * 24)] async (HttpContext context, IStringLocalizer<LandingStrings> localizer) =>
            {
                CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = LandingCultures.Default;

                var origin = context.Request.GetBaseUrl().ToString().TrimEnd('/');
                var markdown = AppPricing.Markdown(localizer,
                    pageUrl: $"{origin}{LandingCultures.GetCurrentCultureUrl(LandingRoutes.Pricing)}",
                    featuresUrl: $"{origin}{LandingCultures.GetCurrentCultureUrl(LandingRoutes.Features)}",
                    getStartedUrl: $"{origin}{LandingCultures.GetCurrentCultureUrl(LandingRoutes.NewProject)}");

                context.Response.Headers.ContentType = "text/plain; charset=utf-8";

                await context.Response.WriteAsync(markdown, context.RequestAborted);
            }).CacheOutput(LandingOutputCaches.ResponseCache).ExcludeFromDescription();

            // /cost as Markdown for AI agents, which the page links from its head. AppCostCase writes it from the texts and
            // the figures the page renders, so the two can't say different things; in English, with links that carry this
            // host's own address.
            app.MapMethods(AppCostCase.MarkdownUrl, getAndHead, [LandingResponseCache(SharedMaxAge = 3600 * 24)] async (HttpContext context, IStringLocalizer<LandingStrings> localizer) =>
            {
                CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = LandingCultures.Default;

                var origin = context.Request.GetBaseUrl().ToString().TrimEnd('/');
                var markdown = AppCostCase.Markdown(localizer,
                    pageUrl: $"{origin}{LandingCultures.GetCurrentCultureUrl(LandingRoutes.Cost)}",
                    pricingUrl: $"{origin}{LandingCultures.GetCurrentCultureUrl(LandingRoutes.Pricing)}",
                    getStartedUrl: $"{origin}{LandingCultures.GetCurrentCultureUrl(LandingRoutes.NewProject)}");

                context.Response.Headers.ContentType = "text/plain; charset=utf-8";

                await context.Response.WriteAsync(markdown, context.RequestAborted);
            }).CacheOutput(LandingOutputCaches.ResponseCache).ExcludeFromDescription();

            // /cli as Markdown for AI agents, which the page links from its head. AppCliGuide writes it from the texts the page
            // renders, so the two can't say different things; in English, with links that carry this host's own address.
            app.MapMethods(AppCliGuide.MarkdownUrl, getAndHead, [LandingResponseCache(SharedMaxAge = 3600 * 24)] async (HttpContext context, IStringLocalizer<LandingStrings> localizer, IBitCliInstallVersion installVersion) =>
            {
                CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = LandingCultures.Default;

                var version = await installVersion.Get(context.RequestAborted);
                if (version is null)
                {
                    context.MarkIncomplete();
                }

                var origin = context.Request.GetBaseUrl().ToString().TrimEnd('/');
                var markdown = AppCliGuide.Markdown(localizer,
                    pageUrl: $"{origin}{LandingCultures.GetCurrentCultureUrl(LandingRoutes.Cli)}",
                    getStartedUrl: $"{origin}{LandingCultures.GetCurrentCultureUrl(LandingRoutes.NewProject)}",
                    installVersion: version);

                context.Response.Headers.ContentType = "text/plain; charset=utf-8";

                await context.Response.WriteAsync(markdown, context.RequestAborted);
            }).CacheOutput(LandingOutputCaches.ResponseCache).ExcludeFromDescription();

            // The short brief an AI evaluating bit Fabric reads first, which llms.txt points to (See EvaluationBrief).
            app.MapMethods(EvaluationBrief.MarkdownUrl, getAndHead, [LandingResponseCache(SharedMaxAge = 3600 * 24)] async (HttpContext context, IStringLocalizer<LandingStrings> localizer, TimeProvider timeProvider, LandingAddresses addresses) =>
            {
                CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = LandingCultures.Default;

                context.Response.Headers.ContentType = "text/plain; charset=utf-8";

                await context.Response.WriteAsync(EvaluationBrief.Markdown(localizer, context.Request.GetBaseUrl(), PublicMcp.Address(addresses.Api), timeProvider.GetUtcNow()), context.RequestAborted);
            }).CacheOutput(LandingOutputCaches.ResponseCache).ExcludeFromDescription();

            // Every other public page as Markdown, made from what the page pre-renders (See PageMarkdown), and one file
            // for an AI that reads the whole site at once (https://llmstxt.org); in English, with this host's own address.
            // Each is plain text, which every browser shows and every AI's web fetch reads, where text/markdown may be downloaded.
            // The pages whose copy is written by hand above keep it; llms-full.txt still takes them from their pages, like the others.
            string[] handWritten = [AppPricing.MarkdownUrl, AppCostCase.MarkdownUrl, AppCliGuide.MarkdownUrl];
            var markdownPages = SitemapPages.All();

            foreach (var page in markdownPages.Where(page => handWritten.Contains(PageMarkdown.MarkdownUrl(page)) is false))
            {
                app.MapMethods(PageMarkdown.MarkdownUrl(page), getAndHead, [LandingResponseCache(SharedMaxAge = 3600 * 24)] async (HttpContext context, PageMarkdown pageMarkdown) =>
                {
                    if (await pageMarkdown.Of(page, context.Request.GetBaseUrl(), context.RequestAborted) is not { } markdown)
                    {
                        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                        return;
                    }

                    context.Response.Headers.ContentType = "text/plain; charset=utf-8";

                    await context.Response.WriteAsync(markdown, context.RequestAborted);
                }).CacheOutput(LandingOutputCaches.ResponseCache).ExcludeFromDescription();
            }

            app.MapMethods("/llms-full.txt", getAndHead, [LandingResponseCache(SharedMaxAge = 3600 * 24)] async (HttpContext context, PageMarkdown pageMarkdown, LandingAddresses addresses) =>
            {
                // A page that can't be read fails the whole file rather than leaving it out: a 503 isn't cached, a partial site would be.
                if (await pageMarkdown.All(markdownPages, context.Request.GetBaseUrl(), PublicMcp.Address(addresses.Api), context.RequestAborted) is not { } full)
                {
                    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                    return;
                }

                context.Response.Headers.ContentType = "text/plain; charset=utf-8";

                await context.Response.WriteAsync(full, context.RequestAborted);
            }).CacheOutput(LandingOutputCaches.ResponseCache).ExcludeFromDescription();

            // https://www.rfc-editor.org/rfc/rfc9116 - whom to tell about a vulnerability. Its Expires is a date in the file,
            // renewed by hand before it passes (See HomePageSeoTests).
            var securityTxt = ReadSeoFile("security.txt");

            app.MapMethods("/.well-known/security.txt", getAndHead, [LandingResponseCache(SharedMaxAge = 3600 * 24)] async (context) =>
            {
                context.Response.Headers.ContentType = "text/plain; charset=utf-8";

                await context.Response.WriteAsync(WithOrigin(securityTxt, context), context.RequestAborted);
            }).CacheOutput(LandingOutputCaches.ResponseCache).ExcludeFromDescription();

            return app;
        }
    }

    /// <summary>A text file embedded from Features/Seo, with LF line ends whatever the checkout did to them.</summary>
    private static string ReadSeoFile(string name)
    {
        using var stream = typeof(SeoEndpoints).Assembly.GetManifestResourceStream($"Seo/{name}")
            ?? throw new InvalidOperationException($"Seo/{name} isn't embedded in the landing page's server.");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }

    /// <summary>The file with <c>{{Origin}}</c> replaced by the address this host answers on, without its trailing slash.</summary>
    private static string WithOrigin(string text, HttpContext context)
        => text.Replace("{{Origin}}", context.Request.GetBaseUrl().ToString().TrimEnd('/'), StringComparison.Ordinal);
}
