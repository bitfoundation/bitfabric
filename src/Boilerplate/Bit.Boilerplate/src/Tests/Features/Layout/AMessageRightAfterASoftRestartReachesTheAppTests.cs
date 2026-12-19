namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// A soft restart rebuilds every component but AppJsBridge, which Routes renders outside the key it changes, so a message
/// JavaScript publishes right after one still reaches the app: here a NAVIGATE_TO posted in the same task as the restart.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class AMessageRightAfterASoftRestartReachesTheAppTests : AppPageTest
{
    [TestMethod]
    [DataRow(nameof(BlazorWebAppMode.BlazorServer))]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly))]
    public async Task AMessageRightAfterASoftRestartReachesTheApp(string blazorMode)
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = blazorMode).Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());
        await Page.WaitForBlazorInteractive();
        await Page.WaitForFunctionAsync("() => !!window.App?.jsBridgeObj");

        await Page.EvaluateAsync($$"""
            () => {
                const publish = (message, payload) => window.postMessage({ key: 'PUBLISH_MESSAGE', message, payload }, window.location.origin);
                publish('{{ClientAppMessages.SOFT_RESTART}}');
                publish('{{ClientAppMessages.NAVIGATE_TO}}', '{{PageUrls.PrivacyPolicy}}');
            }
            """);

        await Expect(Page).ToHaveURLAsync(new Regex($"{Regex.Escape(PageUrls.PrivacyPolicy)}$"));
    }
}
