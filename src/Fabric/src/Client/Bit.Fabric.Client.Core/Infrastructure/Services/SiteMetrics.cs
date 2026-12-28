using System.Diagnostics.Metrics;

namespace Bit.Fabric.Client.Core.Infrastructure.Services;

/// <summary>
/// The app's business numbers, counted where the visitor acts (bitfabric-internal/specs/growth.md, Business metrics): the
/// status pages viewed and the app's sessions by where they run. They are metrics of the app's own meter, which Belemetry
/// sends with the rest under its Metrics feature, granted without asking (See ConsentService.TelemetryWithoutAnalytics), so
/// they don't wait for the consent banner: a count with a few tags of a fixed set of values carries nothing of the visitor,
/// their session or their device, unlike Belemetry's page views and events, which are Analytics. The site's side is the
/// landing page's LandingMetrics, the server's Server.Api's GrowthMetrics.
/// </summary>
public static class SiteMetrics
{
    private static readonly Counter<long> statusPageViews = Meter.Current.CreateCounter<long>("status_page.views", "{view}", "Public status pages shown in a browser.");

    private static readonly Counter<long> appSessions = Meter.Current.CreateCounter<long>("app.sessions", "{session}", "Sessions of the app, by where it runs: a Blazor Server circuit, Blazor WebAssembly in the browser, or a native app.");

    public static void StatusPageViewed() => statusPageViews.Add(1);

    /// <summary>The app turned interactive: a Blazor Server circuit, a start of Blazor WebAssembly, or a native app's launch.</summary>
    public static void AppSessionStarted()
        => appSessions.Add(1, new TagList { { "app.session.render_mode", RenderModeOf(AppPlatform.IsBlazorHybrid, AppPlatform.IsBrowser) } });

    public static string RenderModeOf(bool isBlazorHybrid, bool isBrowser)
        => isBlazorHybrid ? "hybrid" : isBrowser ? "webassembly" : "server";
}
