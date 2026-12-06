namespace Boilerplate.LandingPage.Client.Infrastructure;

/// <summary>
/// Marks a page search engines should not list, such as the waitlist's confirm and unsubscribe pages: <c>sitemap.xml</c>
/// leaves its routes out. The page still renders the robots meta tag itself, by passing <c>NoIndex</c> to its
/// <c>LandingHead</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class NoIndexAttribute : Attribute
{
}
