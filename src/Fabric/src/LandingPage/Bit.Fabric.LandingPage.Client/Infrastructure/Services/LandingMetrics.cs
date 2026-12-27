using System.Diagnostics.Metrics;
using System.Reflection;

namespace Bit.Fabric.LandingPage.Client.Infrastructure.Services;

/// <summary>
/// The site's business numbers, counted where the visitor acts (bitfabric-internal/specs/growth.md, Business metrics): the
/// pages read, the home page's calls to action, how far the new project page gets and the lines copied from it. They are
/// metrics of the landing page's own meter, and the site asks for no consent: a count with a few tags of a fixed set of
/// values carries nothing of the visitor, their session or their device. The app's side is Client.Core's SiteMetrics, the
/// server's Server.Api's GrowthMetrics.
/// </summary>
public static class LandingMetrics
{
    public const string MeterName = "Bit.Fabric.LandingPage";

    private static readonly Meter meter = new(MeterName);

    /// <summary>The new project page's steps, in its order (See NewProjectPage.StepTitles).</summary>
    public static readonly string[] NewProjectSteps = ["product", "what_it_does", "extras", "devices", "get_it"];

    private static readonly Counter<long> pageViews = meter.CreateCounter<long>("site.page_views", "{view}", "Pages read, by the page's route.");

    private static readonly Counter<long> callsToAction = meter.CreateCounter<long>("site.calls_to_action", "{click}", "Clicks on a page's calls to action, by the button and where it is.");

    private static readonly Counter<long> newProjectSteps = meter.CreateCounter<long>("new_project.steps_reached", "{visit}", "Visits of the new project page that reached each of its steps.");

    private static readonly Counter<long> linesCopied = meter.CreateCounter<long>("site.lines_copied", "{copy}", "Lines copied to make a project or set one up, by command and computer.");

    /// <param name="page">The page's component, whose routes the count names it by.</param>
    /// <param name="path">Its address without the culture, which only picks one of those routes.</param>
    public static void PageViewed(Type page, string path)
        => pageViews.Add(1, new TagList { { "site.route", RouteOf(page, path) } });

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

    /// <summary>
    /// The route a page is read on, one in every language: <paramref name="path"/> itself where the page has it as a route,
    /// else the route with a parameter, such as /releases/{Version}, so nothing typed into an address gets into a count.
    /// RouteData.Template says it only while the server draws the page.
    /// </summary>
    public static string RouteOf(Type page, string path)
    {
        string[] routes = [.. page.GetCustomAttributes<RouteAttribute>(inherit: false).Select(route => route.Template).Where(route => route.StartsWith('/'))];

        return routes.FirstOrDefault(route => route.TrimEnd('/').Equals(path.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
            ?? routes.FirstOrDefault(route => route.Contains('{'))
            ?? "other";
    }

    /// <summary>The bit command a line runs, new or setup, never its project's name or address.</summary>
    public static string CommandOf(string arguments) => arguments.TrimStart().Split(' ', 2)[0] switch
    {
        "new" => "new",
        "setup" => "setup",
        _ => "other"
    };
}
