namespace Bit.Fabric.E2ETests.Features.ServiceWorker;

/// <summary>
/// The PWA as the deployment serves it. It is there for installing, updating and push, not for working offline (See
/// service-worker.published.js' AlwaysPrerender), so what is checked is that its asset lists name only what the site serves.
/// </summary>
[TestClass, TestCategory(TestCategories.Web), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class WebServiceWorkerTests : AppTestBase
{
    /// <summary>
    /// bswup hands every lifecycle message to window.bitBswupHandler (bit-bswup.progress.js assigns it); this records
    /// each one on its way there, and survives a reload.
    /// </summary>
    private const string recordBswupMessages = """
        (() => {
            window.__bswupMessages = [];
            let handler;
            Object.defineProperty(window, 'bitBswupHandler', {
                configurable: true,
                set(value) { handler = value; },
                get() {
                    if (typeof handler !== 'function') return undefined;
                    return (message, data) => {
                        window.__bswupMessages.push({ message, url: data?.url, status: data?.status, reason: data?.reason });
                        return handler(message, data);
                    };
                }
            });
        })();
        """;

    protected override IAppOpener AppOpener => new WebAppOpener();

    /// <summary>
    /// The lists are downloaded by an install that finds the cache already filled, which is what every deployment's
    /// update is, so the worker is installed again over the cache the first visit filled. bswup's lax error tolerance
    /// keeps the app working through a listed asset that 404s, so only its ERROR messages show it.
    /// </summary>
    [TestMethod]
    public async Task ServiceWorkerInstall_Should_FetchEveryAssetItLists()
    {
        await Page.AddInitScriptAsync(recordBswupMessages);

        var page = await OpenApp();
        await WaitUntilInteractive(page);
        await WaitUntilTheWorkerHasCachedTheApp(page);

        await page.EvaluateAsync("() => navigator.serviceWorker.getRegistration().then(r => r?.unregister())");
        await page.ReloadAsync();

        await page.WaitForFunctionAsync("() => window.__bswupMessages.some(m => m.message === 'DOWNLOAD_FINISHED' || m.message === 'ERROR')",
            options: new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds, PollingInterval = 500 });

        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        var errors = await page.EvaluateAsync<string[]>("() => window.__bswupMessages.filter(m => m.message === 'ERROR').map(m => `${m.reason} ${m.status ?? ''} ${m.url ?? ''}`)");

        Assert.IsEmpty(errors, $"The service worker lists assets the site does not serve:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");
    }

    private static async Task WaitUntilTheWorkerHasCachedTheApp(IPage page)
    {
        await page.WaitForFunctionAsync("""
            () => {
                if (!navigator.serviceWorker.controller)
                    return false;
                window.__listedAssetFetch ??= fetch('/manifest.json').catch(() => { });
                return caches.keys().then(names => Promise.all(names.map(name => caches.open(name).then(cache => cache.keys()))))
                                    .then(buckets => buckets.some(entries => entries.length > 0));
            }
            """, options: new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds, PollingInterval = 500 });
    }
}
