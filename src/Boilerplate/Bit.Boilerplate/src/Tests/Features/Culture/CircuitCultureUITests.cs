using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Boilerplate.Tests.Features.Culture;

/// <summary>
/// A Blazor Server circuit talks over a WebSocket request whose address names no culture and which carries no Referer,
/// and a page served for a shared cache sets no culture cookie (See CultureCookieCacheabilityTests). Told nothing, the
/// circuit ran in the browser's language rather than the page's, and the client then wrote that to the culture cookie.
/// The host page now tells it the page's culture (See App.razor).
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class CircuitCultureUITests : AppPageTest
{
    [TestMethod]
    public async Task APersianPage_Should_RunItsCircuitInPersian_WhenTheBrowserAsksForEnglish()
    {
        if (CultureInfoManager.InvariantGlobalization)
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

        await Page.SetExtraHTTPHeadersAsync(new Dictionary<string, string> { ["Accept-Language"] = "en-US" });
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"/fa-IR{PageUrls.Terms}").ToString());

        Assert.AreEqual("fa-IR", await circuitCulture.Task.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken),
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
