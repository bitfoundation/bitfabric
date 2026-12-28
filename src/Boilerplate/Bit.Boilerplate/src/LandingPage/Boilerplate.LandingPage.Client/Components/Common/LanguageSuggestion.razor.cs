using Bit.Butil;

namespace Boilerplate.LandingPage.Client.Components.Common;

public partial class LanguageSuggestion : IDisposable
{
    /// <summary>Set once the visitor closed the suggestion, or picked a language themselves (See Routes).</summary>
    public const string DismissedKey = "lp-language-suggestion-dismissed";

    [AutoInject] private Navigator navigator = default!;
    [AutoInject] private LocalStorage localStorage = default!;

    private CultureInfo? suggested;

    protected override void OnInitialized()
    {
        NavigationManager.LocationChanged += OnLocationChanged;

        base.OnInitialized();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender && LandingCultures.InvariantGlobalization is false && await localStorage.GetItem(DismissedKey) is null)
        {
            var preferred = (await navigator.GetLanguages())
                .Select(language => LandingCultures.Supported.Select(s => s.Culture).FirstOrDefault(c => language.StartsWith(c.TwoLetterISOLanguageName, StringComparison.OrdinalIgnoreCase)))
                .FirstOrDefault(culture => culture is not null);

            if (preferred is not null && preferred.Name != CurrentCulture.Name)
            {
                suggested = preferred;
                StateHasChanged();
            }
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    // The page the visitor is on, so the link follows every move within the site
    private string Target(CultureInfo culture)
    {
        var uri = NavigationManager.ToAbsoluteUri(NavigationManager.Uri);

        return $"{LandingCultures.Localize(LandingCultures.Split(uri.AbsolutePath).Path, culture)}{uri.Query}";
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs args) => InvokeAsync(StateHasChanged);

    private async Task Dismiss()
    {
        suggested = null;
        await localStorage.SetItem(DismissedKey, "true");
    }

    public void Dispose()
    {
        NavigationManager.LocationChanged -= OnLocationChanged;
    }
}
