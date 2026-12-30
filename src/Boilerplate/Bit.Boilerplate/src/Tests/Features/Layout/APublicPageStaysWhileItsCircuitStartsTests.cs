//+:cnd:noEmit
namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// A circuit reads the sign-in state from the browser's storage, so the state isn't known yet when the circuit first
/// renders. A page that asks for no sign-in renders without waiting for it, and the menu shows its signed-out items, so
/// what the server prerendered stays on screen while the circuit starts.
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

        // The menu's items: the nav panel's links, or with the Sales module the top bar's sections.
        var menuItems = ".nav-panel a:not(.footer-stack a)";
        //#if (module == "Sales")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        menuItems = ".top-bar .section";
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif

        // From the moment the prerendered page is parsed: the least text the page's article holds, and the fewest of the menu's items.
        await Page.AddInitScriptAsync($$"""
            addEventListener('DOMContentLoaded', () => {
                const text = () => document.querySelector('article')?.innerText.length ?? 0;
                const items = () => document.querySelectorAll('{{menuItems}}').length;
                window.prerendered = { text: text(), items: items() };
                window.least = { ...window.prerendered };
                new MutationObserver(() => window.least = { text: Math.min(window.least.text, text()), items: Math.min(window.least.items, items()) })
                    .observe(document.body, { childList: true, subtree: true, characterData: true });
            });
            """);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());
        await Page.WaitForBlazorInteractive();
        // The page as the circuit renders it, after any render that came before it.
        await Page.WaitForFunctionAsync("() => document.querySelector('article')?.innerText.length >= window.prerendered.text / 2");

        var prerenderedText = await Page.EvaluateAsync<int>("window.prerendered.text");
        var prerenderedItems = await Page.EvaluateAsync<int>("window.prerendered.items");
        Assert.IsGreaterThan(500, prerenderedText, "The server prerendered the page.");
        Assert.IsGreaterThan(0, prerenderedItems, "The server prerendered the menu's items.");

        Assert.IsGreaterThan(prerenderedText / 2, await Page.EvaluateAsync<int>("window.least.text"), "The page stayed on screen while its circuit started.");
        Assert.AreEqual(prerenderedItems, await Page.EvaluateAsync<int>("window.least.items"), "The menu kept its items while the circuit started.");
    }
}
