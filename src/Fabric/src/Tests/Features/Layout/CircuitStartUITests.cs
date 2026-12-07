namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// A circuit reads the sign-in state from the browser's storage, so the state isn't known yet when the circuit first
/// renders. A page that asks for no sign-in renders without waiting for it, and the top bar shows its sections, so what
/// the server prerendered stays on screen while the circuit starts.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class CircuitStartUITests : AppPageTest
{
    [TestMethod]
    public async Task APublicPage_Should_KeepItsPrerenderedContent_WhileItsCircuitStarts()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        // From the moment the prerendered page is parsed: the least text its main area holds, and the fewest links in the top bar's sections.
        await Page.AddInitScriptAsync("""
            addEventListener('DOMContentLoaded', () => {
                const text = () => document.querySelector('main')?.innerText.length ?? 0;
                const sections = () => document.querySelectorAll('nav.sections a').length;
                window.prerendered = { text: text(), sections: sections() };
                window.least = { ...window.prerendered };
                new MutationObserver(() => window.least = { text: Math.min(window.least.text, text()), sections: Math.min(window.least.sections, sections()) })
                    .observe(document.body, { childList: true, subtree: true, characterData: true });
            });
            """);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Trust).ToString());
        await Page.WaitForBlazorInteractive();
        // The page as the circuit renders it, after any render that came before it.
        await Page.WaitForFunctionAsync("() => document.querySelector('main')?.innerText.length >= window.prerendered.text / 2");

        var prerenderedText = await Page.EvaluateAsync<int>("window.prerendered.text");
        var prerenderedSections = await Page.EvaluateAsync<int>("window.prerendered.sections");
        Assert.IsGreaterThan(1000, prerenderedText, "The server prerendered the page.");
        Assert.IsGreaterThan(0, prerenderedSections, "The server prerendered the top bar's sections.");

        Assert.IsGreaterThan(prerenderedText / 2, await Page.EvaluateAsync<int>("window.least.text"), "The page stayed on screen while its circuit started.");
        Assert.AreEqual(prerenderedSections, await Page.EvaluateAsync<int>("window.least.sections"), "The top bar kept its sections while the circuit started.");
    }
}
