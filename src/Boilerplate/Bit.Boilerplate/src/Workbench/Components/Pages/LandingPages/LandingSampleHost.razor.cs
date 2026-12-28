using System.Reflection;
using Microsoft.AspNetCore.Components;
using Boilerplate.LandingPage.Client.Infrastructure;

namespace Boilerplate.Workbench.Components.Pages.LandingPages;

public partial class LandingSampleHost
{
    public const string SampleSwitch = "sample";

    public const string PrivacyPage = "privacy";
    public const string ImprintPage = "imprint";
    public const string ConfirmPage = "confirm";
    public const string UnsubscribePage = "unsubscribe";
    public const string NotFoundPage = "not-found";
    public const string ErrorPage = "error";
    public const string ConfirmationEmail = "confirmation-email";
    public const string AlreadyJoinedEmail = "already-joined-email";
    public const string LaunchEmail = "launch-email";

    /// <summary>The samples the project has, the plainest one first, which a view shows unless the switch picks another.</summary>
    public static LandingSite[] Samples { get; } = [.. LandingSites.All.OrderBy(site => site.Key is not "minimal")];

    private LandingSite Site => LandingSites.Find(Scenario.GetSwitch(SampleSwitch)) ?? Samples[0];

    private string? Page => Scenario.GetSwitch(LandingPageHost.PageSwitch);

    private Type HomePage => typeof(LandingSite).Assembly.GetTypes()
        .First(type => type.GetCustomAttributes<RouteAttribute>().Any(route => route.Template == (Site.Path.Length is 0 ? LandingRoutes.Home : Site.Path)));
}
