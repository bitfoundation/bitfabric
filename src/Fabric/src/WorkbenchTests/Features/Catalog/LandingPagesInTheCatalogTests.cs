using Bit.Fabric.LandingPage.Client.Components.Pages;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.Workbench.Components.Pages.Site;
using Bit.Fabric.Workbench.Components.Preview;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Routing;

namespace Bit.Fabric.WorkbenchTests.Features.Catalog;

/// <summary>
/// Every address of the landing page opens in the Workbench as the page the site shows there: a link to it leads to a
/// catalog entry, and that entry, with the Page switch the link sets, renders the page the address belongs to, on that address.
/// The addresses are read from the pages' own routes, so a new page or a new address of one fails until the Workbench has it.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class LandingPagesInTheCatalogTests
{
    private static readonly TimeSpan timeout = TimeSpan.FromSeconds(10);

    private static readonly Type[] withoutAnEntry =
    [
        typeof(LlmsFullPage), // Plain text for AI agents.
        typeof(MissingPage) // Any address the site doesn't have, which shows NotFoundPage.
    ];

    /// <summary>A value for each parameter of a route, of the Workbench's sample data.</summary>
    private static readonly Dictionary<string, string> routeValues = new()
    {
        [nameof(ReleasesPage.Version)] = WorkbenchReleaseNotesController.Release.Version!
    };

    private static IEnumerable<(string Url, Type Page)> Addresses =>
        from page in typeof(HomePage).Assembly.GetTypes().Except(withoutAnEntry)
        from route in page.GetCustomAttributes(typeof(RouteAttribute), inherit: false).Cast<RouteAttribute>()
        where route.Template.StartsWith("{culture", StringComparison.Ordinal) is false
        select (routeValues.Aggregate(route.Template, (url, value) => url.Replace($"{{{value.Key}}}", value.Value, StringComparison.Ordinal)), page);

    [TestMethod]
    public async Task EveryAddressOfTheLandingPage_Should_OpenInTheWorkbenchAsItsPage()
    {
        var addresses = Addresses.ToArray();

        Assert.Contains(address => address.Page == typeof(HomePage), addresses);

        List<string> missing = [];

        foreach (var (url, page) in addresses)
        {
            if (await WhatIsWrongWith(url, page) is { } problem)
            {
                missing.Add($"{url} ({page.Name}): {problem}");
            }
        }

        Assert.IsEmpty(missing, $"Give these pages of the landing page an entry in WorkbenchPageCatalog, and SitePageHost their addresses:{Environment.NewLine}{string.Join(Environment.NewLine, missing)}");
    }

    private static async Task<string?> WhatIsWrongWith(string url, Type page)
    {
        await using var ctx = WorkbenchBunit.Create();
        var recorder = new PageRecorder();
        ctx.ComponentFactories.Add(recorder);

        // A page of the site is open, as only one follows the site's links.
        var site = Render(ctx, WorkbenchPageCatalog.Find(SitePageHost.HomeKey)!, new());
        site.WaitForState(() => recorder.Shown is not null, timeout);

        var navigation = ctx.Services.GetRequiredService<NavigationManager>();

        if (ctx.Services.GetRequiredService<WorkbenchAppLinks>().Follow(navigation.ToAbsoluteUri(url)) is not { } open)
            return "no page of the Workbench opens for a link to it.";

        await site.InvokeAsync(open);

        var opened = new Uri(navigation.Uri);
        var entry = WorkbenchPageCatalog.Find(opened.Segments[^1]);

        if (entry is null)
            return $"a link to it leads to {opened.PathAndQuery}, which isn't in the catalog.";

        recorder.Shown = null;
        var view = Render(ctx, entry, WorkbenchScenario.Parse(opened.Query));

        try
        {
            view.WaitForState(() => recorder.Shown is not null, timeout);
        }
        catch (Bunit.Extensions.WaitForHelpers.WaitForFailedException)
        {
            return $"{entry.Key} shows no page of the landing page.";
        }

        var (shown, parameters) = recorder.Shown!.Value;

        if (shown != page)
            return $"{entry.Key} shows {shown.Name}.";

        // A page that serves several addresses is told which one it shows.
        var shownAddress = parameters.GetValueOrDefault("Url") as string;
        var shownVersion = parameters.GetValueOrDefault(nameof(ReleasesPage.Version)) as string;

        if (page.GetProperty("Url") is not null && shownAddress != url)
            return $"{entry.Key} shows it on {shownAddress}.";

        return page == typeof(ReleasesPage) && url.EndsWith(shownVersion ?? PageUrls.Releases, StringComparison.Ordinal) is false
            ? $"{entry.Key} shows it on version {shownVersion}."
            : null;
    }

    private static IRenderedComponent<BlexProvider> Render(BunitContext ctx, WorkbenchPageInfo page, WorkbenchScenario scenario)
    {
        ctx.Services.GetRequiredService<WorkbenchScenarioState>().Set(scenario);

        return ctx.Render<BlexProvider>(p => p.AddChildContent<CascadingAuthenticationState>(auth => auth
            .AddChildContent<PreviewPageView>(view => view.Add(x => x.Page, page))));
    }

    /// <summary>Stands in for the landing page's own pages, and keeps which one was shown with what it was given.</summary>
    private sealed class PageRecorder : IComponentFactory
    {
        public (Type Page, IReadOnlyDictionary<string, object?> Parameters)? Shown { get; set; }

        public bool CanCreate(Type componentType) => componentType.Assembly == typeof(HomePage).Assembly && componentType.IsDefined(typeof(RouteAttribute), inherit: false);

        public IComponent Create(Type componentType) => new RecordedPage(parameters => Shown = (componentType, parameters));
    }

    private sealed class RecordedPage(Action<IReadOnlyDictionary<string, object?>> record) : IComponent
    {
        public void Attach(RenderHandle renderHandle) { }

        public Task SetParametersAsync(ParameterView parameters)
        {
            record(parameters.ToDictionary()!);

            return Task.CompletedTask;
        }
    }
}
