using System.Diagnostics;
using Bit.Belemetry;

namespace Boilerplate.Tests.Features.Diagnostics;

/// <summary>
/// What <see cref="AppBelemetryProcessor"/> lets out, the same way on the servers and on the clients: every unexpected
/// error and every slow span, and of the rest the share of the traces <see cref="BelemetrySampler"/> keeps, each kept
/// item carrying the ratio it stands for, so Application Insights counts it for the ones dropped (See the Sampling stop of the Logging, OpenTelemetry and health checks board, /boards/logging-telemetry-health in the Workbench).
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class TelemetrySamplingTests
{
    private static readonly AppBelemetryProcessor server = new(exportEverything: false, sampleLogs: false);
    private static readonly AppBelemetryProcessor client = new(exportEverything: false, sampleLogs: true);

    [TestMethod]
    public void AFastSuccessfulSpan_Should_GoOutOnlyWithAKeptTrace_StandingForTheOnesDropped()
    {
        foreach (var processor in new[] { server, client })
        {
            var kept = Span(Trace(kept: true));
            Assert.IsTrue(processor.OnSpan(kept));
            Assert.AreEqual(AppBelemetryProcessor.SamplingRatio, kept.SamplingRatio);

            Assert.IsFalse(processor.OnSpan(Span(Trace(kept: false))));
        }
    }

    [TestMethod]
    public void AnUnexpectedFailureAndASlowSpan_Should_AlwaysGoOut_WhileAnExpectedFailureIsSampled()
    {
        foreach (var processor in new[] { server, client })
        {
            var failed = Span(Trace(kept: false), status: BelemetryStatusCode.Error);
            Assert.IsTrue(processor.OnSpan(failed));
            Assert.AreEqual(1, failed.SamplingRatio);

            var slow = Span(Trace(kept: false), duration: TimeSpan.FromSeconds(2));
            Assert.IsTrue(processor.OnSpan(slow));
            Assert.AreEqual(1, slow.SamplingRatio);

            var known = Span(Trace(kept: false), status: BelemetryStatusCode.Error);
            known.Attributes.Set("HasKnownException", "true");
            Assert.IsFalse(processor.OnSpan(known), "A known exception is part of the app's normal work.");
        }
    }

    /// <summary>
    /// A client samples its logs in the processor, so its in-app log viewers keep every entry; a server has sampled them
    /// with AppLoggingSampler before any logger provider saw them, and sampling them again would keep 0.25%.
    /// </summary>
    [TestMethod]
    public void AClientsLogs_Should_KeepEveryUnexpectedError_AndSampleTheRest_WhileAServersPassAsTheyAre()
    {
        var unexpected = Log(Trace(kept: false), BelemetrySeverity.Fatal);
        Assert.IsTrue(client.OnLog(unexpected));
        Assert.AreEqual(1, unexpected.SamplingRatio);

        var known = Log(Trace(kept: false), BelemetrySeverity.Error);
        known.Attributes.Set("HasKnownException", "true");
        Assert.IsFalse(client.OnLog(known), "ClientExceptionHandlerBase marks a known exception, which is sampled like the server's.");

        Assert.IsFalse(client.OnLog(Log(Trace(kept: false), BelemetrySeverity.Warn)));

        var warning = Log(Trace(kept: true), BelemetrySeverity.Warn);
        Assert.IsTrue(client.OnLog(warning), "A kept trace keeps its logs.");
        Assert.AreEqual(AppBelemetryProcessor.SamplingRatio, warning.SamplingRatio);

        var webVital = Log(Trace(kept: false), BelemetrySeverity.Info);
        webVital.EventName = "browser.web_vital";
        Assert.IsTrue(client.OnLog(webVital), "An event is a measurement, not a log line.");

        Assert.IsTrue(server.OnLog(Log(Trace(kept: false), BelemetrySeverity.Warn)));
    }

    [TestMethod]
    public void Development_Should_ExportEverything()
    {
        var processor = new AppBelemetryProcessor(exportEverything: true, sampleLogs: true);

        Assert.IsTrue(processor.OnSpan(Span(Trace(kept: false))));
        Assert.IsTrue(processor.OnLog(Log(Trace(kept: false), BelemetrySeverity.Info)));
    }

    /// <summary>A trace id <see cref="BelemetrySampler"/> keeps, or drops, at the processor's ratio.</summary>
    private static string Trace(bool kept)
    {
        while (true)
        {
            var traceId = ActivityTraceId.CreateRandom().ToHexString();
            if (BelemetrySampler.ShouldSample(traceId, AppBelemetryProcessor.SamplingRatio) == kept)
                return traceId;
        }
    }

    private static BelemetrySpan Span(string traceId, BelemetryStatusCode status = BelemetryStatusCode.Ok, TimeSpan? duration = null)
    {
        var start = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1_000_000;
        return new()
        {
            TraceId = traceId,
            SpanId = ActivitySpanId.CreateRandom().ToHexString(),
            Name = "GET /api/v1/Todo",
            Status = status,
            StartTimeUnixNano = start,
            EndTimeUnixNano = start + (long)(duration ?? TimeSpan.FromMilliseconds(40)).TotalNanoseconds
        };
    }

    private static BelemetryLogRecord Log(string traceId, BelemetrySeverity severity) => new()
    {
        TraceId = traceId,
        SpanId = ActivitySpanId.CreateRandom().ToHexString(),
        Severity = severity,
        Body = "Something happened"
    };
}
