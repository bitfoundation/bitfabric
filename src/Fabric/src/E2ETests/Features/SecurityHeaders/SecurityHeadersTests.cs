namespace Bit.Fabric.E2ETests.Features.SecurityHeaders;

/// <summary>
/// The security baseline (Server.Shared's UseSecurityHeaders, Bit.Fabric.Tests' SecurityHeadersOnEveryResponse) as it
/// reaches a visitor through Cloudflare and the tunnel, which may add to it but must not drop any of it: a page, a
/// static file, the api, and a refusal of the api.
/// </summary>
[TestClass, TestCategory(TestCategories.Api), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class SecurityHeadersTests
{
    private static readonly string[] baseline = ["X-Content-Type-Options", "X-Frame-Options", "Referrer-Policy", "Permissions-Policy", "Cross-Origin-Resource-Policy", "Content-Security-Policy"];

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("WebApp", "", false, DisplayName = "The site's address")]
    [DataRow("WebApp", "en-US/", true, DisplayName = "A page")]
    [DataRow("WebApp", "service-worker.js", false, DisplayName = "A static file")]
    [DataRow("Api", "health", false, DisplayName = "The api")]
    [DataRow("Api", "api/v1/User/GetCurrentUser", false, DisplayName = "A refusal of the api")]
    public async Task Response_Should_CarryTheSecurityBaseline(string host, string path, bool appWidePolicy)
    {
        var address = new Uri(host is "Api" ? TestSite.Api : TestSite.WebApp, path);

        using var response = await Send(address);

        foreach (var name in baseline)
        {
            Assert.IsNotNull(HeaderOf(response, name), $"{name} is missing on {address} ({(int)response.StatusCode}).");
        }

        if (appWidePolicy)
        {
            var policy = HeaderOf(response, "Content-Security-Policy")!;

            // A page App.razor renders carries ContentSecurityPolicy.razor's policy, which keeps the baseline's directives.
            foreach (var directive in (string[])["default-src", "object-src 'none'", "frame-ancestors 'self'", "base-uri 'self'"])
            {
                Assert.Contains(directive, policy, $"Content-Security-Policy on {address} ({(int)response.StatusCode}).");
            }
        }

        var robots = HeaderOf(response, "X-Robots-Tag");

        if (TestSite.IsProduction)
            Assert.DoesNotContain("nofollow", robots ?? "", $"X-Robots-Tag on {address} ({(int)response.StatusCode}).");
        else
            Assert.Contains("noindex", robots ?? "", $"X-Robots-Tag on {address} ({(int)response.StatusCode}).");

        var hsts = HeaderOf(response, "Strict-Transport-Security");
        Assert.IsNotNull(hsts, $"Strict-Transport-Security is missing on {address}.");
        Assert.IsGreaterThan(0, int.Parse(HstsMaxAge().Match(hsts).Groups["seconds"].Value, CultureInfo.InvariantCulture), $"Strict-Transport-Security on {address}: {hsts}");

        foreach (var name in (string[])["X-Powered-By", "X-AspNet-Version", "X-AspNetMvc-Version"])
        {
            Assert.IsNull(HeaderOf(response, name), $"{name} on {address}: {HeaderOf(response, name)}");
        }

        Assert.IsFalse(HeaderOf(response, "Server") is string server && server.Contains("Kestrel", StringComparison.OrdinalIgnoreCase), $"Server on {address}: {HeaderOf(response, "Server")}");
    }

    [TestMethod]
    [DataRow("WebApp")]
    [DataRow("Api")]
    public async Task PlainHttp_Should_BeRedirectedToHttps(string host)
    {
        var httpAddress = new UriBuilder(host is "Api" ? TestSite.Api : TestSite.WebApp) { Scheme = Uri.UriSchemeHttp, Port = -1 }.Uri;

        using var response = await Send(httpAddress);

        Assert.IsTrue(response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.PermanentRedirect or HttpStatusCode.Redirect or HttpStatusCode.TemporaryRedirect,
            $"{httpAddress} answered {response.StatusCode}.");
        Assert.AreEqual(Uri.UriSchemeHttps, response.Headers.Location!.Scheme, $"{httpAddress} redirected to {response.Headers.Location}.");
    }

    private static string? HeaderOf(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out var values) || response.Content.Headers.TryGetValues(name, out values))
            return string.Join(", ", values);

        return null;
    }

    /// <summary>Redirects are not followed: a redirect is a response of its own, and has to carry the baseline too.</summary>
    private async Task<HttpResponseMessage> Send(Uri address)
    {
        using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(2) };

        return await httpClient.GetAsync(address, TestContext.CancellationToken);
    }

    [GeneratedRegex(@"max-age=(?<seconds>\d+)")]
    private static partial Regex HstsMaxAge();
}
