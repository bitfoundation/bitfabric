namespace Bit.Fabric.LandingPage.Server.Features.Seo;

/// <summary>The landing server's <see cref="ISiteText"/>: the same text <c>/llms-full.txt</c> serves, on this request's own address.</summary>
public class ServerSiteText(PageMarkdown pageMarkdown, IHttpContextAccessor httpContextAccessor, LandingAddresses addresses) : ISiteText
{
    public Task<string?> LlmsFull(CancellationToken cancellationToken)
        => pageMarkdown.All(SitemapPages.All(), httpContextAccessor.HttpContext!.Request.GetBaseUrl(), PublicMcp.Address(addresses.Api), cancellationToken);
}
