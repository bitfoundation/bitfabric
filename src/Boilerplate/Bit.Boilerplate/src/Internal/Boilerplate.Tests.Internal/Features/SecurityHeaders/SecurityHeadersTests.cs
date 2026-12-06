using System.Text.RegularExpressions;

namespace Boilerplate.Tests.Internal.Features.SecurityHeaders;

/// <summary>
/// The security baseline as the static hosts answer it (Server.Web's and Server.Api's are src/Tests'
/// SecurityHeadersOnEveryResponse). Three places write it and must agree: Server.Shared's
/// UseSecurityHeaders (Server.Web and Server.Api), Client.Web's wwwroot/staticwebapp.config.json (Azure Static Web Apps)
/// and wwwroot/_headers (Cloudflare Pages) - the static hosts never run the middleware, so they repeat every header.
/// </summary>
[TestClass, TestCategory(TestCategories.Api), Retry(2)]
public partial class SecurityHeadersTests
{
    /// <summary>What every response must carry, verbatim. Strict-Transport-Security is checked apart: Cloudflare raises it.</summary>
    private static readonly Dictionary<string, string> baseline = new(StringComparer.OrdinalIgnoreCase)
    {
        ["X-Content-Type-Options"] = "nosniff",
        ["X-Frame-Options"] = "SAMEORIGIN",
        ["Referrer-Policy"] = "strict-origin-when-cross-origin",
        ["Permissions-Policy"] = "geolocation=(), camera=(), microphone=(self), payment=(), usb=(), display-capture=()",
        ["Cross-Origin-Resource-Policy"] = "cross-origin",
        ["Content-Security-Policy"] = "object-src 'none'; frame-ancestors 'self'; form-action 'self'; worker-src 'self'; base-uri 'self'; upgrade-insecure-requests;",
    };

    /// <summary>30 days: what the three sources write. Cloudflare may only make it longer.</summary>
    private const int minHstsMaxAge = 2592000;

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow(DeployedApps.AdminPanelWasmStandalone, "", false, DisplayName = "AdminPanelWasmStandalone index.html (Static Web App)")]
    [DataRow(DeployedApps.TodoAot, "_framework/blazor.webassembly.js", false, DisplayName = "TodoAot framework script (Static Web App)")]
    [DataRow(DeployedApps.TodoOffline, "offline-todo", false, DisplayName = "TodoOffline navigation fallback (Static Web App)")]
    public async Task Response_Should_CarryTheSecurityBaseline(string host, string path, bool appWidePolicy)
    {
        using var response = await Send(HttpMethod.Get, new Uri(new Uri(host), path));

        AssertBaseline(response, appWidePolicy);
    }

    [TestMethod]
    [DataRow(DeployedApps.Sales, DisplayName = "Sales (Cloudflare)")]
    [DataRow(DeployedApps.AdminPanelApi, DisplayName = "AdminPanelApi (Cloudflare)")]
    [DataRow(DeployedApps.AdminPanelWasmStandalone, DisplayName = "AdminPanelWasmStandalone (Static Web App)")]
    public async Task PlainHttp_Should_BeRedirectedToHttps(string host)
    {
        var httpUri = new UriBuilder(host) { Scheme = Uri.UriSchemeHttp, Port = -1 }.Uri;

        using var response = await Send(HttpMethod.Get, httpUri);

        Assert.IsTrue(response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.PermanentRedirect or HttpStatusCode.Redirect or HttpStatusCode.TemporaryRedirect,
            $"{httpUri} answered {response.StatusCode}.");
        Assert.AreEqual(Uri.UriSchemeHttps, response.Headers.Location!.Scheme, $"{httpUri} redirected to {response.Headers.Location}.");
    }

    /// <summary>
    /// staticwebapp.config.json and _headers both declare application/json for this extensionless file, and Server.Web
    /// serves it so (See Program.Middlewares' .well-known branch). Apple's validators expect JSON.
    /// </summary>
    [TestMethod]
    [DataRow(DeployedApps.AdminPanelWasmStandalone, DisplayName = "AdminPanelWasmStandalone (Static Web App)")]
    public async Task AppleAppSiteAssociation_Should_BeServedAsJson(string host)
    {
        using var response = await Send(HttpMethod.Get, new Uri(new Uri(host), ".well-known/apple-app-site-association"));

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.IsNotNull(response.Content.Headers.ContentType, $"{host} serves apple-app-site-association with no Content-Type.");
        Assert.AreEqual("application/json", response.Content.Headers.ContentType.MediaType,
            $"{host} serves apple-app-site-association as {response.Content.Headers.ContentType}.");
    }

    /// <param name="appWidePolicy">
    /// A page App.razor renders carries the app-wide policy instead of the small one. Every other row keeps the exact
    /// comparison, so a policy such as <c>default-src *</c> showing up there still fails.
    /// </param>
    private void AssertBaseline(HttpResponseMessage response, bool appWidePolicy = false)
    {
        var uri = response.RequestMessage!.RequestUri;

        foreach (var (name, expected) in baseline)
        {
            if (name is "Content-Security-Policy")
            {
                var policy = CspPolicies(response).Single();
                if (appWidePolicy)
                {
                    Assert.Contains("default-src", policy, $"{name} on {uri} ({(int)response.StatusCode}) is not the app-wide policy.");
                }
                else
                {
                    Assert.AreEqual(expected, policy, $"{name} on {uri} ({(int)response.StatusCode}).");
                }
                continue;
            }

            Assert.AreEqual(expected, HeaderOf(response, name), $"{name} on {uri} ({(int)response.StatusCode}).");
        }

        var hsts = HeaderOf(response, "Strict-Transport-Security");
        Assert.IsNotNull(hsts, $"Strict-Transport-Security is missing on {uri}.");
        var maxAge = int.Parse(HstsMaxAge().Match(hsts).Groups["seconds"].Value);
        Assert.IsGreaterThanOrEqualTo(minHstsMaxAge, maxAge, $"Strict-Transport-Security on {uri}: {hsts}");

        // Nothing that names the stack behind the proxy, and nothing obsolete.
        foreach (var name in (string[])["X-Powered-By", "X-AspNet-Version", "X-AspNetMvc-Version"])
        {
            Assert.IsNull(HeaderOf(response, name), $"{name} on {uri}: {HeaderOf(response, name)}");
        }
        Assert.IsTrue(HeaderOf(response, "X-XSS-Protection") is null or "0", $"X-XSS-Protection on {uri}: {HeaderOf(response, "X-XSS-Protection")}");
        Assert.IsFalse(HeaderOf(response, "Server") is string server && (server.Contains("Kestrel", StringComparison.OrdinalIgnoreCase) || server.Contains("IIS", StringComparison.OrdinalIgnoreCase)),
            $"Server on {uri}: {HeaderOf(response, "Server")}");
    }

    private static string[] CspPolicies(HttpResponseMessage response) =>
        HeaderOf(response, "Content-Security-Policy")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    private static string? HeaderOf(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out var values) || response.Content.Headers.TryGetValues(name, out values))
            return string.Join(", ", values);

        return null;
    }

    private Task<HttpResponseMessage> Send(HttpMethod method, Uri uri) => Send(new HttpRequestMessage(method, uri));

    /// <summary>Redirects are not followed: a redirect is a response of its own, and has to carry the baseline too.</summary>
    private async Task<HttpResponseMessage> Send(HttpRequestMessage request)
    {
        using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(2) };

        return await httpClient.SendAsync(request, TestContext.CancellationToken);
    }

    [GeneratedRegex("""<meta http-equiv="Content-Security-Policy" content="(?<content>[^"]*)""")]
    private static partial Regex CspMetaTag();

    [GeneratedRegex(@"max-age=(?<seconds>\d+)")]
    private static partial Regex HstsMaxAge();
}
