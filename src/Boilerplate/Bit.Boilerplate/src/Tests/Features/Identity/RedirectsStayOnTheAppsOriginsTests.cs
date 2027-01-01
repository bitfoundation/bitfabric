using Boilerplate.Server.Shared;
using Boilerplate.Server.Api.Features.Identity.OAuth.Services;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The app sends a browser on to addresses that arrive from outside: the <c>return-url</c> of a sign-in link, the redirect
/// uri an OAuth client asks for, the origin a request names. These three checks decide which of them are safe, with no
/// server, so a change that opens one of them to another site turns red in seconds.
/// </summary>
[TestClass]
public class RedirectsStayOnTheAppsOriginsTests
{
    [TestMethod, TestCategory("FastTest")]
    public void RedirectsStayOnTheAppsOrigins()
    {
        // Every return-url goes through IsAppRelativeUrl before the app navigates to it. The ones the app builds itself,
        // the rootless ones included, must pass, or every sign-in started from a page lands on the home page...
        string[] returnUrlsTheAppBuilds = ["/", "/products/1", "/confirm?email=a%40b.c&emailToken=123456", "products/1", "sign-in", "/terms#privacy"];

        foreach (var url in returnUrlsTheAppBuilds)
        {
            Assert.IsTrue(Uri.IsAppRelativeUrl(url, requireLeadingSlash: false), $"'{url}' is a return-url the app builds itself.");
        }

        // ...while anything a browser resolves to another site is refused, or the sign-in page becomes an open redirect.
        // "//" and "/\" are well-formed relative urls, so a plain relative-url check lets them through.
        string[] returnUrlsThatLeaveTheApp = ["//evil.example", "//evil.example#privacy", "///evil.example", "/\\evil.example", "\\\\evil.example", "https://evil.example", "javascript:alert(1)", ""];

        foreach (var url in returnUrlsThatLeaveTheApp)
        {
            Assert.IsFalse(Uri.IsAppRelativeUrl(url, requireLeadingSlash: false), $"'{url}' leaves the app.");
        }

        // An OAuth client's redirect uri gets the authorization code. A scheme the browser runs would run script in the
        // app's origin from the consent page, and plain http off this machine would send the code in the clear...
        string[] redirectUrisThatAreRefused = ["javascript:alert(document.domain)//", "data:text/html,<script>alert(1)</script>", "file:///etc/passwd", "http://attacker.example/collect", "https://client.example/callback#fragment"];

        foreach (var redirectUri in redirectUrisThatAreRefused)
        {
            Assert.IsFalse(OAuthService.IsAcceptableRedirectUri(redirectUri), $"'{redirectUri}' must not receive a code.");
        }

        // ...while the clients people use keep working: a web app over https, a desktop app on a loopback port, VS Code.
        string[] redirectUrisThatAreAccepted = ["https://client.example/callback", "http://127.0.0.1:41999/callback", "http://localhost:41999/callback", "vscode://ms-vscode.folder/auth"];

        foreach (var redirectUri in redirectUrisThatAreAccepted)
        {
            Assert.IsTrue(OAuthService.IsAcceptableRedirectUri(redirectUri), $"'{redirectUri}' is a real client's.");
        }

        // TrustedOrigins decides which origins CORS, sign-in return targets and passkeys accept. A wildcard entry trusts
        // every tenant's subdomain and nothing that only looks like one.
        Assert.IsTrue(IsTrusted("https://tenant1.myapp.com", "https://*.myapp.com"));
        Assert.IsTrue(IsTrusted("https://a.b.myapp.com", "https://*.myapp.com"));
        Assert.IsFalse(IsTrusted("https://myapp.com", "https://*.myapp.com"), "The wildcard doesn't cover the apex.");
        Assert.IsFalse(IsTrusted("https://evil.myapp.com.attacker.com", "https://*.myapp.com"));
        Assert.IsFalse(IsTrusted("https://x-myapp.com", "https://*.myapp.com"));
        Assert.IsFalse(IsTrusted("https://tenant1.myapp.com:8443", "https://*.myapp.com"), "Another port is another origin.");
        Assert.IsFalse(IsTrusted("http://adminpanel.bitfabric.co", "https://adminpanel.bitfabric.co"), "Another scheme is another origin.");

        string[] twoEntries = ["https://adminpanel.bitfabric.co", "https://*.myapp.com"];
        Assert.IsTrue(IsTrusted("https://adminpanel.bitfabric.co", twoEntries), "Every entry counts, each on its own.");
        Assert.IsTrue(IsTrusted("https://tenant1.myapp.com", twoEntries), "Every entry counts, each on its own.");

        // With nothing configured, local development works and nothing else is trusted, a host that only ends with a
        // development domain or carries one in its path least of all.
        Assert.IsTrue(IsTrusted("http://localhost"));
        Assert.IsTrue(IsTrusted("http://127.0.0.1:8080"));
        Assert.IsTrue(IsTrusted("http://tenant1.dev.localhost:5030"), "A tenant's own address on this computer.");
        Assert.IsTrue(IsTrusted("http://10.0.2.2:5030"), "How the Android emulator reaches this computer.");
        string[] originsTrustedByNoOne = ["https://evil.com", "https://evildevtunnels.ms", "https://attacker-github.dev", "https://evil.com/.devtunnels.ms", "https://localhost.evil.com", "http://127.0.0.1.evil.com", "http://tenant1.dev.localhost.evil.com"];

        foreach (var origin in originsTrustedByNoOne)
        {
            Assert.IsFalse(IsTrusted(origin), $"'{origin}' must not be trusted.");
        }

        // A deployment accepts the tokens it issued itself without any entry, or it refuses every one of them.
        var request = new DefaultHttpContext().Request;
        (request.Scheme, request.Host) = ("https", new HostString("myapp.example"));
        var nothingConfigured = new ServerSharedSettings { TrustedOrigins = [] };
        Assert.IsTrue(nothingConfigured.IsTrustedIssuer("https://myapp.example", request));
        Assert.IsFalse(nothingConfigured.IsTrustedIssuer("https://other.example", request));

        // The entries become the hosts the forwarded headers are accepted from, so each must reduce to its host.
        Assert.AreEqual("*.myapp.com", ServerSharedSettings.GetTrustedOriginHost("https://*.myapp.com"));
        Assert.AreEqual("real.myapp.com", ServerSharedSettings.GetTrustedOriginHost("https://real.myapp.com:5000/some/path"));
    }

    private static bool IsTrusted(string origin, params string[] trustedOrigins)
    {
        return new ServerSharedSettings { TrustedOrigins = trustedOrigins }.IsTrustedOrigin(new Uri(origin));
    }
}
