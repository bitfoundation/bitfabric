//+:cnd:noEmit
using System.Text.RegularExpressions;
using Boilerplate.Server.Api;

namespace Microsoft.AspNetCore.Http;

public static partial class HttpRequestExtensions
{
    [GeneratedRegex(@"^(/[A-Za-z0-9._~\-]+)*/?$")]
    private static partial Regex PathBaseRegex();

    extension(HttpRequest request)
    {
        public bool IsFromCDN()
        {
            return request.Headers.ContainsKey("CDN-Loop");
        }

        public Uri GetWebAppUrl()
        {
            // Not the scoped ServerApiSettings: resolving that asks TenantProvider for the tenant, which asks this method.
            var settings = request.HttpContext.RequestServices.GetRequiredService<IOptions<ServerApiSettings>>().Value;

            var serverUrl = request.GetBaseUrl();

            var candidate = request.Query["origin"].Union(request.Headers["X-Origin"])
                                                   .FirstOrDefault(o => string.IsNullOrWhiteSpace(o) is false);

            if (candidate is null)
            {
                // Nothing said where the web app is. Configuration knows when the api stands alone; otherwise the two
                // share a host, and this server is it, as long as TrustedOrigins vouches for the Host the client wrote.
                if (Uri.TryCreate(settings.WebAppUrl, UriKind.Absolute, out var configuredWebAppUrl))
                    return configuredWebAppUrl;

                if (settings.IsTrustedOrigin(serverUrl))
                    return serverUrl;

                //#if (multitenant == true)
                // Such as an AI agent's, which connects there with the domain alone.
                if (request.HttpContext.RequestServices.GetRequiredService<TenantProvider>().IsVerifiedDomain(serverUrl))
                    return serverUrl;
                //#endif

                throw new BadRequestException($"Untrusted host {serverUrl}");
            }

            if (Uri.TryCreate(candidate, UriKind.Absolute, out var origin) is false)
                throw new BadRequestException($"Invalid origin {candidate}");

            // Scheme, host, port and at most a path base: anything more ends up in emails, links and the chatbot's prompt,
            // where Uri.ToString() unescapes %22 and %20 back into quotes and spaces.
            if (origin.UserInfo.Length > 0 || origin.Query.Length > 0 || origin.Fragment.Length > 0 || PathBaseRegex().IsMatch(origin.AbsolutePath) is false)
                throw new BadRequestException($"Invalid origin {origin}");

            if ((origin == serverUrl && IsUnderWebAppUrl(serverUrl, settings.WebAppUrl)) || settings.IsTrustedOrigin(origin))
                return origin;

            //#if (multitenant == true)
            if (request.HttpContext.RequestServices.GetRequiredService<TenantProvider>().IsVerifiedDomain(origin))
                return origin;
            //#endif

            throw new BadRequestException($"Invalid origin {origin}");
        }

        /// <summary>The platform a shipped client sends in X-App-Platform (See RequestHeadersDelegatingHandler); null when it's missing or none.</summary>
        public AppPlatformType? GetAppPlatform()
        {
            // TryParse also accepts numeric strings, e.g. "999", which are not real platforms.
            return Enum.TryParse<AppPlatformType>(request.Headers["X-App-Platform"].FirstOrDefault(), ignoreCase: true, out var platform)
                && Enum.IsDefined(platform) ? platform : null;
        }

        /// <summary>
        /// The device a session and an activity log row show, so the two name it alike: "Chrome on Windows" from a
        /// browser's User-Agent, and "App on Google Android 16" from an app on a device, whose User-Agent is the device
        /// as the app describes it (See RequestHeadersDelegatingHandler).
        /// </summary>
        public string? GetDeviceInfo()
        {
            var userAgent = request.Headers.UserAgent.ToString().Trim();

            if (userAgent.Length is 0)
                return request.GetKnownDevice();

            return request.GetAppPlatform() is null or AppPlatformType.Web
                ? request.GetKnownDevice() ?? Shorten(userAgent)
                : Shorten($"App on {userAgent}");
        }

        /// <summary>
        /// <see cref="GetDeviceInfo"/> without a word the caller wrote, for a message to somebody else: the app's platform,
        /// or a browser and a system it recognises. Null for any other.
        /// </summary>
        public string? GetKnownDevice()
        {
            if (request.GetAppPlatform() is { } platform && platform is not AppPlatformType.Web)
                return $"{platform switch { AppPlatformType.Ios => "iOS", AppPlatformType.MacOS => "macOS", _ => platform.ToString() }} app";

            var userAgent = request.Headers.UserAgent.ToString();

            string? browser = userAgent switch
            {
                _ when userAgent.Contains("Edg/", StringComparison.Ordinal) => "Edge",
                _ when userAgent.Contains("OPR/", StringComparison.Ordinal) => "Opera",
                _ when userAgent.Contains("Firefox/", StringComparison.Ordinal) || userAgent.Contains("FxiOS/", StringComparison.Ordinal) => "Firefox",
                _ when userAgent.Contains("Chrome/", StringComparison.Ordinal) || userAgent.Contains("CriOS/", StringComparison.Ordinal) => "Chrome",
                _ when userAgent.Contains("Safari/", StringComparison.Ordinal) => "Safari",
                _ => null
            };

            string? system = userAgent switch
            {
                _ when userAgent.Contains("iPhone", StringComparison.Ordinal) => "iPhone",
                _ when userAgent.Contains("iPad", StringComparison.Ordinal) => "iPad",
                _ when userAgent.Contains("Android", StringComparison.Ordinal) => "Android",
                _ when userAgent.Contains("Windows", StringComparison.Ordinal) => "Windows",
                _ when userAgent.Contains("CrOS", StringComparison.Ordinal) => "ChromeOS",
                _ when userAgent.Contains("Mac OS X", StringComparison.Ordinal) => "macOS",
                _ when userAgent.Contains("Linux", StringComparison.Ordinal) => "Linux",
                _ => null
            };

            return (browser, system) switch
            {
                (not null, not null) => $"{browser} on {system}",
                (not null, null) => browser,
                _ => system
            };
        }
        //#if (cloudflare == true)

        /// <summary>
        /// The country and the city Cloudflare says the caller is in, or the one of them it knows; null without either.
        /// https://developers.cloudflare.com/rules/transform/managed-transforms/reference/#add-visitor-location-headers
        /// </summary>
        public string? GetVisitorLocation()
        {
            var location = string.Join(", ", new[] { request.Headers["cf-ipcountry"].ToString(), request.Headers["cf-ipcity"].ToString() }.Where(part => part.Length > 0));

            return location.Length is 0 ? null : location;
        }
        //#endif
    }

    // With WebAppUrl https://app.example.com: https://app.example.com and https://t1.app.example.com are true, while
    // http://app.example.com, https://app.example.com:8443, https://myapp.example.com and https://app.example.com.evil.com are false.
    // With no WebAppUrl every url is false, leaving it to TrustedOrigins.
    private static bool IsUnderWebAppUrl(Uri url, string? webAppUrl)
    {
        if (Uri.TryCreate(webAppUrl, UriKind.Absolute, out var configuredWebAppUrl) is false)
            return false;

        return string.Equals(url.Scheme, configuredWebAppUrl.Scheme, StringComparison.OrdinalIgnoreCase)
            && url.Port == configuredWebAppUrl.Port
            && (string.Equals(url.Host, configuredWebAppUrl.Host, StringComparison.OrdinalIgnoreCase)
                || url.Host.EndsWith($".{configuredWebAppUrl.Host}", StringComparison.OrdinalIgnoreCase));
    }

    private static string Shorten(string text) => text.Length > 128 ? text[..128] : text;
}
