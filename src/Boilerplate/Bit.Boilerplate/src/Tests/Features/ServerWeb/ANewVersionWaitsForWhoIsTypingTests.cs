namespace Boilerplate.Tests.Features.ServerWeb;

[TestClass, TestCategory("UITest"), Retry(2)]
public class ANewVersionWaitsForWhoIsTypingTests : AppPageTest
{
    /// <summary>
    /// Coming back after two minutes takes a downloaded version, which reloads the page, but not while something typed is on
    /// it. It never lets a version that comes later reload the page while it is in use (See bswup.ts).
    /// </summary>
    [TestMethod]
    public async Task ANewVersionWaitsForWhoIsTyping()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignUp).ToString());
        await Page.WaitForBlazorInteractive();

        await Page.EvaluateAsync("""
            () => {
                window.asked = 0;
                BitBswup.skipWaiting = async () => { window.asked++; return false; };
                BitBswupProgress.config = configs => window.autoReload = configs.autoReload;
            }
            """);

        await ComeBackAfterThreeMinutes();
        Assert.AreEqual(1, await Asked(), "Nothing is typed, and a downloaded version isn't taken.");

        await Page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillAsync("mia@example.com");
        await ComeBackAfterThreeMinutes();
        Assert.AreEqual(1, await Asked(), "A new version reloads the page with what is typed on it.");

        await Page.GoToInApp(PageUrls.Terms);
        await ComeBackAfterThreeMinutes();
        Assert.AreEqual(2, await Asked(), "What was typed on another page still holds a new version back.");

        Assert.IsFalse(await Page.EvaluateAsync<bool>("() => window.autoReload === true"), "A version that comes later reloads the page while it is in use.");

        await Page.EvaluateAsync("() => App.tryUpdatePwa(true)");
        Assert.IsFalse(await Page.EvaluateAsync<bool>("() => window.autoReload"), "After Update found nothing newer, a version that comes later reloads the page while it is in use.");
    }

    /// <summary>A private window or a browser inside another app may have no service worker, and a reload is all it takes there.</summary>
    [TestMethod]
    public async Task WithoutAServiceWorker_ClearAppFilesAndUpdate_Should_ReloadThePage()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.AddInitScriptAsync("delete Navigator.prototype.serviceWorker");
        Page.Dialog += (_, dialog) => _ = dialog.AcceptAsync();

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        foreach (var action in (Func<Task>[])
        [
            async () =>
            {
                await Page.EvaluateAsync("() => App.showDevTools()");
                await Page.GetByRole(AriaRole.Button, new() { Name = "Clear app files" }).ClickAsync();
            },
            () => Page.EvaluateAsync("() => { App.tryUpdatePwa(true); }")
        ])
        {
            await Page.EvaluateAsync("() => window.isTheSamePage = true");
            await action();
            await Page.WaitForFunctionAsync("() => window.isTheSamePage === undefined");
            await Page.WaitForBlazorInteractive();
        }
    }

    private Task<int> Asked() => Page.EvaluateAsync<int>("() => window.asked");

    private Task ComeBackAfterThreeMinutes() => Page.EvaluateAsync("""
        async () => {
            const become = state => {
                Object.defineProperty(document, 'visibilityState', { configurable: true, value: state });
                document.dispatchEvent(new Event('visibilitychange'));
            };
            const now = Date.now;

            become('hidden');
            Date.now = () => now() + 3 * 60 * 1000;
            become('visible');
            Date.now = now;
            await new Promise(resolve => setTimeout(resolve));
        }
        """);
}
