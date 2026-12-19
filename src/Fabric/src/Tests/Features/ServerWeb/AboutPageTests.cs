using Bit.Fabric.Client.Core.Components;

namespace Bit.Fabric.Tests.Features.ServerWeb;

[TestClass]
public class AboutPageTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>The app's /about shows its version, as the installed apps show it, which a user reporting a problem is asked for.</summary>
    [TestMethod]
    public async Task TheAboutPage_Should_ShowTheAppsVersion()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true")
            .Start(TestContext.CancellationToken);

        using var client = new HttpClient { BaseAddress = server.WebAppAddress };
        var html = await client.GetStringAsync($"/en-US{PageUrls.About}", TestContext.CancellationToken);
        var text = WebUtility.HtmlDecode(Regex.Replace(html, "<script\\b.*?</script>", string.Empty, RegexOptions.Singleline));

        Assert.Contains($"Version {typeof(AppComponentBase).Assembly.GetName().Version!.ToString(3)}", text, "The page shows the app's version.");
    }
}
