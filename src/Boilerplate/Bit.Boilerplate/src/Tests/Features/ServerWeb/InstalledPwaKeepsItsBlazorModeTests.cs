namespace Boilerplate.Tests.Features.ServerWeb;

[TestClass]
public class InstalledPwaKeepsItsBlazorModeTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// <c>?no-prerender</c> means "skip pre-rendering", not "run in another Blazor mode". The service worker of every
    /// published deployment asks for the app shell with it, so an installed PWA of a Blazor Server deployment would
    /// otherwise switch to the WebAssembly runtime on every navigation.
    /// </summary>
    [TestMethod]
    public async Task InstalledPwaKeepsItsBlazorMode()
    {
        await using var server = new AppTestServer();
        await server.Build(
            configureTestServices: services => services.FakeExternalStatistics(),
            configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer))
            .Start(TestContext.CancellationToken);

        using var visitorHttpClient = new HttpClient { BaseAddress = server.WebAppAddress };

        var html = await visitorHttpClient.GetStringAsync("/?no-prerender=true", TestContext.CancellationToken);

        // Blazor writes its render mode into the <!--Blazor:{"type":"server"|"webassembly",...}--> boot markers.
        Assert.Contains("\"type\":\"server\"", html, "?no-prerender replaced the configured BlazorServer mode with WebAssembly.");
        Assert.DoesNotContain("\"type\":\"webassembly\"", html);
    }
}
