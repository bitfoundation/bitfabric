namespace Boilerplate.Tests.Internal.Features.ServiceWorker;

/// <summary>
/// A page the service worker kept carries the ticket its circuit starts with, which the server reads only while the key
/// that protected it exists. Once that key is gone, as after a restart of a server that kept its keys only in memory, the
/// circuit can't start and the error card shows. A plain reload gets the kept page back, so under Blazor Auto its Reload
/// starts that page on WebAssembly, which needs no ticket, with the worker's cache left as it is.
/// </summary>
[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public class AKeptPageWhoseTicketCantBeReadTests : AppPageTest
{
    [TestMethod]
    public async Task Reload_Should_StartTheAppOnWebAssembly_WhenTheKeptPagesTicketCantBeRead()
    {
        await Page.GotoAsync(DeployedApps.AdminPanel);
        // The worker keeps the page as it answers a navigation, so the first one after it is installed.
        await Page.EvaluateAsync("async () => { await navigator.serviceWorker.ready; }");
        await Page.ReloadAsync();

        using (var kept = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken))
        {
            kept.CancelAfter(TimeSpan.FromMinutes(2));
            while (await Page.EvaluateAsync<bool>(KeptPageWithATicket) is false)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), kept.Token);
            }
        }

        Assert.IsGreaterThan(0, await Page.EvaluateAsync<int>(BreakTheKeptTickets), "The service worker kept no page with a circuit ticket, so this test proves nothing.");

        await Page.EvaluateAsync(StartOnTheServer);
        await Page.ReloadAsync();

        var errorCard = Page.Locator("#blazor-error-ui");
        await Expect(errorCard).ToBeVisibleAsync(new() { Timeout = (float)TimeSpan.FromMinutes(1).TotalMilliseconds });

        // Blazor Auto downloads the WebAssembly app meanwhile; the Reload starts the page on it once the browser has it.
        await Page.WaitForFunctionAsync("() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash'))", null, new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });
        await Page.RunAndWaitForNavigationAsync(() => errorCard.GetByRole(AriaRole.Button).ClickAsync(), new() { WaitUntil = WaitUntilState.Commit });

        var circuitStarted = false;
        Page.WebSocket += (_, webSocket) =>
        {
            if (webSocket.Url.Contains("/_blazor", StringComparison.Ordinal)) circuitStarted = true;
        };

        await Page.WaitForBlazorInteractive();
        Assert.IsTrue(await Page.IsBlazorInteractive(), "The page didn't start after the Reload.");
        await Expect(errorCard).ToBeHiddenAsync();
        Assert.IsFalse(circuitStarted, "The page started a circuit again rather than WebAssembly.");
    }

    /// <summary>bit Bswup keeps the app's page once its worker answers a navigation.</summary>
    private const string KeptPageWithATicket = """
        async () => {
            for (const name of await caches.keys()) {
                const cache = await caches.open(name);
                for (const request of await cache.keys()) {
                    const response = await cache.match(request);
                    if ((response.headers.get('content-type') || '').includes('text/html') && (await response.text()).includes('"descriptor":"')) return true;
                }
            }
            return false;
        }
        """;

    /// <summary>
    /// A protected payload starts with a 4-byte header and the 16-byte id of the key that protected it: a ticket that names
    /// a key no server has can't be read, as one whose key was lost.
    /// </summary>
    private const string BreakTheKeptTickets = """
        async () => {
            let rewritten = 0;
            for (const name of await caches.keys()) {
                const cache = await caches.open(name);
                for (const request of await cache.keys()) {
                    const response = await cache.match(request);
                    if ((response.headers.get('content-type') || '').includes('text/html') === false) continue;
                    const page = await response.text();
                    const broken = page.replace(/"descriptor":"([^"]+)"/g, (_, ticket) => {
                        const bytes = Uint8Array.from(atob(ticket.replaceAll('\\u002B', '+').replaceAll('\\/', '/')), c => c.charCodeAt(0));
                        bytes.fill(0, 4, 20);
                        return `"descriptor":"${btoa(String.fromCharCode(...bytes)).replaceAll('+', '\\u002B')}"`;
                    });
                    if (broken === page) continue;
                    const headers = new Headers(response.headers);
                    headers.delete('content-length');
                    await cache.put(request, new Response(broken, { status: response.status, statusText: response.statusText, headers }));
                    rewritten++;
                }
            }
            return rewritten;
        }
        """;

    /// <summary>
    /// Blazor Auto starts WebAssembly rather than a circuit once the browser holds the hash of the WebAssembly app it
    /// downloaded, which it does by the second load: without it, the next load starts a circuit, as under Blazor Server.
    /// </summary>
    private const string StartOnTheServer = "() => Object.keys(localStorage).filter(key => key.startsWith('blazor-resource-hash')).forEach(key => localStorage.removeItem(key))";
}
