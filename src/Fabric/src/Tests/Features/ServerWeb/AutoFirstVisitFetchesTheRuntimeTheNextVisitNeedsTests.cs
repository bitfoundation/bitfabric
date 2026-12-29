using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Web;
using Bit.Fabric.Client.Core.Components;
using Bit.Fabric.LandingPage.Client.Components;
using Bit.Fabric.LandingPage.Client.Infrastructure;

namespace Bit.Fabric.Tests.Features.ServerWeb;

/// <summary>
/// Blazor Auto runs a first visit on a circuit and downloads the WebAssembly app meanwhile, all but the files only starting
/// WebAssembly fetches. Once it works, the page prefetches those (See App.razor, and the landing page's) under the ?v= the service worker asks for them with, its
/// content hash, so the next visit, on WebAssembly, finds every file of the runtime in the browser's cache. The server runs
/// as Production, whose cache headers let the browser keep them: Firefox cancels a prefetch of Development's no-cache files.
/// </summary>
// DoNotParallelize: its server runs as Production, and the environment is one for the whole process.
[TestClass, TestCategory("UITest"), Retry(2), DoNotParallelize]
public class AutoFirstVisitFetchesTheRuntimeTheNextVisitNeedsTests : AppPageTest
{
    [TestMethod]
    public async Task AutoFirstVisitFetchesTheRuntimeTheNextVisitNeeds()
    {
        await using var server = new AppTestServer(Context) { EnvironmentName = Environments.Production };
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorAuto);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        await FirstVisitFetchesTheRuntime(new Uri(server.WebAppAddress, PageUrls.About), AppClientCoordinator.StayOnBlazorServerKey);
    }

    [TestMethod]
    public async Task TheSitesAutoFirstVisitFetchesTheRuntimeTheNextVisitNeeds()
    {
        await using var server = new LandingTestServer(Context, Environments.Production);
        await server.Build().Start(TestContext.CancellationToken);

        await FirstVisitFetchesTheRuntime(new Uri(server.Address, LandingRoutes.About), LandingClientCoordinator.StayOnBlazorServerKey);
    }

    private async Task FirstVisitFetchesTheRuntime(Uri url, string stayOnBlazorServerKey)
    {
        var visit = 1;
        ConcurrentBag<(int Visit, string Path)> runtimeFiles = [];
        ConcurrentDictionary<string, bool> fetched = new();
        ConcurrentBag<int> circuits = [];
        Context.Request += (_, request) =>
        {
            var path = new Uri(request.Url).AbsolutePath;
            if (path.StartsWith("/_framework/dotnet.", StringComparison.Ordinal))
                runtimeFiles.Add((visit, path));
        };
        Context.RequestFinished += (_, request) => fetched[new Uri(request.Url).PathAndQuery] = true;
        Page.WebSocket += (_, webSocket) =>
        {
            if (webSocket.Url.Contains("/_blazor", StringComparison.Ordinal))
                circuits.Add(visit);
        };

        var html = await (await Page.GotoAsync(url.ToString()))!.TextAsync();
        Assert.DoesNotContain("rel=\"prefetch\"", Regex.Replace(html, "<template.*?</template>", "", RegexOptions.Singleline), "The links stand idle in a template until the page's buttons work.");
        await Page.WaitForFunctionAsync("() => document.querySelector('link[rel=prefetch]') !== null");
        var prefetched = await Page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('link[rel=prefetch]')].map(l => l.getAttribute('href'))");
        Assert.IsNotEmpty(prefetched, "The page prefetches the files only starting WebAssembly fetches.");
        // Blazor keeps the hash of the WebAssembly app it downloaded under keys starting with blazor-resource-hash, which tell the next visit to start WebAssembly.
        await Page.WaitForFunctionAsync("() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash'))", null, new() { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds });
        using (var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1)))
        {
            while (prefetched.All(href => fetched.ContainsKey(new Uri(url, href).PathAndQuery)) is false)
                await Task.Delay(100, timeout.Token);
        }

        // A first visit to a server that has just started can be slow enough to keep this browser on Blazor Server.
        await Page.EvaluateAsync($"() => localStorage.removeItem('{stayOnBlazorServerKey}')");

        visit = 2;
        await Page.GotoAsync(url.ToString());
        await Page.WaitForBlazorInteractive();

        Assert.Contains(1, circuits, "The first visit runs on a circuit.");
        Assert.DoesNotContain(2, circuits, "The second visit runs on WebAssembly.");

        var firstVisit = runtimeFiles.Where(f => f.Visit == 1).Select(f => f.Path).Distinct().ToList();
        var secondVisit = runtimeFiles.Where(f => f.Visit == 2).Select(f => f.Path).Distinct().ToList();
        Assert.Contains("/_framework/dotnet.native.wasm", secondVisit, "The second visit started WebAssembly.");
        CollectionAssert.IsSubsetOf(secondVisit, firstVisit,
            $"The second visit asks for no file of the runtime the first didn't fetch: {string.Join(", ", secondVisit.Except(firstVisit))}");

        // The service worker asks for each file with its content hash in its ?v=, so the prefetch is of that same address.
        foreach (var href in prefetched)
        {
            var address = new Uri(url, href);
            var content = await (await Page.APIRequest.GetAsync(address.GetLeftPart(UriPartial.Path))).BodyAsync();
            Assert.AreEqual($"sha256-{Base64Url.EncodeToString(SHA256.HashData(content))}", HttpUtility.ParseQueryString(address.Query)["v"],
                $"{href} carries its content hash as the service worker writes it.");
        }
    }
}
