namespace Bit.Fabric.LandingPage.Client.Infrastructure;

/// <summary>
/// How long a page's prerendered HTML may be kept: in the server's output cache and on the CDN's edge for
/// <see cref="SharedMaxAge"/> seconds, which the deployment purges, and in the browser for <see cref="MaxAge"/>, which
/// nothing can purge. Every page of the landing page is the same for every visitor. On a page's class, or a file's endpoint.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class LandingResponseCacheAttribute : Attribute
{
    public int MaxAge { get; set; }

    public int SharedMaxAge { get; set; }

    /// <summary>Whether the page reads its address's query, so each query's page is kept apart. Any other page is kept once.</summary>
    public bool VaryByQuery { get; set; }
}
