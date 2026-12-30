namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// The home page asks the browser to connect ahead only to the app's own server, so no visitor's browser contacts another one.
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

        Assert.AreEqual(server.ApiAppAddress.Host, await HostsOf(PageUrls.Home));

        async Task<string> HostsOf(string pageUrl)
        {
            var html = await visitor.GetStringAsync(pageUrl, TestContext.CancellationToken);

            return string.Join(", ", ConnectsAhead().Matches(html).Select(link => new Uri(server.WebAppAddress, link.Groups["href"].Value).Host).Distinct());
        }
    }

    [GeneratedRegex("""<link[^>]*rel="(?:preconnect|dns-prefetch)"[^>]*href="(?<href>[^"]+)"|<link[^>]*href="(?<href>[^"]+)"[^>]*rel="(?:preconnect|dns-prefetch)""", RegexOptions.IgnoreCase)]
    private static partial Regex ConnectsAhead();
}
