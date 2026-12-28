namespace Boilerplate.LandingPage.Client.Components.Common;

public partial class LegalPage
{
    [Parameter, EditorRequired] public LandingSite Site { get; set; } = default!;

    [Parameter] public string? Icon { get; set; }

    /// <summary>The page to show; null reads it from the last part of the address.</summary>
    [Parameter] public LandingLegalKind? Kind { get; set; }

    private LandingLegalKind kind;
    private string slug = default!;

    protected override void OnParametersSet()
    {
        slug = Kind?.ToString().ToLowerInvariant() ?? NavigationManager.ToAbsoluteUri(NavigationManager.Uri).Segments[^1].Trim('/');
        kind = Enum.TryParse<LandingLegalKind>(slug, ignoreCase: true, out var parsed) ? parsed : LandingLegalKind.Privacy;

        base.OnParametersSet();
    }

    private string Text(string part) => Localizer[$"Legal{kind}{part}", Site.Company.LegalName, Site.Company.Email, Site.Company.Address, Site.Name];
}

public enum LandingLegalKind
{
    Privacy,
    Terms,
    Cookies,
    Imprint,
    Accessibility
}
