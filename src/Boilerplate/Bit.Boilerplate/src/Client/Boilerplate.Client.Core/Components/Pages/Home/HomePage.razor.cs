//+:cnd:noEmit
using System.Text.Json.Nodes;

namespace Boilerplate.Client.Core.Components.Pages.Home;

public partial class HomePage
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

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
    private ProductsSection productsSection = default!;

    /// <summary>What the search box holds, typed but not yet searched for.</summary>
    private string? searchText;

    /// <summary>What the products below are searched for.</summary>
    private string? appliedSearchText;

    private (string IconName, string Title, string Text)[] Promises =>
    [
        (BitIconName.DeliveryTruck, Localizer[nameof(AppStrings.StorePromiseDelivery)], Localizer[nameof(AppStrings.StorePromiseDeliveryText)]),
        (BitIconName.ReturnToSession, Localizer[nameof(AppStrings.StorePromiseReturns)], Localizer[nameof(AppStrings.StorePromiseReturnsText)]),
        //#if (signalR == true)
        (BitIconName.Robot, Localizer[nameof(AppStrings.StorePromiseSupport)], Localizer[nameof(AppStrings.StorePromiseSupportText)])
        //#else
        (BitIconName.Headset, Localizer[nameof(AppStrings.StorePromiseSupport)], Localizer[nameof(AppStrings.StorePromiseSupportText)])
        //#endif
    ];

    private (string Title, string Text, string? Href)[] BitFabricPoints =>
    [
        (Localizer[nameof(AppStrings.StartYourOwn)], Localizer[nameof(AppStrings.StartYourOwnMessage)], null),
        (Localizer[nameof(AppStrings.WorksWithYourAIAgent)], Localizer[nameof(AppStrings.WorksWithYourAIAgentMessage)], "https://bitfabric.co/for"),
        (Localizer[nameof(AppStrings.YoursFromTheStart)], Localizer[nameof(AppStrings.YoursFromTheStartMessage)], "https://bitfabric.co")
    ];

    private void Search(string? text)
    {
        searchText = text;
        appliedSearchText = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private void ClearSearch() => Search(null);

    private Task ShopNow() => productsSection.ScrollIntoView();
    //#endif
    //#if (module == "Sales" && signalR == true)

    /// <summary>The AI chat searches by meaning what the box holds, or a sample question of its own when it's empty.</summary>
    private void AskAiAssistant()
    {
        PubSubService.Publish(ClientAppMessages.SEARCH_PRODUCTS, searchText);
    }
    //#endif
}
