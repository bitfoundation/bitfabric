//+:cnd:noEmit
using Bit.Belemetry;
using Microsoft.Extensions.Options;

namespace Boilerplate.WorkbenchTests.Features.Hosting;

/// <summary>
/// The Workbench reports the way the apps do: to the OTLP endpoint the OTEL_ variables name, which its launch settings point
/// at the Aspire dashboard's, and to Application Insights when the build wrote the connection string in, sampled by the
/// apps' own <see cref="AppBelemetryProcessor"/> (See the Logging, OpenTelemetry and health checks board, /boards/logging-telemetry-health in the Workbench).
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchTelemetryTests
{
    [TestMethod]
    public async Task TheWorkbench_Should_SendWhereTheAppsSend_SampledTheSameWay()
    {
        var builder = WorkbenchTestServer.CreateBuilder();
        builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] = "https://localhost:2031";
        builder.Configuration["OTEL_EXPORTER_OTLP_PROTOCOL"] = "grpc";
        //#if (appInsights == true)
        builder.Configuration["ApplicationInsights:ConnectionString"] = "InstrumentationKey=8a1f9d4c-2b3e-4f5a-9c8d-7e6f5a4b3c2d;IngestionEndpoint=https://westeurope-5.in.applicationinsights.azure.com/";
        //#endif

        await using var app = builder.Build();
        var options = app.Services.GetRequiredService<IOptions<BelemetryOptions>>().Value;

        Assert.AreEqual("Boilerplate.Workbench", options.ServiceName);
        Assert.AreEqual(new Uri("https://localhost:2031/"), options.OtlpExporters.Single().Endpoint);
        //#if (appInsights == true)
        Assert.HasCount(1, options.AzureMonitorExporters);
        //#endif
        Assert.HasCount(1, options.Processors.OfType<AppBelemetryProcessor>(), "One sampler: the client's registration adds none on a server.");
        Assert.Contains("/ws/review", options.Server.IgnoredRequestPaths, "Every review relay's WebSocket, open as long as its tab, is a request of its own.");
        Assert.DoesNotContain("Microsoft.AspNetCore.Components*", options.Metrics.Meters, "Every component's renders are measured, one series each.");
        Assert.IsFalse(options.Browser.DocumentLoad);
    }
}
