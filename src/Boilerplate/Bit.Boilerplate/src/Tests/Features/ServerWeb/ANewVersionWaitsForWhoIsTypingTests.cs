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
