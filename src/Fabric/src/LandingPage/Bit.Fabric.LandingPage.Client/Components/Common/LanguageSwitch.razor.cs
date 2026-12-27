namespace Bit.Fabric.LandingPage.Client.Components.Common;

public partial class LanguageSwitch : IDisposable
{
    [Parameter] public string? Class { get; set; }

    /// <summary>
    /// A class for the language's name beside the globe, which the top bar drops on a phone.
    /// </summary>
    [Parameter] public string? TextClass { get; set; }

    private string? currentName;
    private BitMenuButtonItem[] items = [];

    protected override void OnInitialized()
    {
        NavigationManager.LocationChanged += OnLocationChanged;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        Build();

        base.OnParametersSet();
    }

    // Each language links to the page the visitor is on, so the links follow every move within the site
    private void OnLocationChanged(object? sender, LocationChangedEventArgs args)
    {
        Build();
        InvokeAsync(StateHasChanged);
    }

    private void Build()
    {
        var uri = NavigationManager.ToAbsoluteUri(NavigationManager.Uri);
        var (_, path) = LandingCultures.Split(uri.AbsolutePath);

        // A kept page is everyone's, so what a visitor's own address asks for joins the links only in the browser
        var query = InPrerenderSession ? null : uri.Query;

        currentName = LandingCultures.Supported.FirstOrDefault(s => s.Culture.Name == CurrentCulture.Name).DisplayName ?? LandingCultures.Supported[0].DisplayName;
        items = [.. LandingCultures.Supported
            .Where(s => s.Culture.Name != CurrentCulture.Name)
            .Select(s => new BitMenuButtonItem { Key = s.Culture.Name, Text = s.DisplayName, Href = $"{LandingCultures.Localize(path, s.Culture)}{query}" })];
    }

    public void Dispose()
    {
        NavigationManager.LocationChanged -= OnLocationChanged;
    }
}
