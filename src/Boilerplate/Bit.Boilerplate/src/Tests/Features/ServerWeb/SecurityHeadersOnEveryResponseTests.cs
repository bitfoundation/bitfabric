using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Builder;

namespace Boilerplate.Tests.Features.ServerWeb;

// DoNotParallelize: its server runs as Production, and the environment is one for the whole process.
[TestClass, TestCategory("UITest"), Retry(2), DoNotParallelize]
public class SecurityHeadersOnEveryResponseTests : AppPageTest
{
    private const string OwnPolicyPath = "/test-endpoint-with-its-own-policy";

    private const string OwnPolicy = "default-src 'self';";

    /// <summary>
    /// Every response a deployment sends - a page, the OAuth consent page that must not be framed, a redirect, the sitemap,
    /// the api's document and reference, a 404 and an error answered through the exception handler - carries the security
    /// headers and names no server stack. A page carries the app-wide policy as a header, which lets the app reach its own
    /// api and the microphone the chat dictates with, and the app boots under it with no violation. An endpoint that writes
    /// a policy of its own keeps it. The headers are only sent outside Development, so the server runs as Production.
    /// </summary>
    [TestMethod]
    public async Task SecurityHeadersOnEveryResponse()
    {
        await using var server = new AppTestServer(Context) { EnvironmentName = Environments.Production };
        await server.Build(
            configureTestServices: services => services.FakeExternalStatistics(),
            configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true",
            configureTestEndpoints: endpoints => endpoints.MapGet(OwnPolicyPath, (HttpContext context) =>
            {
                context.Response.Headers.ContentSecurityPolicy = OwnPolicy;
                return "ok";
            }).AllowAnonymous()).Start(TestContext.CancellationToken);

        using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

        foreach (var (url, isPage) in new (Uri, bool)[]
        {
            (new(server.WebAppAddress, Localized(PageUrls.Home)), true),
            (new(server.WebAppAddress, Localized(PageUrls.OAuthConsent)), true),
            (new(server.WebAppAddress, "/"), false),
            (new(server.WebAppAddress, "sitemap.xml"), false),
            (new(server.ApiAppAddress, "openapi/v1.json"), false),
            (new(server.ApiAppAddress, "scalar/v1"), false),
            (new(server.ApiAppAddress, "api/v1/route/that-does-not-exist"), false),
        })
        {
            using var response = await httpClient.GetAsync(url, TestContext.CancellationToken);

            AssertSecurityHeaders(response, isPage);
        }

        // UseExceptionHandler clears the response, and the headers written on the way in with it.
        using (var validationError = await httpClient.PostAsync(new Uri(server.ApiAppAddress, "api/v1/Identity/SignIn"), new StringContent("{}", System.Text.Encoding.UTF8, "application/json"), TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, validationError.StatusCode, "An empty sign-in isn't a validation error, so this step proves nothing.");
            AssertSecurityHeaders(validationError, isPage: false);
        }

        using (var ownPolicy = await httpClient.GetAsync(new Uri(server.WebAppAddress, OwnPolicyPath), TestContext.CancellationToken))
        {
            Assert.AreEqual(OwnPolicy, HeaderOf(ownPolicy, "Content-Security-Policy"), "An endpoint's own policy, a dashboard's or an api reference's, is replaced or added to, and it breaks.");
        }

        using (var page = await httpClient.GetAsync(new Uri(server.WebAppAddress, Localized(PageUrls.Home)), TestContext.CancellationToken))
        {
            var html = await page.Content.ReadAsStringAsync(TestContext.CancellationToken);
            Assert.DoesNotContain("http-equiv=\"Content-Security-Policy\"", html, "The policy is a meta tag, which turns the browser's preload scanner off.");

            var directives = (HeaderOf(page, "Content-Security-Policy") ?? "")
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(directive => directive.Split(' ', 2))
                .ToDictionary(directive => directive[0], directive => directive.Length > 1 ? directive[1] : "");

            foreach (var directive in new[] { "connect-src", "form-action" })
            {
                Assert.IsTrue(directives.TryGetValue(directive, out var sources) && (sources.Contains(server.ApiAppAddress.Authority, StringComparison.OrdinalIgnoreCase)
                    || (server.ApiAppAddress == server.WebAppAddress && sources.Contains("'self'", StringComparison.Ordinal))),
                    $"The app can't reach its own api: {directive} {sources}");
            }

            Assert.AreEqual("same-origin-allow-popups", HeaderOf(page, "Cross-Origin-Opener-Policy"), "Social sign-in, which comes back through window.opener, breaks.");
        }

        // A pre-rendered page runs on the server, and the about and diagnostic pages describe the device they run on: the
        // server's operating system must not reach the anonymous html.
        foreach (var page in new[] { PageUrls.About, PageUrls.Diagnostic })
        {
            using var response = await httpClient.GetAsync(new Uri(server.WebAppAddress, Localized(page)), TestContext.CancellationToken);

            Assert.DoesNotContain(RuntimeInformation.OSDescription, await response.Content.ReadAsStringAsync(TestContext.CancellationToken),
                $"{page} tells any visitor the server's operating system.");
        }

        // The app boots under its own policy: every script, font, socket and api call it makes is allowed.
        await Page.AddInitScriptAsync("""
            window.__cspViolations = [];
            document.addEventListener('securitypolicyviolation', e => e.disposition === 'enforce' && window.__cspViolations.push(`${e.effectiveDirective} blocked ${e.blockedURI} (${e.sourceFile}:${e.lineNumber})`));
            """);

        await Page.GotoAsync(server.WebAppAddress.ToString());
        await Page.WaitForBlazorInteractive();
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        Assert.IsTrue(await Page.IsBlazorInteractive(), "The app never started, so nothing it does was tried under its policy.");

        var violations = await Page.EvaluateAsync<string[]>("window.__cspViolations");
        Assert.IsEmpty(violations, string.Join(Environment.NewLine, violations));
    }

    private static void AssertSecurityHeaders(HttpResponseMessage response, bool isPage)
    {
        var url = response.RequestMessage!.RequestUri;

        Assert.AreEqual("nosniff", HeaderOf(response, "X-Content-Type-Options"), $"{url} ({(int)response.StatusCode})");
        Assert.IsNotNull(HeaderOf(response, "X-Frame-Options"), $"{url} ({(int)response.StatusCode}) can be framed by any site.");
        Assert.IsNotNull(HeaderOf(response, "Referrer-Policy"), $"{url} ({(int)response.StatusCode}) leaks its address to other sites.");
        Assert.Contains("microphone=(self)", HeaderOf(response, "Permissions-Policy") ?? "",
            $"{url} ({(int)response.StatusCode}) blocks the microphone, and dictation in the chat fails in Production with an error that blames the user.");

        var policy = HeaderOf(response, "Content-Security-Policy") ?? "";
        Assert.Contains("object-src 'none'", policy, $"{url} ({(int)response.StatusCode}) has no Content-Security-Policy.");
        Assert.Contains("frame-ancestors 'self'", policy, $"{url} ({(int)response.StatusCode}) can be framed by any site.");
        if (isPage)
        {
            Assert.Contains("default-src", policy, $"{url} ({(int)response.StatusCode}) doesn't carry the app-wide policy.");
        }

        foreach (var name in new[] { "X-Powered-By", "X-AspNet-Version", "X-AspNetMvc-Version" })
        {
            Assert.IsNull(HeaderOf(response, name), $"{url} names the stack behind it in {name}.");
        }

        // A bare name such as Kestrel says little, and the proxy in front of a deployment replaces it; a version tells an
        // attacker which known flaws to try first.
        var server = HeaderOf(response, "Server") ?? "";
        Assert.DoesNotContain<char>(char.IsDigit, server, $"{url} names the version of the stack behind it in Server: {server}");
    }

    private static string Localized(string page) => CultureInfoManager.InvariantGlobalization ? page : $"/{CultureInfoManager.DefaultCulture.Name}{page}";

    private static string? HeaderOf(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out var values) || response.Content.Headers.TryGetValues(name, out values))
            return string.Join(", ", values);

        return null;
    }
}
