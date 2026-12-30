using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Boilerplate.Tests.Features.Culture;

/// <summary>On Blazor Server the app runs in the server's time zone, so the page names the visitor's as its circuit starts (See blazorStart.ts).</summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class ACircuitStartsInTheVisitorsTimeZoneTests : AppPageTest
{
    private const string BrowserTimeZone = "Asia/Tokyo";

    public override BrowserNewContextOptions ContextOptions()
    {
        var options = base.ContextOptions();

        options.TimezoneId = BrowserTimeZone;

        return options;
    }

    [TestMethod]
    [DataRow(null, BrowserTimeZone, DisplayName = "The browser's until one is picked")]
    [DataRow("America/New_York", "America/New_York", DisplayName = "The picked one")]
    public async Task ACircuit_Should_StartInTheVisitorsTimeZone(string? picked, string expected)
    {
        var circuit = new TaskCompletionSource<ZoneRecorder>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var server = new AppTestServer(Context);
        await server.Build(
            configureTestWebAppServices: services => services.AddSingleton(circuit).AddScoped<CircuitHandler, ZoneRecorder>(),
            configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer))
            .Start(TestContext.CancellationToken);

        if (picked is not null)
        {
            await Context.AddInitScriptAsync($"localStorage.setItem('time-zone', '{picked}')");
        }

        await Page.GotoAsync(server.WebAppAddress.ToString());

        var recorder = await circuit.Task.WaitAsync(TimeSpan.FromMinutes(1), TestContext.CancellationToken);
        var expectedZone = TimeZoneInfo.FindSystemTimeZoneById(expected);

        Assert.IsTrue(expectedZone.HasSameRules(recorder.StartedIn), $"The circuit starts in {recorder.StartedIn.Id}.");

        // The app reads the picked zone once more as it starts
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1);
        while (recorder.TelemetryContext.TimeZone is null && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(100, TestContext.CancellationToken);
        }

        Assert.AreEqual(recorder.StartedIn.Id, recorder.TelemetryContext.TimeZone);
    }

    private sealed class ZoneRecorder(TaskCompletionSource<ZoneRecorder> circuitOpened, TimeZoneService timeZoneService, ITelemetryContext telemetryContext) : CircuitHandler
    {
        public ITelemetryContext TelemetryContext => telemetryContext;

        public TimeZoneInfo StartedIn { get; private set; } = TimeZoneInfo.Utc;

        /// <summary>Before the first render.</summary>
        public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            StartedIn = timeZoneService.CurrentTimeZone;
            circuitOpened.TrySetResult(this);

            return Task.CompletedTask;
        }
    }
}
