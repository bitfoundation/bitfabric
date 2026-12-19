// [mirror] the features this page announces - where a change needs it, keep in sync with:
// - src/Boilerplate/Bit.Boilerplate/FEATURES.md
// - bit Fabric's FEATURES.md, in bitfabric-internal
using System.Text.Json.Nodes;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>
/// bitfabric.co/features: everything every project comes with, band by band, each feature with its
/// film, then the numbers that earn trust, the projects built on bit platform and the way to start. It was the home page's
/// until the home page became seven bands that lead a visitor to start; it keeps every band's address and every film's text
/// for search engines. <see cref="ContentsPage"/> is the same page with what else the old home page had.
/// </summary>
public partial class FeaturesPage
{
    /// <summary>
    /// Whether this is <c>/contents</c>, the home page as it was until 2026-11-18: the old hero, What we add, the comparison
    /// and the calculator join the page, in their old places.
    /// </summary>
    protected virtual bool IsOldHomePage => false;

    /// <summary>
    /// The page as JSON-LD: a WebPage about bit Fabric (the home page's SoftwareApplication, by its
    /// @id), the way back to the home page, and its bands in their order, each by its address on the page. Built once a page,
    /// rather than on every render.
    /// </summary>
    private string FeaturesJsonLd => field ??= BuildFeaturesJsonLd();

    private string BuildFeaturesJsonLd()
    {
        var siteUrl = new Uri(NavigationManager.BaseUri).GetLeftPart(UriPartial.Authority);
        var homeUrl = new Uri(new Uri(siteUrl), LandingCultures.GetCurrentCultureUrl(LandingRoutes.Home)).ToString();
        var title = Localizer[nameof(LandingStrings.FeaturesTitle)].Value;

        var webPage = new JsonObject
        {
            ["@type"] = "WebPage",
            ["@id"] = $"{CanonicalUrl}#webpage",
            ["url"] = CanonicalUrl,
            ["name"] = Localizer[nameof(LandingStrings.FeaturesPageTitle)].Value,
            ["description"] = Localizer[nameof(LandingStrings.FeaturesPageDescription)].Value,
            ["isPartOf"] = new JsonObject { ["@id"] = $"{siteUrl}/#website" },
            ["about"] = new JsonObject { ["@id"] = $"{siteUrl}/#software" },
            ["mainEntity"] = new JsonObject { ["@id"] = $"{CanonicalUrl}#list" },
            ["breadcrumb"] = new JsonObject { ["@id"] = $"{CanonicalUrl}#breadcrumb" }
        };

        if (string.IsNullOrWhiteSpace(CultureInfo.CurrentUICulture.Name) is false)
        {
            webPage["inLanguage"] = CultureInfo.CurrentUICulture.Name;
        }

        var bands = new JsonObject
        {
            ["@type"] = "ItemList",
            ["@id"] = $"{CanonicalUrl}#list",
            ["name"] = title,
            ["itemListElement"] = new JsonArray([.. Sections.Select((section, index) => (JsonNode?)new JsonObject
            {
                ["@type"] = "ListItem",
                ["position"] = index + 1,
                ["name"] = section.Title,
                ["url"] = $"{CanonicalUrl}#{section.Id}"
            })])
        };

        var breadcrumb = new JsonObject
        {
            ["@type"] = "BreadcrumbList",
            ["@id"] = $"{CanonicalUrl}#breadcrumb",
            ["itemListElement"] = new JsonArray(
                new JsonObject { ["@type"] = "ListItem", ["position"] = 1, ["name"] = Localizer[nameof(LandingStrings.Home)].Value, ["item"] = homeUrl },
                new JsonObject { ["@type"] = "ListItem", ["position"] = 2, ["name"] = title, ["item"] = CanonicalUrl })
        };

        return new JsonObject
        {
            ["@context"] = "https://schema.org",
            ["@graph"] = new JsonArray(webPage, bands, breadcrumb)
        }.ToJsonString();
    }

    /// <summary>The old home page's six values, the first three of them in its hero.</summary>
    private (string Icon, string Title, string Text)[] Values => field ??=
    [
        (BitIconName.Lock, Localizer[nameof(LandingStrings.AppHomePrivacyFirst)], Localizer[nameof(LandingStrings.AppHomeBitFabricNeverSeesYourCodeDataOr)]),
        (BitIconName.Savings, Localizer[nameof(LandingStrings.AppHomeCostOptimized)], Localizer[nameof(LandingStrings.AppHomeCostOptimizedText)]),
        (BitIconName.ThisPC, Localizer[nameof(LandingStrings.AppHomeYouOwnItAll)], Localizer[nameof(LandingStrings.AppHomeTheCodeTheServerAndYourUsersDataAre)]),
        (BitIconName.Permissions, Localizer[nameof(LandingStrings.AppHomeZeroLockIn)], Localizer[nameof(LandingStrings.AppHomeStandardOpenCodeThatRunsAnywhereKeep)]),
        (BitIconName.Rocket, Localizer[nameof(LandingStrings.AppHomeFullFeaturedFromDayOne)], Localizer[nameof(LandingStrings.AppHomeYouNeverStartFromAnEmptyProjectWhat)]),
        (BitIconName.People, Localizer[nameof(LandingStrings.AppHomeAProTeamOfAIAgents)], Localizer[nameof(LandingStrings.AppHomeAgentsThatWorkLikeASeasonedProduct)])
    ];

    [AutoInject] private IConfiguration configuration = default!;

    [AutoInject] private LandingAddresses addresses = default!;

    /// <summary>How many of the bands the page's first render draws in the browser.</summary>
    private const int FirstBands = 2;

    private bool areAllBandsShown;

    /// <summary>
    /// The bands the page draws now. All of them make a render of hundreds of components, which a phone running WebAssembly
    /// takes seconds over with the screen frozen, so the first render in the browser draws the first bands, more than a phone's
    /// screen holds, and the rest come right after the browser has painted them (See <see cref="ShowAllBands"/>). The
    /// prerendered page, which search engines read, has them all, and so does a page opened at a band's address, which has to
    /// be there to be scrolled to.
    /// </summary>
    private IEnumerable<AppHomeSection> ShownSections => areAllBandsShown || InPrerenderSession ? Sections : Sections.Take(FirstBands);

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        areAllBandsShown = new Uri(NavigationManager.Uri).Fragment.Length > 1;
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        await ShowAllBands();
    }

    private async Task ShowAllBands()
    {
        if (areAllBandsShown)
            return;

        // A timer rather than Task.Yield, which WebAssembly runs on before the browser has painted anything
        await Task.Delay(1);

        areAllBandsShown = true;
        StateHasChanged();
    }
    /// <summary>What the AI-DLC picture says, as a list.</summary>
    private (string Title, string? Text)[] AiDlcSteps => field ??=
    [
        (Localizer[nameof(LandingStrings.AppHomeAiDlcAsk)], Localizer[nameof(LandingStrings.AppHomeAiDlcAskText)]),
        (Localizer[nameof(LandingStrings.AppHomeAiDlcQuestions)], Localizer[nameof(LandingStrings.AppHomeAiDlcQuestionsText)]),
        (Localizer[nameof(LandingStrings.AppHomeAiDlcPlan)], Localizer[nameof(LandingStrings.AppHomeAiDlcPlanText)]),
        (Localizer[nameof(LandingStrings.AppHomeAiDlcDesign)], Localizer[nameof(LandingStrings.AppHomeAiDlcDesignText)]),
        (Localizer[nameof(LandingStrings.AppHomeAiDlcBuild)], Localizer[nameof(LandingStrings.AppHomeAiDlcBuildText)]),
        (Localizer[nameof(LandingStrings.AppHomeAiDlcTests)], Localizer[nameof(LandingStrings.AppHomeAiDlcTestsText)]),
        (Localizer[nameof(LandingStrings.AppHomeAiDlcReview)], Localizer[nameof(LandingStrings.AppHomeAiDlcReviewText)]),
        (Localizer[nameof(LandingStrings.AppHomeAiDlcReady)], Localizer[nameof(LandingStrings.AppHomeAiDlcReadyText)])
    ];

    /// <summary>What the going live picture says, as a list. It names no type of the pictures' library, so it's here before them.</summary>
    private (string Title, string? Text)[] GoingLiveSteps => field ??=
    [
        (Localizer[nameof(LandingStrings.AppHomeGoingLiveServed)], Localizer[nameof(LandingStrings.AppHomeGoingLiveServedText)]),
        (Localizer[nameof(LandingStrings.AppHomeGoingLiveOld)], null),
        (Localizer[nameof(LandingStrings.AppHomeGoingLiveData)], null),
        (Localizer[nameof(LandingStrings.AppHomeGoingLiveNew)], null),
        (Localizer[nameof(LandingStrings.AppHomeGoingLiveBoth)], null),
        (Localizer[nameof(LandingStrings.AppHomeGoingLiveGone)], null)
    ];

    /// <summary>What the protection picture says, as a list.</summary>
    private (string Title, string? Text)[] ProtectionSteps => field ??=
    [
        (Localizer[nameof(LandingStrings.AppHomeProtectionVisitors)], null),
        (Localizer[nameof(LandingStrings.AppHomeProtectionFront)], Localizer[nameof(LandingStrings.AppHomeProtectionFrontText)]),
        (Localizer[nameof(LandingStrings.AppHomeProtectionServer)], $"{Localizer[nameof(LandingStrings.AppHomeProtectionWebsite)]}, {Localizer[nameof(LandingStrings.AppHomeProtectionData)]}, {Localizer[nameof(LandingStrings.AppHomeProtectionDashboards)]}"),
        (Localizer[nameof(LandingStrings.AppHomeProtectionTeam)], null),
        (Localizer[nameof(LandingStrings.AppHomeProtectionStaff)], Localizer[nameof(LandingStrings.AppHomeProtectionStaffText)]),
        (Localizer[nameof(LandingStrings.AppHomeProtectionAnyone)], Localizer[nameof(LandingStrings.AppHomeProtectionAnyoneText)])
    ];

    /// <summary>The cards of each grid, by its first card's id, so a card's "More info" can hold the others' height.</summary>
    private readonly Dictionary<string, AppHomeCardGroup> cardGroups = [];

    private AppHomeCardGroup GroupOf(string firstCardId) =>
        cardGroups.TryGetValue(firstCardId, out var group) ? group : cardGroups[firstCardId] = new();

    /// <summary>A band's cards as one grid, or as two with its showcase between them, right after the card it names.</summary>
    private static IEnumerable<(AppHomeFeature[] Features, bool ShowcaseAfter)> GridsOf(AppHomeSection section)
    {
        var split = section.Showcase is { } showcase ? Array.FindIndex(section.Features, f => f.Id == showcase.After) + 1 : 0;

        if (split is 0)
        {
            yield return (section.Features, false);
            yield break;
        }

        yield return (section.Features[..split], true);

        if (split < section.Features.Length)
            yield return (section.Features[split..], false);
    }

    private AppHomeSection[] Sections => field ??=
    [
        new("platforms", Localizer[nameof(LandingStrings.AppHomeEveryPlatformFromOneProject)], Localizer[nameof(LandingStrings.AppHomeOneCodebaseBecomesYourAppsYour)],
        [
            new("apps", BitIconName.CellPhone, Localizer[nameof(LandingStrings.AppHomeAndroidIOSWindowsAndMacOS)], Localizer[nameof(LandingStrings.AppHomeRealAppsWithUnlimitedAccessToNative)], Explained: false),
            new("website", BitIconName.Globe, Localizer[nameof(LandingStrings.AppHomeAFastWebsiteSearchEnginesLove)], Localizer[nameof(LandingStrings.AppHomePagesThatOpenFastAndAreReadyFor)], More: "https://sales.bitfabric.co/"),
            new("admin-panel", BitIconName.BarChartVerticalFill, Localizer[nameof(LandingStrings.AppHomeAnAdminPanel)], Localizer[nameof(LandingStrings.AppHomeTheBackOfficeForYouAndYourTeamInThe)], More: AppHomeNumbers.AdminPanelDemoUrl),
            new("tenants", BitIconName.Org, Localizer[nameof(LandingStrings.AppHomeManyCompaniesOneApp)], Localizer[nameof(LandingStrings.AppHomeMultiTenantAndSaaSReady)]),
            new("gdpr", BitIconName.ShieldSolid, Localizer[nameof(LandingStrings.AppHomeGDPRFriendly)], Localizer[nameof(LandingStrings.AppHomeUsersChooseWhatTheyAllowDownload)]),
            new("offline", BitIconName.CloudDownload, Localizer[nameof(LandingStrings.AppHomeWorksOffline)], Localizer[nameof(LandingStrings.AppHomeItKeepsWorkingWithoutAConnectionAnd)]),
            new("force-update", BitIconName.Refresh, Localizer[nameof(LandingStrings.AppHomeForceUpdate)], Localizer[nameof(LandingStrings.AppHomeWhenAVersionHasToGoItsUsersUpdate)]),
            StatusNoticeFeature
        ]),
        new("identity", Localizer[nameof(LandingStrings.AppHomeACompleteIdentitySolutionInsideYourProject)], Localizer[nameof(LandingStrings.AppHomeNoIdentityProviderToPayAndYourUsers)],
        [
            new("social", BitIconName.People, Localizer[nameof(LandingStrings.AppHomeSocialSignIn)], Localizer[nameof(LandingStrings.AppHomeOneTapWithGoogleAppleMicrosoftAndThe)]),
            new("two-step", BitIconName.CellPhone, Localizer[nameof(LandingStrings.AppHomeTwoStepSignIn)], Localizer[nameof(LandingStrings.AppHomeACodeBySMSEmailOrAnAuthenticatorApp)]),
            // Magic links and quick sign-in are cards of their own, each with its film
            new("magic", BitIconName.Mail, Localizer[nameof(LandingStrings.AppHomeMagicLinks)], Localizer[nameof(LandingStrings.AppHomeMagicLinksText)]),
            new("quick-sign-in", BitIconName.Signin, Localizer[nameof(LandingStrings.AppHomeQuickSignIn)], Localizer[nameof(LandingStrings.AppHomeQuickSignInText)]),
            new("return-url", BitIconName.ReturnToSession, Localizer[nameof(LandingStrings.AppHomeBackOnTheSamePage)], Localizer[nameof(LandingStrings.AppHomeStartSigningInOnYourPhoneOpenThe)]),
            // Face ID and fingerprint are cards of their own, each with its film
            new("face-id", BitIconName.NUIFace, Localizer[nameof(LandingStrings.AppHomeFaceID)], Localizer[nameof(LandingStrings.AppHomeFaceIDText)]),
            new("fingerprint", BitIconName.Fingerprint, Localizer[nameof(LandingStrings.AppHomeFingerprint)], Localizer[nameof(LandingStrings.AppHomeFingerprintText)]),
            new("elevated", BitIconName.Lock, Localizer[nameof(LandingStrings.AppHomeElevatedSessions)], Localizer[nameof(LandingStrings.AppHomeBeforeSomethingSensitiveProveItSYou)]),
            new("privileged", BitIconName.Devices3, Localizer[nameof(LandingStrings.AppHomePrivilegedSessions)], Localizer[nameof(LandingStrings.AppHomeLimitHowManyDevicesAnAccountCanUseAt)]),
            new("accounts", BitIconName.Contact, Localizer[nameof(LandingStrings.AppHomeSeveralAccounts)], Localizer[nameof(LandingStrings.AppHomeSwitchBetweenAccountsWithoutSigning)]),
            new("groups", BitIconName.Permissions, Localizer[nameof(LandingStrings.AppHomeFeaturesByUserGroup)], Localizer[nameof(LandingStrings.AppHomeSensitiveFeaturesForAdminsNewOnesFor)]),
            new("ai-sign-in", BitIconName.Robot, Localizer[nameof(LandingStrings.AppHomeSignInFromYourAI)], Localizer[nameof(LandingStrings.AppHomeWithOAuth21TheAIYouUseEveryDayCan)]),
            // Single sign-on, reCAPTCHA, and the firewall with DDoS protection are three cards
            new("sso", BitIconName.ContactCard, Localizer[nameof(LandingStrings.AppHomeEnterpriseSingleSignOn)], Localizer[nameof(LandingStrings.AppHomeEnterpriseSingleSignOnText)]),
            new("recaptcha", BitIconName.Blocked2, "reCAPTCHA", Localizer[nameof(LandingStrings.AppHomeReCAPTCHAText)]),
            new("firewall", BitIconName.Shield, Localizer[nameof(LandingStrings.AppHomeFirewallAndDDoSProtection)], Localizer[nameof(LandingStrings.AppHomeFirewallAndDDoSProtectionText)])
        ]),
        new("assistant", Localizer[nameof(LandingStrings.AppHomeAnAIAssistantThatStaysOnTopic)], Localizer[nameof(LandingStrings.AppHomeItAnswersAboutYourAppAndNothingElse)],
        [
            new("focused", BitIconName.Chat, Localizer[nameof(LandingStrings.AppHomeFocused)], Localizer[nameof(LandingStrings.AppHomeOffTopicQuestionsArePolitelyTurned)]),
            new("device-support", BitIconName.CellPhone, Localizer[nameof(LandingStrings.AppHomeSupportThatKnowsTheDevice)], Localizer[nameof(LandingStrings.AppHomeHowToInstallTheAppOnEdgeOnWindowsIs)]),
            new("search-data", BitIconName.Search, Localizer[nameof(LandingStrings.AppHomeSearchesYourData)], Localizer[nameof(LandingStrings.AppHomeProductsOrdersAnythingInYourDatabase)]),
            new("images", BitIconName.Photo2, Localizer[nameof(LandingStrings.AppHomeSafeWithImages)], Localizer[nameof(LandingStrings.AppHomeItWritesTheirAltTextsAndTurns)]),
            new("handover", BitIconName.Contact, Localizer[nameof(LandingStrings.AppHomeHandsOverToAPerson)], Localizer[nameof(LandingStrings.AppHomeWhenItCanTHelpAHumanTakesOver)]),
            new("human-in-the-loop", BitIconName.Touch, Localizer[nameof(LandingStrings.AppHomeHumanInTheLoop)], Localizer[nameof(LandingStrings.AppHomeHumanInTheLoopText)]),
            new("voice", BitIconName.Microphone, Localizer[nameof(LandingStrings.AppHomeVoiceAndFiles)], Localizer[nameof(LandingStrings.AppHomeTextToSpeechSpeechToTextLiveVoiceAnd)]),
            new("brain", BitIconName.Settings, Localizer[nameof(LandingStrings.AppHomeABrainYouShape)], Localizer[nameof(LandingStrings.AppHomeChangeHowItBehavesFromInsideYourApp)]),
            new("agentic", BitIconName.Robot, Localizer[nameof(LandingStrings.AppHomeReadyForAIAgents)], Localizer[nameof(LandingStrings.AppHomeBuiltForAgenticAIWithMicrosoftAgent)]),
            new("mcp", BitIconName.PlugConnected, Localizer[nameof(LandingStrings.AppHomeMcpYourAppInsideTheirAI)], Localizer[nameof(LandingStrings.AppHomeMcpYourAppInsideTheirAIText)])
        ]),
        new("languages", Localizer[nameof(LandingStrings.AppHomeEveryLanguageBothDirectionsAnyTime)], Localizer[nameof(LandingStrings.AppHomeYourAppSpeaksToEachUserInTheirOwn)],
        [
            new("rtl", BitIconName.LocaleLanguage, Localizer[nameof(LandingStrings.AppHomeRightToLeftAndLeftToRight)], Localizer[nameof(LandingStrings.AppHomePersianAndArabicLookAsRightAsEnglish)]),
            new("time-zone", BitIconName.Clock, Localizer[nameof(LandingStrings.AppHomeTheTimeZoneTheUserPicks)], Localizer[nameof(LandingStrings.AppHomeSetInTheAppSMenuAndEveryDateAndTime)]),
            new("translator", BitIconName.Translate, Localizer[nameof(LandingStrings.AppHomeAnAITranslator)], Localizer[nameof(LandingStrings.AppHomeNewLanguagesTranslatedForYou)]),
            new("found", BitIconName.Search, Localizer[nameof(LandingStrings.AppHomeFoundInEveryLanguage)], Localizer[nameof(LandingStrings.AppHomeGoogleAndBingIndexEachLanguageSOwn)])
        ]),
        new("workbench", Localizer[nameof(LandingStrings.AppHomeDesignWithTheRealThing)], Localizer[nameof(LandingStrings.AppHomeTheWorkbenchShowsYourPagesOnSample)],
        [
            new("any-ai", BitIconName.Robot, Localizer[nameof(LandingStrings.AppHomeWorksWithAnyAI)], Localizer[nameof(LandingStrings.AppHomeNotTiedToOneCompanySDesignTool)]),
            new("real-components", BitIconName.Color, Localizer[nameof(LandingStrings.AppHomeRealComponents)], Localizer[nameof(LandingStrings.AppHomePagesAreDrawnWithTheComponentsTheApp)], More: AppHomeNumbers.WorkbenchDemoUrl),
            new("states", BitIconName.Devices3, Localizer[nameof(LandingStrings.AppHomeEveryStateEveryDevice)], Localizer[nameof(LandingStrings.AppHomePhonesTabletsAndDesktopsLightAndDark)], More: AppHomeNumbers.WorkbenchDemoUrl),
            // Side by side, store screenshots and flows are cards of their own
            new("side-by-side", BitIconName.Devices2, Localizer[nameof(LandingStrings.AppHomeSideBySideOnEveryDevice)], Localizer[nameof(LandingStrings.AppHomeSideBySideOnEveryDeviceText)], More: AppHomeNumbers.WorkbenchDemoUrl),
            new("screenshots", BitIconName.DesktopScreenshot, Localizer[nameof(LandingStrings.AppHomeStoreScreenshots)], Localizer[nameof(LandingStrings.AppHomeStoreScreenshotsText)]),
            new("flows", BitIconName.Flow, Localizer[nameof(LandingStrings.AppHomeFlowsBetweenYourPages)], Localizer[nameof(LandingStrings.AppHomeFlowsBetweenYourPagesText)], More: $"{AppHomeNumbers.WorkbenchDemoUrl}/boards/add-building"),
            // Shown live in the template's Workbench rather than in a film
            new("boards", BitIconName.ViewDashboard, Localizer[nameof(LandingStrings.AppHomeBoards)], Localizer[nameof(LandingStrings.AppHomeBoardsText)], Explained: false, Url: $"{AppHomeNumbers.WorkbenchDemoUrl}/boards"),
            new("progress", BitIconName.TaskList, Localizer[nameof(LandingStrings.AppHomeAProgressPage)], Localizer[nameof(LandingStrings.AppHomeAProgressPageText)], Explained: false, Url: $"{AppHomeNumbers.WorkbenchDemoUrl}/progress")
        ]),
        new("growth", Localizer[nameof(LandingStrings.AppHomeGrowKeepAndEarn)], Localizer[nameof(LandingStrings.AppHomeWhatBringsUsersBackIsAlreadyWiredIn)],
        [
            new("review", BitIconName.FavoriteStar, Localizer[nameof(LandingStrings.AppHomeStoreReviews)], Localizer[nameof(LandingStrings.AppHomeAskForARatingInsideTheAppAtTheRight)]),
            new("messages", BitIconName.Mail, Localizer[nameof(LandingStrings.AppHomeEmailAndSMS)], Localizer[nameof(LandingStrings.AppHomeSendThemFromYourOwnApp)]),
            new("push", BitIconName.Ringer, Localizer[nameof(LandingStrings.NewProjectPush)], Localizer[nameof(LandingStrings.AppHomeFreeOfChargeOnTheWebAndroidIOSAnd)]),
            new("links", BitIconName.Link, Localizer[nameof(LandingStrings.AppHomeUniversalLinksAndAppLinks)], Localizer[nameof(LandingStrings.AppHomeALinkOpensInTheAppWhenItIsInstalled)]),
            new("ads", BitIconName.Money, Localizer[nameof(LandingStrings.AppHomeRewardedAds)], Localizer[nameof(LandingStrings.AppHomeLetUsersEarnSomethingByWatchingAnAd)]),
            new("payments", BitIconName.PaymentCard, Localizer[nameof(LandingStrings.AppHomePayments)], Localizer[nameof(LandingStrings.AppHomeDayOnePaymentsText)])
        ]),
        new("admin", Localizer[nameof(LandingStrings.AppHomeAnAdminPanelThatKeepsUp)], Localizer[nameof(LandingStrings.AppHomeForThePeopleWhoRunTheBusinessEvery)],
        [
            new("live-dashboard", BitIconName.BarChartVerticalFill, Localizer[nameof(LandingStrings.AppHomeALiveDashboard)], Localizer[nameof(LandingStrings.AppHomeNumbersUpdateByThemselvesAsThings)]),
            new("feature-switches", BitIconName.PowerButton, Localizer[nameof(LandingStrings.AppHomeSwitchFeaturesOff)], Localizer[nameof(LandingStrings.AppHomeSwitchFeaturesOffText)], Note: FeatureSwitchesNote),
            new("concurrency", BitIconName.People, Localizer[nameof(LandingStrings.AppHomeNoLostChanges)], Localizer[nameof(LandingStrings.AppHomeWhenTwoPeopleEditTheSameThingThe)]),
            new("database", BitIconName.Database, Localizer[nameof(LandingStrings.AppHomeYourChoiceOfDatabase)], Localizer[nameof(LandingStrings.AppHomeSQLServerPostgreSQLMySQLOrSQLite)], Note: DatabaseNote)
        ]),
        new("windows", Localizer[nameof(LandingStrings.AppHomeAWindowsAppForTheCounterToo)], Localizer[nameof(LandingStrings.AppHomeOneFileToRunAndItKeepsItselfUpToDate)],
        [
            new("portable", BitIconName.WindowsLogo, Localizer[nameof(LandingStrings.AppHomePortable)], Localizer[nameof(LandingStrings.AppHomeNoInstallerNeededAndItRunsOnWindows7)]),
            new("updates", BitIconName.Sync, Localizer[nameof(LandingStrings.AppHomeUpdatesItself)], Localizer[nameof(LandingStrings.AppHomeEveryUserGetsTheLatestVersionWithout)]),
            new("kiosk", BitIconName.TVMonitor, Localizer[nameof(LandingStrings.AppHomeKioskMode)], Localizer[nameof(LandingStrings.AppHomeOnlyYourAppOnTheScreenForShops)])
        ]),
        new("batteries", Localizer[nameof(LandingStrings.AppHomeBatteriesIncluded)], Localizer[nameof(LandingStrings.AppHomeThePartsOfAnAppNobodyWantsToBuild)],
        [
            new("components", BitIconName.Puzzle, Localizer[nameof(LandingStrings.AppHome100Components)], Localizer[nameof(LandingStrings.AppHomeDataGridSchedulerChartsRichText)]),
            new("image-editor", BitIconName.Photo2, Localizer[nameof(LandingStrings.AppHomeImageEditor)], Localizer[nameof(LandingStrings.AppHomeCropResizeAndDrawOnImagesInTheApp)]),
            new("scanner", BitIconName.QRCode, Localizer[nameof(LandingStrings.AppHomeBarcodeScanner)], Localizer[nameof(LandingStrings.AppHomeScanQRCodesAndBarcodesWithTheCamera)]),
            // Right after the barcode scanner, so a reader doesn't take the components for all the app can use (2026-11-27)
            new("libraries", BitIconName.Library, Localizer[nameof(LandingStrings.AppHomeAnyLibraryYouNeed)], Localizer[nameof(LandingStrings.AppHomeAnyLibraryYouNeedText)], Explained: false, Details: LibrariesDetails),
            new("rebrand", BitIconName.Color, Localizer[nameof(LandingStrings.AppHomeRebrand)], Localizer[nameof(LandingStrings.AppHomeShowTheAIASiteOrADesignYouLikeAnd)]),
            new("port", BitIconName.Forward, Localizer[nameof(LandingStrings.AppHomePort)], Localizer[nameof(LandingStrings.AppHomeBringAnAppYouAlreadyHaveOverFeature)]),
            new("deploy", BitIconName.Rocket, Localizer[nameof(LandingStrings.AppHomeDeploy)], Localizer[nameof(LandingStrings.AppHomeToYourOwnServerEasilyAndSecurelyAtA)]),
            new("troubleshoot", BitIconName.Repair, Localizer[nameof(LandingStrings.AppHomeTroubleshoot)], Localizer[nameof(LandingStrings.AppHomeTellYourAIWhatWentWrongOnTheLiveApp)]),
            new("dev-mcp", BitIconName.PlugConnected, Localizer[nameof(LandingStrings.AppHomeYourAILooksIntoTheLiveApp)], Localizer[nameof(LandingStrings.AppHomeYourAILooksIntoTheLiveAppText)]),
            new("ai-dlc", BitIconName.TestBeaker, Localizer[nameof(LandingStrings.AppHomeAIDLC)], Localizer[nameof(LandingStrings.AppHomeTheAIWorksLikeATeamOfExperienced2)]),
            // Its Learn more, on the card and at its film's end, opens bit platform's monthly Pulse, where the improvements are counted (2026-12-01)
            new("up-to-date", BitIconName.PostUpdate, Localizer[nameof(LandingStrings.AppHomeAlwaysUpToDate)], Localizer[nameof(LandingStrings.AppHomeOurTeamMakes500ImprovementsAMonthOn)], More: AppHomeNumbers.ImprovementsUrl)
        ], Localizer[nameof(LandingStrings.AppHomeSeeEveryComponent)], "https://blazorui.bitplatform.dev",
        // After the image editor, the barcode scanner and any library, so the Accordion closes the components (2026-11-11, 2026-11-27)
        new("libraries", Localizer[nameof(LandingStrings.AppHomeShowcaseTitle)], Localizer[nameof(LandingStrings.AppHomeShowcaseIntro)],
        [
            new("data-grid", BitIconName.Table, Localizer[nameof(LandingStrings.AppHomeDataGrid)], Localizer[nameof(LandingStrings.AppHomeDataGridText)], Url: "https://blazorui.bitplatform.dev/components/datagrid#example2"),
            new("full-calendar", BitIconName.Calendar, Localizer[nameof(LandingStrings.AppHomeFullCalendar)], Localizer[nameof(LandingStrings.AppHomeFullCalendarText)], Url: "https://blazorui.bitplatform.dev/components/fullcalendar#example1"),
            new("map", BitIconName.MapPin, Localizer[nameof(LandingStrings.AppHomeMap)], Localizer[nameof(LandingStrings.AppHomeMapText)], Url: "https://blazorui.bitplatform.dev/components/map#example2"),
            new("pdf-viewer", BitIconName.PDF, Localizer[nameof(LandingStrings.AppHomePdfViewer)], Localizer[nameof(LandingStrings.AppHomePdfViewerText)], Url: "https://blazorui.bitplatform.dev/components/pdfviewer#example1"),
            new("charts", BitIconName.PieDouble, Localizer[nameof(LandingStrings.AppHomeCharts)], Localizer[nameof(LandingStrings.AppHomeChartsText)], Url: "https://blazorui.bitplatform.dev/components/chart#pie-pie"),
            new("file-upload", BitIconName.CloudUpload, Localizer[nameof(LandingStrings.AppHomeFileUpload)], Localizer[nameof(LandingStrings.AppHomeFileUploadText)], Url: "https://blazorui.bitplatform.dev/components/fileupload#example16"),
            new("resource-timeline", BitIconName.TimelineMatrixView, Localizer[nameof(LandingStrings.AppHomeResourceTimeline)], Localizer[nameof(LandingStrings.AppHomeAndManyOtherComponents)], Url: "https://blazorui.bitplatform.dev/components/resourcetimeline#example10")
        ],
        // A visitor opening a component's demo learns that their AI puts it in, in their own app's look (the founder, 2026-11-29)
        Localizer[nameof(LandingStrings.AppHomeShowcaseYourAIAddsThem)])),
        new("fast", Localizer[nameof(LandingStrings.AppHomeFastAndWatchedOver)], Localizer[nameof(LandingStrings.AppHomeLowerCostsFasterPagesAndErrorsYou)],
        [
            new("caching", BitIconName.SpeedHigh, Localizer[nameof(LandingStrings.AppHomeCaching)], Localizer[nameof(LandingStrings.AppHomePagesFilesAndDataServedFromCloseTo)]),
            new("telemetry", BitIconName.Health, Localizer[nameof(LandingStrings.AppHomeTelemetry)], Localizer[nameof(LandingStrings.AppHomeErrorsCaughtAndReportedWithSmart)]),
            new("zero-downtime", BitIconName.Rocket, Localizer[nameof(LandingStrings.AppHomeZeroDowntimeDeployment)], Localizer[nameof(LandingStrings.AppHomeNewVersionsGoLiveWhileYourUsersKeep)])
        ]),
        new("watch", Localizer[nameof(LandingStrings.AppHomeWeWatchOverItOnceItSLive)], Localizer[nameof(LandingStrings.AppHomeBitFabricKeepsAnEyeOnYourLiveAppAnd)],
        [
            new("health", BitIconName.Heart, Localizer[nameof(LandingStrings.AppHomeHealthMonitoring)], Localizer[nameof(LandingStrings.AppHomeTheDatabaseEmailSMSAndTheRestChecked)]),
            // The app's other sites, read from its own health check
            new("websites", BitIconName.Website, Localizer[nameof(LandingStrings.AppHomeEverythingYouRunEvenAWordPressBlog)], Localizer[nameof(LandingStrings.AppHomeListYourLandingPageBlogAndDocsIn)]),
            // The SPF and DMARC of the domain the app sends from, read from its own health check
            new("email-delivery", BitIconName.MailCheck, Localizer[nameof(LandingStrings.AppHomeEmailThatReachesTheInbox)], Localizer[nameof(LandingStrings.AppHomeYourDomainSSPFAndDMARCChecked)]),
            new("security-scan", BitIconName.Shield, Localizer[nameof(LandingStrings.AppHomeSecurityScanner)], Localizer[nameof(LandingStrings.AppHomeAdminPagesLeftOpenDefaultPasswords)]),
            new("performance-scan", BitIconName.Stopwatch, Localizer[nameof(LandingStrings.AppHomePerformanceScanner)], Localizer[nameof(LandingStrings.AppHomeHowFastYourPagesOpenWithAFixYourAI)]),
            new("seo-scan", BitIconName.Search, Localizer[nameof(LandingStrings.AppHomeSEOScanner)], Localizer[nameof(LandingStrings.AppHomeWhatKeepsYourPagesOutOfGoogleAndBing)]),
            new("accessibility-scan", BitIconName.AccessibilityChecker, Localizer[nameof(LandingStrings.AppHomeAccessibilityScanner)], Localizer[nameof(LandingStrings.AppHomeWhetherEveryoneCanUseYourAppScreen)]),
            new("status-page", BitIconName.SyncStatus, Localizer[nameof(LandingStrings.AppHomeAStatusPage)], Localizer[nameof(LandingStrings.AppHomeOnYourOwnDomainSoYourCustomersSee)], More: AppHomeNumbers.DemoStatusPageUrl),
            // Its demo is the Admin panel demo's status page on bit platform's own domain; Crysta's is named without a link until it's live (2026-12-15)
            new("white-label", BitIconName.Color, Localizer[nameof(LandingStrings.AppHomeWhiteLabel)], Localizer[nameof(LandingStrings.AppHomeWhiteLabelText)], Explained: false, Url: AppHomeNumbers.WhiteLabelDemoUrl, Details: WhiteLabelDetails),
            // The app's own notice reads the status page from bit Fabric, not from the app's server, so it speaks while that server is down
            new("status-notice", BitIconName.Megaphone, Localizer[nameof(LandingStrings.AppHomeYourAppTellsItsUsersWhenItSDown)], Localizer[nameof(LandingStrings.AppHomeEvenWithYourServerCompletelyDown)], More: AppHomeNumbers.DemoStatusPageUrl),
            // No "New" tag, as everything here is
            new("alerts", BitIconName.Ringer, Localizer[nameof(LandingStrings.AppHomeAlertsInSlackTeamsAndDiscord)], Localizer[nameof(LandingStrings.AppHomeYourTeamHearsItWhereItAlreadyTalks)])
        ],
        // When the scanners run
        Note: Localizer[nameof(LandingStrings.AppHomeBitFabricSeesEveryNewDeploymentOfYours)]),
        new("agents", Localizer[nameof(LandingStrings.AppHomeWorksWithEveryAgentOnEveryComputer)], Localizer[nameof(LandingStrings.AppHomeBringTheAIYouAlreadyPayFor)],
        [
            new("agents", BitIconName.Robot, Localizer[nameof(LandingStrings.AppHomeGitHubCopilotClaudeGemini)], Localizer[nameof(LandingStrings.AppHomeOrAModelRunningOnYourOwnComputer2)]),
            new("os", BitIconName.ThisPC, Localizer[nameof(LandingStrings.AppHomeMacOSWindowsAndLinux)], Localizer[nameof(LandingStrings.AppHomeBuildOnWhicheverComputerYouHave)], Note: ComputersNote)
        ],
        // What each agent reads in the project, and a page for each
        LinkText: Localizer[nameof(LandingStrings.ForSeeEveryAgent)], LinkUrl: LandingCultures.GetCurrentCultureUrl(LandingRoutes.For))
    ];

    private AppHomeNote FeatureSwitchesNote => field ??= new(
        Localizer[nameof(LandingStrings.AppHomeSwitchFeaturesOffLead)],
        [
            (Localizer[nameof(LandingStrings.AppSettingAiChat)], Localizer[nameof(LandingStrings.AppHomeSwitchAiChatDetail)]),
            (Localizer[nameof(LandingStrings.AppSettingVoiceCalls)], Localizer[nameof(LandingStrings.AppHomeSwitchVoiceCallsDetail)]),
            (Localizer[nameof(LandingStrings.AppHomeSwitchSignUp)], Localizer[nameof(LandingStrings.AppHomeSwitchSignUpDetail)]),
            (Localizer[nameof(LandingStrings.AppHomeSwitchBirthDateAndGender)], Localizer[nameof(LandingStrings.AppHomeSwitchBirthDateAndGenderDetail)])
        ],
        Localizer[nameof(LandingStrings.AppHomeSwitchFeaturesOffAfter)]);

    /// <summary>A few lines rather than a film.</summary>
    private AppHomeNote DatabaseNote => field ??= new(
        Localizer[nameof(LandingStrings.AppHomeYourAppComesWithPostgreSQLFastProven)],
        [],
        Localizer[nameof(LandingStrings.AppHomeIfAClientOfYoursWantsAnotherDatabase)]);

    /// <summary>
    /// The libraries card's "More info": why the project takes each language, never .NET alone (bitfabric-internal/specs/product.md,
    /// Decisions, 2026-11-29): the UI runs in the browser and in the apps' WebView, so HTML, CSS, JavaScript and C# .NET (through
    /// WebAssembly in the browser) work there, and outside it the code runs natively, so Android's and Apple's own libraries work
    /// too. Then what it already runs (its own JavaScript, app.js; Firebase's native Android library through
    /// Xamarin.Firebase.Messaging, a binding library), and where each language's libraries come from: NuGet, npm, Maven through an
    /// AndroidMavenLibrary item in a binding project, and for Objective-C and Swift a binding library or Native Library Interop, as
    /// no package manager installs them straight.
    /// </summary>
    private AppHomeNote LibrariesDetails => field ??= new(
        Localizer[nameof(LandingStrings.AppHomeAnyLibraryLead)],
        [
            ("C# .NET", Localizer[nameof(LandingStrings.AppHomeAnyLibraryCSharp)]),
            ("JavaScript", Localizer[nameof(LandingStrings.AppHomeAnyLibraryJavaScript)]),
            ("Java, Kotlin", Localizer[nameof(LandingStrings.AppHomeAnyLibraryJavaAndKotlin)]),
            ("Objective-C, Swift", Localizer[nameof(LandingStrings.AppHomeAnyLibraryObjectiveC)])
        ],
        Localizer[nameof(LandingStrings.AppHomeAddingALibraryTakesALittleSetup)]);

    /// <summary>The white-labeling card's "More info": what a team sets once, and the status pages that show it.</summary>
    private AppHomeNote WhiteLabelDetails => field ??= new(
        Localizer[nameof(LandingStrings.AppHomeWhiteLabelLead)],
        [
            (new Uri(AppHomeNumbers.WhiteLabelDemoUrl).Host, Localizer[nameof(LandingStrings.AppHomeWhiteLabelDemo)]),
            ("Crysta", Localizer[nameof(LandingStrings.AppHomeWhiteLabelCrysta)])
        ]);

    /// <summary>Which apps each computer runs while you build, and that the pipeline builds them all anyway.</summary>
    private AppHomeNote ComputersNote => field ??= new(
        Localizer[nameof(LandingStrings.AppHomeBuildOnWhicheverComputerYouHaveWhile)],
        [
            ("Windows", Localizer[nameof(LandingStrings.AppHomeAndroidWindowsAndTheWeb)]),
            ("macOS", Localizer[nameof(LandingStrings.AppHomeAndroidIOSMacOSAndTheWeb)]),
            ("Linux", Localizer[nameof(LandingStrings.AppHomeAndroidAndTheWeb)])
        ],
        Localizer[nameof(LandingStrings.AppHomeThatSOnlyForTryingThemAsYouBuildYou)]);

    /// <summary>The landing page's scores, as the samples on landingpage.bitplatform.dev get them on a phone.</summary>
    private string[] Scores => field ??= [Localizer[nameof(LandingStrings.AppHomePerformance)], Localizer[nameof(LandingStrings.Accessibility)], Localizer[nameof(LandingStrings.AppHomeBestPractices)], Localizer[nameof(LandingStrings.AppHomeSEO)]];

    private (string Name, string Text, string Url)[] Customers => field ??=
    [
        ("Rigid Robotics", Localizer[nameof(LandingStrings.AppHomeAnIoTAndMachineLearningPlatformFor)], "https://rigidrobotics.com/"),
        ("Antargyan", Localizer[nameof(LandingStrings.AppHomeAppsForMoreThan500000Students)], "https://www.antargyan.ai/"),
        ("SCA", Localizer[nameof(LandingStrings.AppHomeAppsForDrivers)], "https://www.sca.com/en/"),
        ("CrystaCode.ai", Localizer[nameof(LandingStrings.AppHomeEveryAppItBuildsAgentStudioAmongThem)], "https://crystacode.ai/agent-studio")
    ];

    /// <summary>
    /// bit Fabric itself first, then the bit platform team's demos built on the same template.
    /// bit Fabric's store links aren't known yet, so those buttons lead nowhere in the design. Its web app and Windows app are
    /// this environment's (2026-11-10): Production's on app.bitfabric.co, Test's on Test. The admin panel's iOS app is
    /// its macOS one too.
    /// </summary>
    private AppHomeTry[] Tries => field ??=
    [
        new("bit Fabric", Localizer[nameof(LandingStrings.AppHomeBitFabricItselfIsBuiltWithBitFabric)],
            [(Localizer[nameof(LandingStrings.AppHomeWeb)], addresses.App.ToString()), ("Android", null), ("iOS", null), ("Windows", configuration["WindowsDownloadUrl"]), ("macOS", null)]),
        new(Localizer[nameof(LandingStrings.AppHomeAdminPanelDemo)], Localizer[nameof(LandingStrings.AppHomeABackOfficeBuiltOnTheSameTemplateA)],
            [(Localizer[nameof(LandingStrings.AppHomeWeb)], AppHomeNumbers.AdminPanelDemoUrl),
             ("Android", "https://play.google.com/store/apps/details?id=com.bitplatform.AdminPanel.Template"),
             ("iOS", "https://apps.apple.com/app/bit-adminpanel/id6450611349"),
             ("Windows", "https://windows-adminpanel.bitfabric.co/AdminPanel.Client.Windows-win-Setup.exe"),
             ("macOS", "https://apps.apple.com/app/bit-adminpanel/id6450611349")]),
        new(Localizer[nameof(LandingStrings.AppHomeSalesDemo)], Localizer[nameof(LandingStrings.AppHomeAShopBuiltOnTheSameTemplateProduct)],
            [(Localizer[nameof(LandingStrings.AppHomeWeb)], "https://sales.bitfabric.co/")])
    ];
}
