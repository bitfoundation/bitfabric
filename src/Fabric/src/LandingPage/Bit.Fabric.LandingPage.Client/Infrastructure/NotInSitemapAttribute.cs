namespace Bit.Fabric.LandingPage.Client.Infrastructure;

/// <summary>
/// Leaves a <see cref="LandingRoutes"/> url out of <c>sitemap.xml</c> while search engines may still index it. A page that
/// carries <see cref="NoIndexAttribute"/> is left out of the sitemap already.
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class NotInSitemapAttribute : Attribute
{
}
