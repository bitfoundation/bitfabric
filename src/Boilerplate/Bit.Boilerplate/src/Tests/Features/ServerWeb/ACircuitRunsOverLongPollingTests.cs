using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Boilerplate.Tests.Features.ServerWeb;

/// <summary>
/// Some networks let no WebSocket through, and there a circuit runs over SignalR's long polling. The request that opened the
/// connection is over by then, and the circuit's services, such as its HttpClient, still find it (See CircuitHttpContextFilter).
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ACircuitRunsOverLongPollingTests : AppPageTest
{
    [TestMethod]
    public async Task ACircuitRunsOverLongPolling()
    {
        var circuitAddress = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var server = new AppTestServer(Context);
        await server.Build(
            configureTestWebAppServices: services => services.AddSingleton<CircuitHandler>(sp => new AddressRecorder(sp.GetRequiredService<IHttpContextAccessor>(), circuitAddress)),
            configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer))
            .Start(TestContext.CancellationToken);

        var webSockets = 0;
        await Page.RouteWebSocketAsync(new Regex("/_blazor"), socket =>
        {
            Interlocked.Increment(ref webSockets);
            _ = socket.CloseAsync();
        });

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString());

        Assert.AreEqual(server.WebAppAddress.Host, await circuitAddress.Task.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken));
        await Page.WaitForBlazorInteractive();
        Assert.IsTrue(await Page.IsBlazorInteractive(), "The page's circuit started.");
        Assert.AreNotEqual(0, webSockets, "The page tried a WebSocket first.");
    }

    /// <summary>The host of the request the circuit's services find as it opens.</summary>
    private sealed class AddressRecorder(IHttpContextAccessor httpContextAccessor, TaskCompletionSource<string?> address) : CircuitHandler
    {
        public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            address.TrySetResult(httpContextAccessor.HttpContext?.Request.Host.Host);

            return Task.CompletedTask;
        }
    }
}
