using System.Reflection;
using System.Text.RegularExpressions;

namespace Bit.Fabric.LandingPage.Server.Features.Seo;

/// <summary>
/// The public pages, each by its address without a culture, as the sitemap lists them under every culture and the Markdown
/// copies take them (See PageMarkdown): every page of a route of its own, then each version's release notes, whose page
/// takes the version from its address.
/// </summary>
public static partial class SitemapPages
{
    public static string[] All() => [.. typeof(Client.Program).Assembly.ExportedTypes
        .SelectMany(t => t.GetCustomAttributes<Microsoft.AspNetCore.Components.RouteAttribute>())
        .Where(att => RouteRegex().IsMatch(att.Template) is false)
        .Select(att => att.Template)
        // A page search engines should not index has no place in the list of pages to index (See NotInSitemapAttribute).
        .Where(url => LandingRoutes.NotInSitemapUrls.Contains(url) is false)
        .Concat(LandingReleases.All.Select(release => LandingRoutes.Release(release.Version)))
        .Distinct(StringComparer.OrdinalIgnoreCase)];

    [GeneratedRegex(@"\{.*?\}")]
    private static partial Regex RouteRegex();
}
