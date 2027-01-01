//+:cnd:noEmit
using System.Text.Json.Nodes;

namespace Boilerplate.Client.Core.Components.Pages.Home;

public partial class HomePage
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    /// <summary>What the frame shows as the page's heading: nothing over the store, whose headline is the page's own.</summary>
    private string? Heading =>
        //#if (module != "Sales")
        Localizer[nameof(AppStrings.Home)];
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    null;
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    /// <summary>
    /// The site itself, as JSON-LD. The home page is the one a crawler treats as the site, and it describes no entity
    /// of its own - so a WebSite and the Organization publishing it, where <c>ProductPage</c> carries a Product.
    /// </summary>
    private string BuildSiteJsonLd()
    {
        // The origin, not this page's url: the same two nodes are the site's identity under every culture prefix.
        var siteUrl = new Uri(NavigationManager.BaseUri).GetLeftPart(UriPartial.Authority);

        var organization = new JsonObject
        {
            ["@type"] = "Organization",
            ["@id"] = $"{siteUrl}/#organization",
            ["name"] = "Boilerplate",
            ["url"] = siteUrl,
            ["logo"] = $"{siteUrl}/images/icons/bit-icon-512.png"
        };

        var webSite = new JsonObject
        {
            ["@type"] = "WebSite",
            ["@id"] = $"{siteUrl}/#website",
            ["name"] = "Boilerplate",
            ["url"] = CanonicalUrl,
            ["publisher"] = new JsonObject { ["@id"] = $"{siteUrl}/#organization" }
        };

        if (string.IsNullOrWhiteSpace(CultureInfo.CurrentUICulture.Name) is false)
        {
            webSite["inLanguage"] = CultureInfo.CurrentUICulture.Name;
        }

        return new JsonObject
        {
            ["@context"] = "https://schema.org",
            ["@graph"] = new JsonArray(organization, webSite)
        }.ToJsonString();
    }
    //#if (framework == 'net11.0')

    /// <summary>
    /// In kiosk mode the page offers the way out that the lockdown takes away.
    /// </summary>
    private bool IsKiosk => AppPlatform.IsWindows && bool.TryParse(Configuration["Kiosk:Enabled"], out var enabled) && enabled;

    /// <summary>Nothing else closes a kiosk window: the close button is gone and WM_CLOSE is refused.</summary>
    private void ExitApp() => Environment.Exit(0);
    //#endif


    //#if (module != "Sales")
    private (string Number, string Label)[] Numbers =>
    [
        ("350+", Localizer[nameof(AppStrings.HomeNumberFeatures)]),
        ("6", Localizer[nameof(AppStrings.HomeNumberPlatforms)]),
        ("100%", Localizer[nameof(AppStrings.HomeNumberYours)])
    ];

    private (string IconName, string Title, string Text)[] Features =>
    [
        (BitIconName.Lock, Localizer[nameof(AppStrings.HomeFeaturePrivacy)], Localizer[nameof(AppStrings.HomeFeaturePrivacyText)]),
        (BitIconName.Deploy, Localizer[nameof(AppStrings.HomeFeatureReadyToShip)], Localizer[nameof(AppStrings.HomeFeatureReadyToShipText)]),
        (BitIconName.Fingerprint, Localizer[nameof(AppStrings.HomeFeatureIdentity)], Localizer[nameof(AppStrings.HomeFeatureIdentityText)]),
        (BitIconName.Robot, Localizer[nameof(AppStrings.WorksWithYourAIAgent)], Localizer[nameof(AppStrings.WorksWithYourAIAgentMessage)]),
        (BitIconName.Rocket, Localizer[nameof(AppStrings.HomeFeatureFast)], Localizer[nameof(AppStrings.HomeFeatureFastText)]),
        (BitIconName.Shield, Localizer[nameof(AppStrings.HomeFeatureSecure)], Localizer[nameof(AppStrings.HomeFeatureSecureText)])
    ];
    //#endif
    //#if (module == "Sales")
    /// <summary>
    /// The address keeps the category the shopper picked, what they searched for and the order, <c>/?category={id}&amp;q={text}&amp;sort={order}</c>,
    /// so a link, such as a product page's to its category, opens the store at them.
    /// </summary>
    public const string CategoryQueryKey = "category";

    /// <inheritdoc cref="CategoryQueryKey"/>
    public const string SearchQueryKey = "q";

    /// <inheritdoc cref="CategoryQueryKey"/>
    public const string SortQueryKey = "sort";
    //#endif
}
