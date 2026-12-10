using System.Diagnostics;
using Bit.Belemetry;

namespace Bit.Fabric.Tests.Features.Diagnostics;

[TestClass]
public class TelemetryKeepsErrorsAndNoSecretsTests
{
    private static readonly AppBelemetryProcessor server = new(exportEverything: false, sampleLogs: false);
    private static readonly AppBelemetryProcessor client = new(exportEverything: false, sampleLogs: true);

    /// <summary>
    /// Sampling keeps the telemetry bill bounded, and must never cost the operator an error: every unexpected failure and
    /// every slow span goes out, ordinary traffic goes out for the share of the traces kept, each kept item standing for the
    /// ones dropped so the counts stay right. A background job is kept for failing, not for its minutes, and health checks and
    /// the metrics nothing reads don't go out at all. And a page's address leaves the device with its parameter names only, since
    /// the app's own sign-in and reset links carry single-use credentials in their query.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void TelemetryKeepsErrorsAndNoSecrets()
    {
        foreach (var processor in new[] { server, client })
        {
            var kept = Span(Trace(kept: true));
            Assert.IsTrue(processor.OnSpan(kept));
            Assert.AreEqual(AppBelemetryProcessor.SamplingRatio, kept.SamplingRatio, "A kept span doesn't stand for the ones dropped, so the counts come out wrong.");
            Assert.IsFalse(processor.OnSpan(Span(Trace(kept: false))), "Every fast, successful span is exported, and the bill isn't bounded.");

            var failed = Span(Trace(kept: false), status: BelemetryStatusCode.Error);
            Assert.IsTrue(processor.OnSpan(failed), "An unexpected failure is sampled away.");
            Assert.AreEqual(1, failed.SamplingRatio);

            var slow = Span(Trace(kept: false), duration: TimeSpan.FromSeconds(2));
            Assert.IsTrue(processor.OnSpan(slow), "A slow request is sampled away.");

            var known = Span(Trace(kept: false), status: BelemetryStatusCode.Error);
            known.Attributes.Set("HasKnownException", "true");
            Assert.IsFalse(processor.OnSpan(known), "A known exception, part of the app's normal work, is always exported.");

            var job = Span(Trace(kept: false), duration: TimeSpan.FromMinutes(3));
            job.Attributes.Set("job.type", "Bit.Fabric.Server.Api.Jobs.SomeJob");
            Assert.IsFalse(processor.OnSpan(job), "Every run of a background job that takes minutes is exported.");
            job.Status = BelemetryStatusCode.Error;
            Assert.IsTrue(processor.OnSpan(job), "A failed background job is sampled away.");

            var sampledInBrowser = Span(Trace(kept: false));
            sampledInBrowser.SamplingRatio = AppBelemetryProcessor.SamplingRatio;
            Assert.IsTrue(processor.OnSpan(sampledInBrowser), "A span the browser kept is sampled twice.");

            foreach (var (attribute, healthCheck) in new[] { ("url.path", "/alive"), ("url.path", "/health"), ("url.path", "/health/ready"),
                ("url.full", "https://api.example.com/health"), ("fusioncache.operation.key", "GETHTTPSLOCALHOST/ALIVE") })
            {
                var probe = Span(Trace(kept: true));
                probe.Attributes.Set(attribute, healthCheck);
                Assert.IsFalse(processor.OnSpan(probe), $"A health check ({healthCheck}) is exported.");
            }

            foreach (var (attribute, notHealthCheck) in new[] { ("url.path", "/healthcare-plans"), ("url.full", "https://health.example.com/orders"),
                ("url.full", "https://example.com/sign-in?returnUrl=/health") })
            {
                var call = Span(Trace(kept: true));
                call.Attributes.Set(attribute, notHealthCheck);
                Assert.IsTrue(processor.OnSpan(call), $"{notHealthCheck}, which only looks like a health check, is never exported.");
            }

            foreach (var unread in new[] { "aspnetcore.routing.match_attempts", "dotnet.gc.last_collection.heap.size", "kestrel.active_connections", "aspnetcore.authorization.attempts" })
                Assert.IsFalse(processor.OnMetric(new() { Name = unread }), $"{unread}, which nothing reads, is exported.");
            foreach (var read in new[] { "http.server.request.duration", "dotnet.process.memory.working_set", "hangfire.job.duration" })
                Assert.IsTrue(processor.OnMetric(new() { Name = read }), $"{read} is dropped.");

            var calls = new BelemetryMetric { Name = "http.client.request.duration", Points = [new(), new()] };
            calls.Points[1].Attributes.Set(AppBelemetryProcessor.NotExportedAttribute, true);
            Assert.IsTrue(processor.OnMetric(calls));
            Assert.HasCount(1, calls.Points, "A request monitoring made to a customer's app is exported.");
        }

        // A client samples its own logs; a server's were sampled before any logger provider saw them, and pass as they are.
        var unexpected = Log(Trace(kept: false), BelemetrySeverity.Fatal);
        Assert.IsTrue(client.OnLog(unexpected), "A client's unexpected error is sampled away.");
        Assert.IsFalse(client.OnLog(Log(Trace(kept: false), BelemetrySeverity.Warn)));
        Assert.IsTrue(client.OnLog(Log(Trace(kept: true), BelemetrySeverity.Warn)), "A kept trace loses its logs.");

        var webVital = Log(Trace(kept: false), BelemetrySeverity.Info);
        webVital.EventName = "browser.web_vital";
        Assert.IsTrue(client.OnLog(webVital), "A web vital, a measurement rather than a log line, is sampled away.");

        Assert.IsTrue(server.OnLog(Log(Trace(kept: false), BelemetrySeverity.Warn)), "A server's logs are sampled twice.");

        var development = new AppBelemetryProcessor(exportEverything: true, sampleLogs: true);
        Assert.IsTrue(development.OnSpan(Span(Trace(kept: false))), "A developer doesn't see every trace locally.");
        Assert.IsTrue(development.OnLog(Log(Trace(kept: false), BelemetrySeverity.Info)));

        var masked = new Uri("https://localhost/settings/account?email=someone@example.com&emailToken=123456").GetUrlWithMaskedQueryValues();
        Assert.DoesNotContain("someone@example.com", masked);
        Assert.DoesNotContain("123456", masked);
        Assert.Contains("emailToken", masked, "The parameter names, which say what the page was doing, are lost.");

        Assert.AreEqual("https://localhost/products", new Uri("https://localhost/products").GetUrlWithMaskedQueryValues());

        // An encoded delimiter stays inside its value, rather than turning the rest of the value into a parameter name.
        var smuggled = new Uri("https://localhost/reset-password?token=abc%26secret%3Dshhh").GetUrlWithMaskedQueryValues();
        Assert.DoesNotContain("secret", smuggled);
        Assert.DoesNotContain("shhh", smuggled);

        // A crafted parameter name can't write a line break into every log record that carries the address.
        Assert.DoesNotContain("\n", new Uri("https://localhost/products?%0AInjected=1&%26fake=2").GetUrlWithMaskedQueryValues());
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
