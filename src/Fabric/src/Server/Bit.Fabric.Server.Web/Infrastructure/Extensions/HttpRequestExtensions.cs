using Bit.Fabric.Server.Web.Infrastructure.Services;

namespace Microsoft.AspNetCore.Http;

public static partial class HttpRequestExtensions
{
    extension(HttpRequest request)
    {
        public bool IsStreamPrerenderingSuppressed()
        {
            if (request.HttpContext.IsSharedResponseCacheEnabled())
                return true; // The response from streaming pre-rendering is not suitable for caching in ASP.NET Core's output caching mechanism or on CDN edge servers.

            // A page's Markdown copy is made from the html alone, so it needs the page whole (See PageMarkdown.UserAgent).
            if (request.Headers.UserAgent.ToString().StartsWith(PageMarkdown.UserAgent, StringComparison.Ordinal))
                return true;

            // A team's own host name: the head names the team only once the status page's data is in, and a streamed
            // first part would name bit Fabric.
            if (request.HttpContext.Items.ContainsKey(Microsoft.AspNetCore.Builder.StatusPageHostNamesExtensions.RewrittenKey))
                return true;

            // Both predicates, because App.razor omits the scripts for both - and everything streaming defers is
            // delivered in <blazor-ssr> blocks that only the scripts can apply. A caller without them would be handed
            // a document whose deferred half never arrives.
            return request.IsCrawlerClient() || request.IsLightHouseRequest();
        }
    }
}
