namespace Microsoft.AspNetCore.Http;

public static partial class HttpRequestExtensions
{
    extension(HttpRequest request)
    {
        public bool IsStreamPrerenderingSuppressed()
        {
            if (request.HttpContext.IsSharedResponseCacheEnabled())
                return true; // The response from streaming pre-rendering is not suitable for caching in ASP.NET Core's output caching mechanism or on CDN edge servers.

            // Once a part of a 404 page is sent, RazorComponentEndpointInvoker fails as it ends and cuts the page off.
            if (request.Path.Value?.Contains(PageUrls.NotFound, StringComparison.InvariantCultureIgnoreCase) is true)
                return true;

            // A status page's head names the app only once its data is in, and a chat app shows a shared link by the first part alone.
            if (request.Path.Value?.Contains("/status/", StringComparison.OrdinalIgnoreCase) is true)
                return true;

            // Both predicates, because App.razor omits the scripts for both - and everything streaming defers is
            // delivered in <blazor-ssr> blocks that only the scripts can apply. A caller without them would be handed
            // a document whose deferred half never arrives.
            return request.IsCrawlerClient() || request.IsLightHouseRequest();
        }
    }
}
