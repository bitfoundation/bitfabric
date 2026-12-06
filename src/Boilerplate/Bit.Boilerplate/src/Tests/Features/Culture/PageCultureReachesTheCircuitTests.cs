using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Boilerplate.Tests.Features.Culture;

/// <summary>
/// A Blazor Server circuit talks over a WebSocket request whose address names no culture and which carries no Referer,
/// and a page served for a shared cache sets no culture cookie. Told nothing, the circuit ran in the browser's language
/// rather than the page's, so the page changed language as it turned interactive, and the client then wrote that
/// language to the culture cookie. The host page now tells it the page's culture (See App.razor).
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class PageCultureReachesTheCircuitTests : AppPageTest
{
    [TestMethod]
    public async Task PageCultureReachesTheCircuit()
    {
        var pageCulture = CultureInfoManager.InvariantGlobalization ? null
            : CultureInfoManager.SupportedCultures.Select(supported => supported.Culture).FirstOrDefault(culture => culture.Name != CultureInfoManager.DefaultCulture.Name);

        if (pageCulture is null)
        {
            Assert.Inconclusive("The app runs in one language only.");
        }

        var circuitCulture = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var server = new AppTestServer(Context);
        await server.Build(
            configureTestWebAppServices: services => services.AddSingleton<CircuitHandler>(new CultureRecorder(circuitCulture)),
            configureTestConfiguration: configuration =>
            {
                configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
                configuration["WebAppRender:PrerenderEnabled"] = "true";
                // The page is headed for a shared cache, so it sets no culture cookie the circuit could fall back on.
                configuration["ResponseCaching:EnableOutputCaching"] = "true";
            }).Start(TestContext.CancellationToken);

        await Page.SetExtraHTTPHeadersAsync(new Dictionary<string, string> { ["Accept-Language"] = CultureInfoManager.DefaultCulture.Name });
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"/{pageCulture.Name}{PageUrls.Terms}").ToString());

        Assert.AreEqual(pageCulture.Name, await circuitCulture.Task.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken),
            "The circuit runs in the culture of the page that started it.");
    }

    /// <summary>The culture the first circuit runs in.</summary>
    private sealed class CultureRecorder(TaskCompletionSource<string> culture) : CircuitHandler
    {
        public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            culture.TrySetResult(CultureInfo.CurrentUICulture.Name);

            return Task.CompletedTask;
        }
    }
}
