using System.Text.Json.Nodes;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>
/// bitfabric.co's home page: a hero that leads with ownership, the numbers under it, then seven
/// bands that each answer one doubt and lead to "Get started": where each piece lives, what every project starts with,
/// the comparison, this site's own bill, what happens if bit Fabric stops, how it works and the questions asked first.
/// Everything else every project comes with is on <c>/features</c> (See FeaturesPage), and the home page as it was on <c>/contents</c> (See ContentsPage).
/// </summary>
public partial class HomePage
{
    /// <summary>Counts a click on one of the page's calls to action (See LandingMetrics.CallToAction).</summary>
    private static void Cta(string action, string place) => LandingMetrics.CallToAction("home", action, place);

    /// <summary>
    /// The site itself, as JSON-LD: the Organization behind it with the company's details, the
    /// WebSite, bit Fabric as a SoftwareApplication, and this page. Only what the page and the legal pages show: no rating,
    /// review or price, as there are none (a price of 0 would read as the whole thing being free, which the claims table of
    /// bitfabric-internal/.agents/product-marketing.md rules out), and the features are the page's own day-one cards, in the
    /// page's language. Built once a page, rather than on every render.
    /// </summary>
    private string SiteJsonLd => field ??= BuildSiteJsonLd();

    private string BuildSiteJsonLd()
    {
        // The origin, not this page's url: the same nodes are the site's identity under every culture prefix.
        var siteUrl = AppHomeJsonLd.SiteUrlOf(NavigationManager);
        var language = string.IsNullOrWhiteSpace(CultureInfo.CurrentUICulture.Name) ? null : CultureInfo.CurrentUICulture.Name;
        var description = Localizer[nameof(LandingStrings.DescriptionMetaTagValue)].Value;

        var organization = AppHomeJsonLd.Organization(siteUrl);

        var webSite = new JsonObject
        {
            ["@type"] = "WebSite",
            ["@id"] = $"{siteUrl}/#website",
            ["name"] = "bit Fabric",
            ["url"] = CanonicalUrl,
            ["description"] = description,
            ["publisher"] = new JsonObject { ["@id"] = $"{siteUrl}/#organization" }
        };

        var software = new JsonObject
        {
            ["@type"] = "SoftwareApplication",
            ["@id"] = $"{siteUrl}/#software",
            ["name"] = "bit Fabric",
            ["url"] = CanonicalUrl,
            ["description"] = description,
            // What a visitor builds with it is their business's app, so it isn't filed among developer tools
            ["applicationCategory"] = "BusinessApplication",
            // Where bit Fabric itself runs while the visitor's AI builds; the apps it makes run on five platforms
            ["operatingSystem"] = "Windows, macOS, Linux",
            ["featureList"] = new JsonArray([.. DayOne.Select(feature => (JsonNode?)JsonValue.Create(feature.Title))]),
            ["publisher"] = new JsonObject { ["@id"] = $"{siteUrl}/#organization" }
        };

        var webPage = new JsonObject
        {
            ["@type"] = "WebPage",
            ["@id"] = $"{CanonicalUrl}#webpage",
            ["url"] = CanonicalUrl,
            ["name"] = Localizer[nameof(LandingStrings.HomePageTitle)].Value,
            ["description"] = description,
            ["isPartOf"] = new JsonObject { ["@id"] = $"{siteUrl}/#website" },
            ["about"] = new JsonObject { ["@id"] = $"{siteUrl}/#software" }
        };

        if (language is not null)
        {
            webSite["inLanguage"] = language;
            webPage["inLanguage"] = language;
        }

        return new JsonObject
        {
            ["@context"] = "https://schema.org",
            ["@graph"] = new JsonArray(organization, webSite, software, webPage)
        }.ToJsonString();
    }

    /// <summary>The three values of the hero.</summary>
    private (string Icon, string Title)[] Pills => field ??=
    [
        (BitIconName.Lock, Localizer[nameof(LandingStrings.AppHomePrivacyFirst)]),
        (BitIconName.Savings, Localizer[nameof(LandingStrings.AppHomeCostOptimized)]),
        (BitIconName.ThisPC, Localizer[nameof(LandingStrings.AppHomeYouOwnItAll)])
    ];

    /// <summary>Where each piece lives. Every line stays within the say/don't-say table of bitfabric-internal/specs/product.md.</summary>
    private AppHomeTile[] Owns => field ??=
    [
        new(BitIconName.Code, Localizer[nameof(LandingStrings.AppHomeCompareYourCode)], Localizer[nameof(LandingStrings.AppHomeOwnCodeText)]),
        new(BitIconName.People, Localizer[nameof(LandingStrings.AppHomeCompareYourUsers)], Localizer[nameof(LandingStrings.AppHomeOwnUsersText)]),
        new(BitIconName.Permissions, Localizer[nameof(LandingStrings.AppHomeOwnKeys)], Localizer[nameof(LandingStrings.AppHomeOwnKeysText)]),
        new(BitIconName.Robot, Localizer[nameof(LandingStrings.AppHomeOwnAI)], Localizer[nameof(LandingStrings.AppHomeOwnAIText)])
    ];

    /// <summary>
    /// What every project starts with, as ten cards, each playing the film its id names (See AppHomeFilms), but the status
    /// notice's, which has a note. Every other feature, with its own card and
    /// film, is on /features. Payments name Stripe, Google Play and the App Store with nothing beside them, as /features
    /// shows them (bitfabric-internal/specs/home-page.md, 2026-11-30).
    /// </summary>
    private AppHomeFeature[] DayOne => field ??=
    [
        new("website", BitIconName.Globe, Localizer[nameof(LandingStrings.AppHomeAFastWebsiteSearchEnginesLove)], Localizer[nameof(LandingStrings.AppHomePagesThatOpenFastAndAreReadyFor)]),
        new("two-step", BitIconName.Fingerprint, Localizer[nameof(LandingStrings.AppHomeDayOneIdentity)], Localizer[nameof(LandingStrings.AppHomeDayOneIdentityText)]),
        new("tenants", BitIconName.Org, Localizer[nameof(LandingStrings.AppHomeManyCompaniesOneApp)], Localizer[nameof(LandingStrings.AppHomeDayOneTenantsText)]),
        new("admin-panel", BitIconName.BarChartVerticalFill, Localizer[nameof(LandingStrings.NewProjectSummaryLiveDashboard)], Localizer[nameof(LandingStrings.AppHomeTheBackOfficeForYouAndYourTeamInThe)]),
        new("payments", BitIconName.PaymentCard, Localizer[nameof(LandingStrings.AppHomeDayOnePayments)], Localizer[nameof(LandingStrings.AppHomeDayOnePaymentsText)]),
        new("focused", BitIconName.Chat, Localizer[nameof(LandingStrings.AppHomeDayOneAssistant)], Localizer[nameof(LandingStrings.AppHomeDayOneAssistantText)]),
        new("rtl", BitIconName.LocaleLanguage, Localizer[nameof(LandingStrings.AppHomeDayOneLanguages)], Localizer[nameof(LandingStrings.AppHomeDayOneLanguagesText)]),
        new("offline", BitIconName.CloudDownload, Localizer[nameof(LandingStrings.AppHomeWorksOffline)], Localizer[nameof(LandingStrings.AppHomeItKeepsWorkingWithoutAConnectionAnd)]),
        new("gdpr", BitIconName.ShieldSolid, Localizer[nameof(LandingStrings.AppHomeGDPRFriendly)], Localizer[nameof(LandingStrings.AppHomeUsersChooseWhatTheyAllowDownload)]),
        StatusNoticeFeature
    ];

    /// <summary>How it works, in the order of bitfabric-internal/specs/getting-started.md. "Paste one line", never "run a command".</summary>
    private (string Title, string Text)[] HowSteps => field ??=
    [
        (Localizer[nameof(LandingStrings.AppHomeHowAnswer)], Localizer[nameof(LandingStrings.AppHomeHowAnswerText)]),
        (Localizer[nameof(LandingStrings.AppHomeHowPaste)], Localizer[nameof(LandingStrings.AppHomeHowPasteText)]),
        (Localizer[nameof(LandingStrings.AppHomeHowBuild)], Localizer[nameof(LandingStrings.AppHomeHowBuildText)]),
        (Localizer[nameof(LandingStrings.AppHomeHowDeploy)], Localizer[nameof(LandingStrings.AppHomeHowDeployText)])
    ];

    /// <summary>
    /// What a visitor who doubts it asks first (bitfabric-internal/.agents/product-marketing.md, Objections). The price isn't
    /// among them: /pricing answers it, and the page leads there.
    /// </summary>
    private (string Question, string Answer)[] Questions => field ??=
    [
        (Localizer[nameof(LandingStrings.AppHomeQuestionAISeesCode)],
         Localizer[nameof(LandingStrings.AppHomeAnswerAISeesCode)]),
        (Localizer[nameof(LandingStrings.AppHomeQuestionDeveloper)],
         Localizer[nameof(LandingStrings.AppHomeAnswerDeveloper)]),
        // Who sets the project up and fixes it on the visitor's computer, and who keeps the live app running, each beside what a
        // hosted builder does in the same case (bitfabric-internal/specs/home-page.md, 2026-11-30)
        (Localizer[nameof(LandingStrings.AppHomeQuestionSetup)],
         Localizer[nameof(LandingStrings.AppHomeAnswerSetup)]),
        (Localizer[nameof(LandingStrings.AppHomeQuestionRunning)],
         Localizer[nameof(LandingStrings.AppHomeAnswerRunning)]),
        (Localizer[nameof(LandingStrings.AppHomeQuestionBuiltOn)],
         Localizer[nameof(LandingStrings.AppHomeAnswerBuiltOn), AppHomeNumbers.GitHubStars, AppHomeNumbers.Contributors, AppHomeNumbers.Downloads]),
        // The only place the site says that bit Fabric's own code becomes MIT, and quietly: about our code, never the visitor's,
        // and never in an evaluation's prompt (bitfabric-internal/specs/product.md, Decisions, 2026-11-29)
        (Localizer[nameof(LandingStrings.AppHomeQuestionOpenSource)],
         Localizer[nameof(LandingStrings.AppHomeAnswerOpenSource)]),
        (Localizer[nameof(LandingStrings.AppHomeQuestionMac)],
         Localizer[nameof(LandingStrings.AppHomeAnswerMac)])
    ];
}
