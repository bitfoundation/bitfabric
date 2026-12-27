using Microsoft.AspNetCore.Components.Routing;
using Boilerplate.LandingPage.Client.Infrastructure;
using Boilerplate.LandingPage.Client.Infrastructure.Models;

namespace Boilerplate.Workbench.Components.Pages.LandingPages;

/// <summary>
/// Shows a page of the landing page (src/LandingPage) in its site's layout and stylesheet: the real component, on stand-ins
/// of the landing page's server (See Data). Its links to its own sections scroll there, and the language or the theme a
/// visitor picks on it becomes the view's.
/// </summary>
public partial class LandingPageHost
{
    /// <summary>The switch that picks the site's page, for an entry that shows more than its home page.</summary>
    public const string PageSwitch = "page";

    [AutoInject] private WorkbenchAppLinks appLinks = default!;
    [AutoInject] private BitThemeNotifications themeNotifications = default!;

    private IDisposable? linkHandler;
    private IDisposable? languageHandler;

    [Parameter, EditorRequired] public LandingSite Site { get; set; } = default!;

    /// <summary>The last part of the address of each page the entry shows besides the home page, which is its value of <see cref="PageSwitch"/> too.</summary>
    [Parameter] public string[] Pages { get; set; } = [];

    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        if (IsPrerendering)
            return;

        linkHandler = appLinks.Add(FollowLandingLink);
        languageHandler = NavigationManager.RegisterLocationChangingHandler(FollowDefaultLanguageLink);
        themeNotifications.ThemeChanged += OnThemeChanged;
    }

    /// <summary>What a link of the page means here; one to a page of the site that isn't here says so.</summary>
    private Func<Task>? FollowLandingLink(Uri target)
    {
        var (culture, path) = LandingCultures.Split(target.AbsolutePath);

        // The language switch links to the address the visitor is on, in the other language.
        if (path.StartsWith("/preview/", StringComparison.OrdinalIgnoreCase))
            return () => ChangeCulture(culture.Name);

        if (Pages.FirstOrDefault(page => path.Equals($"{Site.Path}/{page}", StringComparison.OrdinalIgnoreCase)) is { } picked)
            return () => ShowPage(picked);

        if (path.Equals(Site.Path, StringComparison.OrdinalIgnoreCase) && Scenario.GetSwitch(PageSwitch) is not null)
            return () => ShowPage(null);

        // A plain hash, such as the skip link's, is relative to the host page's base address.
        if (path == "/" || path.Equals(Site.Path, StringComparison.OrdinalIgnoreCase))
        {
            return () =>
            {
                NavigationManager.NavigateTo($"{NavigationManager.Uri.Split('#')[0]}{(target.Fragment.Length is 0 ? "#main" : target.Fragment)}");
                return Task.CompletedTask;
            };
        }

        return () =>
        {
            SnackBarService.Info(Localizer[nameof(WorkbenchStrings.LandingMissingPage)]);
            return Task.CompletedTask;
        };
    }

    /// <summary>The language switch's link to the default language, whose address has no culture, so it is this view's own.</summary>
    private ValueTask FollowDefaultLanguageLink(LocationChangingContext context)
    {
        if (context.IsNavigationIntercepted && context.TargetLocation.Contains('#') is false
            && NavigationManager.ToAbsoluteUri(context.TargetLocation).AbsolutePath.StartsWith("/preview/", StringComparison.OrdinalIgnoreCase))
        {
            context.PreventNavigation();
            _ = InvokeAsync(() => ChangeCulture(LandingCultures.Default.Name));
        }

        return ValueTask.CompletedTask;
    }

    private async Task ShowPage(string? page)
    {
        await ReportScenario(Scenario.WithSwitch(PageSwitch, page));
        StateHasChanged();
    }

    private Task ChangeCulture(string culture) => ReportScenario(Scenario with { Culture = culture == CultureInfoManager.DefaultCulture.Name ? null : culture }, isApplied: false);

    private void OnThemeChanged(object? sender, BitThemeChangedEventArgs args)
    {
        // A view on the Workbench's own theme changes with it too, and stays on it.
        if (Scenario.Theme is WorkbenchThemeMode.System)
            return;

        var theme = args.NewTheme?.EndsWith("dark", StringComparison.OrdinalIgnoreCase) is true ? WorkbenchThemeMode.Dark : WorkbenchThemeMode.Light;

        _ = InvokeAsync(() => ReportScenario(Scenario with { Theme = theme }));
    }

    public override async ValueTask DisposeAsync()
    {
        linkHandler?.Dispose();
        languageHandler?.Dispose();
        themeNotifications.ThemeChanged -= OnThemeChanged;

        await base.DisposeAsync();
    }
}
