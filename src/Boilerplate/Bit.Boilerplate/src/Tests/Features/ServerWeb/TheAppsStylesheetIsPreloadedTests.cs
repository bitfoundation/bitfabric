namespace Boilerplate.Tests.Features.ServerWeb;

[TestClass]
public partial class TheAppsStylesheetIsPreloadedTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Server.Web's own stylesheet only imports the components' one. The page preloads that file at the very address the
    /// import names: at another one, it would be fetched twice and the page drawn no sooner.
    /// </summary>
    [TestMethod]
    public async Task ThePage_Should_PreloadTheStylesheetItsOwnOneImports()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        using var httpClient = new HttpClient { BaseAddress = server.WebAppAddress };

        var styles = await httpClient.GetStringAsync("Boilerplate.Server.Web.styles.css", TestContext.CancellationToken);
        var page = await httpClient.GetStringAsync("/", TestContext.CancellationToken);

        Assert.AreSequenceEqual(ImportRegex().Matches(styles).Select(match => match.Groups[1].Value).ToArray(),
            PreloadRegex().Matches(page).Select(match => match.Groups[1].Value).ToArray());
    }

    [GeneratedRegex("""@import ['"]([^'"]+)['"]""")]
    private static partial Regex ImportRegex();

    [GeneratedRegex("""<link rel="preload" as="style" href="([^"]+)[^>]*>""")]
    private static partial Regex PreloadRegex();
}
