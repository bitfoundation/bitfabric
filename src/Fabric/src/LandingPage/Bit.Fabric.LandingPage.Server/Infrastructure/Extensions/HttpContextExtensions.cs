namespace Bit.Fabric.LandingPage.Server.Infrastructure.Extensions;

public static class HttpContextExtensions
{
    // [mirror] crawler and benchmark detection - keep in sync with:
    // - src/Server/Bit.Fabric.Server.Shared/Infrastructure/Extensions/HttpRequestExtensions.cs
    private static readonly string[] CrawlerUserAgentTokens =
    [
        "googlebot", "storebot-google", "google-inspectiontool", "googleother", "google-extended",
        "adsbot-google", "mediapartners-google",
        "bingbot", "adidxbot", "msnbot", "bingpreview",
        "slurp", // Yahoo
        "duckduckbot", "duckassistbot",
        "yandexbot", "yandexmobilebot", "yandeximages",
        "baiduspider", "applebot", "petalbot", "seznambot"
    ];

    extension(HttpRequest request)
    {
        public bool IsLightHouseRequest()
        {
            return request.GetLoweredUserAgent().Contains("lighthouse");
        }

        public bool IsCrawlerClient()
        {
            var agent = request.GetLoweredUserAgent();

            return CrawlerUserAgentTokens.Any(agent.Contains);
        }

        public string GetLoweredUserAgent()
        {
            return request.Headers.UserAgent.ToString().ToLowerInvariant();
        }

        // [mirror] the request's own address - keep in sync with:
        // - src/Server/Bit.Fabric.Server.Shared/Infrastructure/Extensions/HttpRequestExtensions.cs (GetBaseUrl)
        public Uri GetBaseUrl()
        {
            var uriBuilder = new UriBuilder(request.Scheme, request.Host.Host, request.Host.Port ?? -1);
            if (uriBuilder.Uri.IsDefaultPort)
            {
                uriBuilder.Port = -1;
            }

            return uriBuilder.Uri;
        }

        public Uri GetUri() => new(Microsoft.AspNetCore.Http.Extensions.UriHelper.GetEncodedUrl(request));
    }

    extension(HttpContext context)
    {
        /// <summary>Marks an answer made without something it should have (See <see cref="IPageCompleteness"/>).</summary>
        public void MarkIncomplete() => context.Items[nameof(IPageCompleteness)] = true;

        public bool IsIncomplete() => context.Items.ContainsKey(nameof(IPageCompleteness));

        public bool IsBlazorPageContext() => context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Components.Endpoints.ComponentTypeMetadata>() is not null;

        // The rate limits key on this, so behind a proxy it relies on UseLandingForwardedHeaders running first
        public string GetClientIp() => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        public Uri GetSiteUrl()
        {
            var siteUrl = new Uri($"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}/");

            // Any client can write the Host header, so it only becomes a link when TrustedOrigins vouches for it
            if (context.RequestServices.GetRequiredService<LandingServerSettings>().IsTrustedOrigin(siteUrl) is false)
                throw new BadHttpRequestException($"Untrusted host {siteUrl.Authority}");

            return siteUrl;
        }
    }
}
