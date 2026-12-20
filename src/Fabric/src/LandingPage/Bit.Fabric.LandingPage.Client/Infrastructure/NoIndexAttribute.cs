namespace Bit.Fabric.LandingPage.Client.Infrastructure;

/// <summary>
/// Marks a <see cref="LandingRoutes"/> url, or a page, as one search engines should not index: <c>LandingPageData</c>
/// renders the robots meta tag on it, the server sends an <c>X-Robots-Tag</c> header, and <c>sitemap.xml</c> leaves it out.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Class)]
public sealed class NoIndexAttribute : Attribute
{
}
