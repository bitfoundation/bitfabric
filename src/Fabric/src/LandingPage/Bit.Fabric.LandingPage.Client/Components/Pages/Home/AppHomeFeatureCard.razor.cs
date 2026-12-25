namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>
/// One feature as a card, with an info button that opens its film, or its few lines, in the page's dialog, or its live demo in
/// a new tab.
/// </summary>
public partial class AppHomeFeatureCard
{
    [Parameter, EditorRequired] public AppHomeFeature Feature { get; set; } = default!;

    /// <summary>The heading level of the card's title, one below its section's.</summary>
    [Parameter] public string HeadingElement { get; set; } = "h3";

    [Parameter] public EventCallback<AppHomeFeature> OnExplain { get; set; }

    /// <summary>What the card carries besides what it shows: its film's text, while prerendering.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// A card shows nothing but its feature, so a render of the page around it (some 80 cards on /features) leaves it alone
    /// while the feature is the same. Its child content is the films' text for the prerendered page only, which a page renders
    /// the same on every render of a session, so whether there is any is all the key needs of it.
    /// </summary>
    protected override object? GetParametersRenderKey() => (Feature, HeadingElement, OnExplain.HasDelegate, ChildContent is null);

    private string InfoLabel => Feature switch
    {
        { Url: not null } => Localizer[nameof(LandingStrings.AppHomeTryLive), Feature.Title],
        { Note: null } => Localizer[nameof(LandingStrings.AppHomeSeeHowWorks), Feature.Title],
        _ => Localizer[nameof(LandingStrings.AppHomeMoreAbout), Feature.Title]
    };
}
