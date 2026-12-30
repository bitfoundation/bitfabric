using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.Components;

namespace Boilerplate.LandingPage.Server.Features.Seo;

public static class SeoEndpoints
{
    private static readonly XNamespace sitemapNamespace = "http://www.sitemaps.org/schemas/sitemap/0.9";
    private static readonly XNamespace xhtmlNamespace = "http://www.w3.org/1999/xhtml";

    /// <summary>How the crawler files are asked for: some tools send HEAD, which only asks whether a file is there.</summary>
    private static readonly string[] getAndHead = [HttpMethods.Get, HttpMethods.Head];

    // Every page with a fixed route, so a new page needs no entry here, except the pages marked [NoIndex]
    public static string[] Pages => field ??= [.. typeof(Client.Program).Assembly.ExportedTypes
        .Where(type => type.GetCustomAttribute<NoIndexAttribute>() is null)
        .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
        .Select(route => route.Template)
        .Where(template => template.Contains('{') is false)
        .Distinct()
        .Order(StringComparer.Ordinal)];

    /// <summary>Goes ahead of the redirects and the files, as a picture is listed by its own address too.</summary>
    public static void UseLandingNoIndex(this WebApplication app)
    {
        var settings = app.Services.GetRequiredService<LandingServerSettings>();

        var hasHomePage = LandingSites.All.Any(site => site.Path.Length is 0);

        if ((settings.Site.AllowIndexing ?? (app.Environment.IsProduction() && hasHomePage)) is false)
        {
            app.Use(async (context, next) =>
            {
                context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                await next.Invoke();
            });
        }
    }

    public static void MapLandingSeo(this WebApplication app)
    {
        app.MapMethods("/robots.txt", getAndHead, (HttpContext context) =>
        {
            var siteUrl = context.GetSiteUrl();

            var robots = new StringBuilder()
                .AppendLine("User-agent: *")
                .AppendLine("Allow: /")
                .AppendLine("Disallow: /api/")
                .AppendLine()
                .AppendLine($"Sitemap: {new Uri(siteUrl, "sitemap.xml")}")
                .ToString();

            return Results.Text(robots, "text/plain; charset=utf-8");
        }).ExcludeFromDescription().CacheOutput(LandingOutputCaches.SeoFiles);

        app.MapMethods("/sitemap.xml", getAndHead, (HttpContext context) =>
        {
            var siteUrl = context.GetSiteUrl();

            var urls = Pages.SelectMany(page => LandingCultures.Supported.Select(s => (page, culture: s.Culture)))
                .Select(entry => new XElement(sitemapNamespace + "url",
                    new XElement(sitemapNamespace + "loc", Absolute(siteUrl, entry.page, entry.culture)),
                    LandingCultures.InvariantGlobalization
                        ? null
                        : LandingCultures.Alternates.Select(alternate => new XElement(xhtmlNamespace + "link",
                            new XAttribute("rel", "alternate"),
                            new XAttribute("hreflang", alternate.Language),
                            new XAttribute("href", Absolute(siteUrl, entry.page, alternate.Culture))))));

            var document = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement(sitemapNamespace + "urlset",
                new XAttribute(XNamespace.Xmlns + "xhtml", xhtmlNamespace),
                urls));

            return Results.Text($"{document.Declaration}{document.ToString(SaveOptions.DisableFormatting)}", "application/xml; charset=utf-8");
        }).ExcludeFromDescription().CacheOutput(LandingOutputCaches.SeoFiles);

        app.MapMethods("/llms.txt", getAndHead, (HttpContext context) =>
        {
            var siteUrl = context.GetSiteUrl();

            var llms = new StringBuilder()
                .AppendLine($"# {LandingSites.All.FirstOrDefault(site => site.Path.Length is 0)?.Name ?? "Boilerplate"}")
                .AppendLine();

            foreach (var site in LandingSites.All)
            {
                llms.AppendLine($"## {site.Name}").AppendLine();

                foreach (var page in Pages.Where(p => p == site.Path || p.StartsWith($"{site.Path}/", StringComparison.Ordinal)))
                {
                    llms.AppendLine($"- [{page}]({Absolute(siteUrl, page, LandingCultures.Default)})");
                }

                llms.AppendLine();
            }

            return Results.Text(llms.ToString(), "text/plain; charset=utf-8");
        }).ExcludeFromDescription().CacheOutput(LandingOutputCaches.SeoFiles);
    }

    public static string Absolute(Uri siteUrl, string page, CultureInfo culture)
    {
        return new Uri(siteUrl, LandingCultures.Localize(page, culture).TrimStart('/')).ToString();
    }
}
