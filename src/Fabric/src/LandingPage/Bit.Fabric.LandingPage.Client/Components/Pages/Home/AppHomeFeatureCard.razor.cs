namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>
/// One feature as a card, with an info button that opens its film, or its few lines, in the page's dialog, or its live demo in
/// a new tab, and, for a feature with details, a "More info" toggle that opens them inside the card.
/// </summary>
public partial class AppHomeFeatureCard
{
    [Parameter, EditorRequired] public AppHomeFeature Feature { get; set; } = default!;

    /// <summary>The heading level of the card's title, one below its section's.</summary>
    [Parameter] public string HeadingElement { get; set; } = "h3";

    [Parameter] public EventCallback<AppHomeFeature> OnExplain { get; set; }

    /// <summary>What the card carries besides what it shows: its film's text, while prerendering.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The cards of its grid, which keep their height while this card's "More info" is open.</summary>
    [Parameter] public AppHomeCardGroup? Group { get; set; }

    /// <summary>The card itself, whose height its group holds.</summary>
    internal ElementReference Element;

    /// <summary>Whether the card's "More info" part is open.</summary>
    private bool isDetailsShown;

    /// <summary>The "More info" part's id: a feature's id is unique on its page.</summary>
    private string DetailsId => $"ah-more-{Feature.Id}";

    private string DetailsToggleId => $"{DetailsId}-toggle";

    /// <summary>
    /// A card shows nothing but its feature, so a render of the page around it (some 80 cards on /features) leaves it alone
    /// while the feature is the same. Its child content is the films' text for the prerendered page only, which a page renders
    /// the same on every render of a session, so whether there is any is all the key needs of it.
    /// </summary>
    protected override object? GetParametersRenderKey() => (Feature, HeadingElement, Group, OnExplain.HasDelegate, ChildContent is null);

    protected override async Task OnInitAsync()
    {
        Group?.Add(this);

        await base.OnInitAsync();
    }

    /// <summary>
    /// Opens or closes the card's "More info", from its toggle or from find-in-page revealing it, the cards of its grid holding
    /// the height they had while it is open.
    /// </summary>
    private async Task ToggleDetails(bool open)
    {
        if (open && Group is not null)
        {
            await Group.Hold();
        }

        isDetailsShown = open;

        if (open is false && Group is not null)
        {
            await Group.Release();
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        Group?.Remove(this);

        await base.DisposeAsync(disposing);
    }

    private string InfoLabel => Feature switch
    {
        { Url: not null } => Localizer[nameof(LandingStrings.AppHomeTryLive), Feature.Title],
        { Note: null } => Localizer[nameof(LandingStrings.AppHomeSeeHowWorks), Feature.Title],
        _ => Localizer[nameof(LandingStrings.AppHomeMoreAbout), Feature.Title]
    };
}
