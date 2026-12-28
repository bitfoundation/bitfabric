namespace Microsoft.AspNetCore.Http;

public static partial class HttpContextExtensions
{
    // [mirror] crawler and benchmark detection - keep in sync with:
    // - src/Server/Boilerplate.Server.Shared/Infrastructure/Extensions/HttpRequestExtensions.cs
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
    }

    extension(HttpContext context)
    {
        // The rate limits key on this, so behind a proxy it relies on UseLandingForwardedHeaders running first. An IPv6 address
        // counts by its /64, which one home or server holds whole.
        public string GetClientIp() => context.Connection.RemoteIpAddress is { AddressFamily: System.Net.Sockets.AddressFamily.InterNetworkV6, IsIPv4MappedToIPv6: false } ip
            ? Convert.ToHexString(ip.GetAddressBytes(), 0, 8)
            : context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        public Uri GetSiteUrl()
        {
            var siteUrl = new Uri($"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}/");

            // Any client can write the Host header, so it only becomes a link when TrustedOrigins vouches for it
            if (context.RequestServices.GetRequiredService<LandingServerSettings>().IsTrustedOrigin(siteUrl) is false)
            {
                LogUntrustedOrigin(context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(HttpContextExtensions)), siteUrl.Authority);
                throw new BadHttpRequestException($"Untrusted host {siteUrl.Authority}", StatusCodes.Status421MisdirectedRequest);
            }

            return siteUrl;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "TrustedOrigins doesn't list {Host}, so a request to it was refused. Add it if it is this site's own address")]
    internal static partial void LogUntrustedOrigin(ILogger logger, string host);
}
