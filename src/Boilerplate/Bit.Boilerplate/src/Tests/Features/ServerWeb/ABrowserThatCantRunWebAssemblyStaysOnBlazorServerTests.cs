//+:cnd:noEmit
using System.Collections.Concurrent;
using Boilerplate.Client.Core.Components;

namespace Boilerplate.Tests.Features.ServerWeb;

/// <summary>
/// Under Blazor Auto, a browser without a WebAssembly feature .NET's runtime needs, such as Safari 17 or Chrome 109, stays on
/// Blazor Server (See blazorStart.ts), where every visit after the first would otherwise start WebAssembly, fail and leave a
/// page that answers nothing. The browser here has every feature and is made to say it has none.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ABrowserThatCantRunWebAssemblyStaysOnBlazorServerTests : AppPageTest
{
    private const string ResourceHashWritten = "() => Object.keys(localStorage).some(k => k.startsWith('blazor-resource-hash') && k.endsWith('.bak') === false)";

    [TestMethod]
    public async Task ABrowserThatCantRunWebAssemblyStaysOnBlazorServer()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorAuto);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        var url = new Uri(server.WebAppAddress, PageUrls.Terms).ToString();
        var downloadTimeout = new PageWaitForFunctionOptions { Timeout = (float)TimeSpan.FromMinutes(2).TotalMilliseconds };

        var visit = 1;
        ConcurrentBag<int> circuits = [];
        Page.WebSocket += (_, webSocket) =>
        {
            if (webSocket.Url.Contains("/_blazor", StringComparison.Ordinal))
                circuits.Add(visit);
        };

        await Page.AddInitScriptAsync("WebAssembly.validate = () => false;");

        foreach (var nextVisit in new[] { 1, 2, 3 })
        {
            visit = nextVisit;
            await Page.GotoAsync(url);
            await Page.WaitForBlazorInteractive();
            Assert.Contains(visit, circuits, $"Visit {visit} runs on a circuit.");
            await Page.WaitForFunctionAsync(ResourceHashWritten, null, downloadTimeout);

            //#if (offlineDb != true)
            // The mark of a slow device keeps it on Blazor Server too, and the machine running the test can be that slow.
            await Page.EvaluateAsync($"() => localStorage.removeItem('{AppClientCoordinator.StayOnBlazorServerKey}')");
            //#endif
        }
    }
}
