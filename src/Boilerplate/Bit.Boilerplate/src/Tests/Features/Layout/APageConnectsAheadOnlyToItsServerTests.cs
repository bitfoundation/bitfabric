//+:cnd:noEmit
namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// A page's head asks the browser to connect ahead only to servers that page needs: the app's own, and on sign-up
/// reCAPTCHA's.
/// </summary>
[TestClass]
public partial class APageConnectsAheadOnlyToItsServerTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task APage_Should_ConnectAheadOnlyToTheServersItNeeds()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true").Start(TestContext.CancellationToken);

        using var visitor = new HttpClient { BaseAddress = server.WebAppAddress };

        Assert.AreEqual(server.WebAppAddress.Host, await HostsOf(PageUrls.Home));
        //#if (captcha == "reCaptcha")
        Assert.AreEqual($"{server.WebAppAddress.Host}, www.google.com, www.gstatic.com", await HostsOf(PageUrls.SignUp));
        //#endif

        async Task<string> HostsOf(string pageUrl)
        {
            var html = await visitor.GetStringAsync(pageUrl, TestContext.CancellationToken);

            return string.Join(", ", ConnectsAhead().Matches(html).Select(link => new Uri(server.WebAppAddress, link.Groups["href"].Value).Host).Distinct());
        }
    }

    [GeneratedRegex("""<link[^>]*rel="(?:preconnect|dns-prefetch)"[^>]*href="(?<href>[^"]+)"|<link[^>]*href="(?<href>[^"]+)"[^>]*rel="(?:preconnect|dns-prefetch)""", RegexOptions.IgnoreCase)]
    private static partial Regex ConnectsAhead();
}
