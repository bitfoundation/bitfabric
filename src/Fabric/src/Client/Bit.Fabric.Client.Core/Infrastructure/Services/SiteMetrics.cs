using System.Diagnostics.Metrics;

namespace Bit.Fabric.Client.Core.Infrastructure.Services;

/// <summary>
/// The site's business numbers, counted where the visitor acts (bitfabric-internal/specs/growth.md, Business metrics): the
/// home page's calls to action, how far the new project page gets, the lines copied from it, the status pages viewed, and
/// the app's sessions by where they run. They are metrics of the app's own meter, which Belemetry sends with the rest under
/// its Metrics feature, granted without asking (See ConsentService.TelemetryWithoutAnalytics), so they don't wait for the consent banner: a count with a few tags of a fixed set of values carries nothing of
/// the visitor, their session or their device, unlike Belemetry's page views and events, which are Analytics. The server's
/// side is Server.Api's GrowthMetrics.
/// </summary>
public static class SiteMetrics
{
    /// <summary>The new project page's steps, in its order (See NewProjectPage.StepTitles).</summary>
    public static readonly string[] NewProjectSteps = ["product", "what_it_does", "extras", "devices", "get_it"];

    private static readonly Counter<long> callsToAction = Meter.Current.CreateCounter<long>("site.calls_to_action", "{click}", "Clicks on a page's calls to action, by the button and where it is.");

    private static readonly Counter<long> newProjectSteps = Meter.Current.CreateCounter<long>("new_project.steps_reached", "{visit}", "Visits of the new project page that reached each of its steps.");

    private static readonly Counter<long> linesCopied = Meter.Current.CreateCounter<long>("site.lines_copied", "{copy}", "Lines copied to make a project or set one up, by command and computer.");

    private static readonly Counter<long> statusPageViews = Meter.Current.CreateCounter<long>("status_page.views", "{view}", "Public status pages shown.");

    private static readonly Counter<long> appSessions = Meter.Current.CreateCounter<long>("app.sessions", "{session}", "Sessions of the app, by where it runs: a Blazor Server circuit, Blazor WebAssembly in the browser, or a native app.");

    /// <param name="page">The page the button is on, such as home.</param>
    /// <param name="action">What the button leads to, such as get_started or pricing.</param>
    /// <param name="place">Where it is on the page, such as hero, band or dock.</param>
    public static void CallToAction(string page, string action, string place)
        => callsToAction.Add(1, new TagList { { "site.page", page }, { "site.cta", action }, { "site.cta.place", place } });

    /// <param name="step">The index of the step in <see cref="NewProjectSteps"/>.</param>
    public static void NewProjectStepReached(int step)
        => newProjectSteps.Add(1, new TagList { { "new_project.step", NewProjectSteps[Math.Clamp(step, 0, NewProjectSteps.Length - 1)] } });

    /// <param name="arguments">What the line hands bit, such as "new Bluebird --yes": only its command is kept.</param>
    /// <param name="computer">The computer the line is for: windows, macos or linux.</param>
    /// <param name="isInstaller">The one line with the installer, rather than the lines for a computer the installer isn't offered on.</param>
    public static void LineCopied(string arguments, string computer, bool isInstaller)
        => linesCopied.Add(1, new TagList { { "site.line.command", CommandOf(arguments) }, { "site.line.computer", computer.ToLowerInvariant() }, { "site.line.installer", isInstaller } });

    public static void StatusPageViewed() => statusPageViews.Add(1);

    /// <summary>The app turned interactive: a Blazor Server circuit, a start of Blazor WebAssembly, or a native app's launch.</summary>
    public static void AppSessionStarted()
        => appSessions.Add(1, new TagList { { "app.session.render_mode", RenderModeOf(AppPlatform.IsBlazorHybrid, AppPlatform.IsBrowser) } });

    public static string RenderModeOf(bool isBlazorHybrid, bool isBrowser)
        => isBlazorHybrid ? "hybrid" : isBrowser ? "webassembly" : "server";

    /// <summary>The bit command a line runs, new or setup, never its project's name or address.</summary>
    public static string CommandOf(string arguments) => arguments.TrimStart().Split(' ', 2)[0] switch
    {
        "new" => "new",
        "setup" => "setup",
        _ => "other"
    };
}
