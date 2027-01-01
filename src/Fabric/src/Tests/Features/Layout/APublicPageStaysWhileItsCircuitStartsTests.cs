namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// A circuit reads the sign-in state from the browser's storage, so the state isn't known yet when the circuit first
/// renders. A page that asks for no sign-in renders without waiting for it, and the top bar shows its signed-out items,
/// so what the server prerendered stays on screen while the circuit starts.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class APublicPageStaysWhileItsCircuitStartsTests : AppPageTest
{
    [TestMethod]
    public async Task APublicPageStaysWhileItsCircuitStarts()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        // From the moment the prerendered page is parsed: the least text the page holds, and the fewest of the links and buttons the top bar shows: the running app builds a menu's as it opens.
        await Page.AddInitScriptAsync("""
            addEventListener('DOMContentLoaded', () => {
                const text = () => document.querySelector('.about-this-app')?.innerText.length ?? 0;
                const items = () => document.querySelectorAll('header.top-bar :is(a, button):not(.section-callout *)').length;
                window.prerendered = { text: text(), items: items() };
                window.least = { ...window.prerendered };
                new MutationObserver(() => window.least = { text: Math.min(window.least.text, text()), items: Math.min(window.least.items, items()) })
                    .observe(document.body, { childList: true, subtree: true, characterData: true });
            });
            """);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString());
        await Page.WaitForBlazorInteractive();
        // The page as the circuit renders it, after any render that came before it.
        await Page.WaitForFunctionAsync("() => document.querySelector('.about-this-app')?.innerText.length >= window.prerendered.text / 2");

        var prerenderedText = await Page.EvaluateAsync<int>("window.prerendered.text");
        var prerenderedItems = await Page.EvaluateAsync<int>("window.prerendered.items");
        Assert.IsGreaterThan(100, prerenderedText, "The server prerendered the page.");
        Assert.IsGreaterThan(0, prerenderedItems, "The server prerendered the top bar's items.");

        Assert.IsGreaterThan(prerenderedText / 2, await Page.EvaluateAsync<int>("window.least.text"), "The page stayed on screen while its circuit started.");
        Assert.AreEqual(prerenderedItems, await Page.EvaluateAsync<int>("window.least.items"), "The top bar kept its items while the circuit started.");
    }
}
