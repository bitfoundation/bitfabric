namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// What a page's head asks the browser to connect to ahead of time happens on every page, before a visitor has agreed to
/// anything, so another company's server isn't among it.
/// </summary>
[TestClass]
public partial class APageConnectsAheadOnlyToItsServerTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task APage_Should_ConnectAheadOnlyToItsServer()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        using var visitor = new HttpClient { BaseAddress = server.WebAppAddress };
        var html = await visitor.GetStringAsync(PageUrls.Home, TestContext.CancellationToken);

        var hosts = ConnectsAhead().Matches(html).Select(link => new Uri(server.WebAppAddress, link.Groups["href"].Value).Host).Distinct().ToArray();

        Assert.AreEqual(server.WebAppAddress.Host, string.Join(", ", hosts));
    }

    [GeneratedRegex("""<link[^>]*rel="(?:preconnect|dns-prefetch)"[^>]*href="(?<href>[^"]+)"|<link[^>]*href="(?<href>[^"]+)"[^>]*rel="(?:preconnect|dns-prefetch)""", RegexOptions.IgnoreCase)]
    private static partial Regex ConnectsAhead();
}
