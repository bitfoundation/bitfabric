namespace Bit.Fabric.Tests.Features.Growth;

/// <summary>
/// Each session of the app is counted once, by where it runs (bitfabric-internal/specs/growth.md, Business metrics): the
/// pre-rendered page counts none, a soft restart rebuilds the app's components without a new session, and a reload is one.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2), DoNotParallelize]
public class AppSessionsAreCountedTests : AppPageTest
{
    [TestMethod]
    public async Task AppSessionsAreCounted()
    {
        using var recorder = new MetricRecorder("app.sessions");

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString());
        await Page.WaitForBlazorInteractive();
        Assert.IsTrue(await Page.IsBlazorInteractive(), "The page's circuit started.");

        Assert.AreEqual(1, recorder.Count("app.sessions"), "The circuit is one session, and the pre-rendered page none.");
        Assert.AreEqual(1, recorder.Count("app.sessions", ("app.session.render_mode", "server")));

        var main = await Page.Locator("main .main-container").First.ElementHandleAsync();
        await Page.EvaluateAsync($"() => window.postMessage({{ key: 'PUBLISH_MESSAGE', message: '{ClientAppMessages.SOFT_RESTART}' }})");
        await Page.WaitForFunctionAsync("main => main.isConnected === false", main);

        Assert.AreEqual(1, recorder.Count("app.sessions"), "A soft restart keeps the session.");

        await Page.ReloadAsync();
        await Page.WaitForBlazorInteractive();

        Assert.AreEqual(2, recorder.Count("app.sessions"), "A reload starts another circuit.");
    }
}
