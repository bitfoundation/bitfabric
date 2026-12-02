using Bit.Fabric.Client.Core.Infrastructure.Services.Contracts;

namespace Bit.Fabric.Server.Web.Infrastructure.Services;

/// <summary>The web server's <see cref="ISiteText"/>: the same text <c>/llms-full.txt</c> serves, on this request's own address.</summary>
public class ServerSiteText(PageMarkdown pageMarkdown, IHttpContextAccessor httpContextAccessor, AbsoluteServerAddressProvider serverAddress) : ISiteText
{
    public Task<string?> LlmsFull(CancellationToken cancellationToken)
        => pageMarkdown.All(SitemapPages.All(), httpContextAccessor.HttpContext!.Request.GetBaseUrl(), PublicMcp.Address(serverAddress), cancellationToken);
}
