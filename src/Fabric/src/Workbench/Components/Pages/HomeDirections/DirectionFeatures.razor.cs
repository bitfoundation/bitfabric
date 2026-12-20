using Bit.Fabric.LandingPage.Client.Components.Pages.Home;

namespace Bit.Fabric.Workbench.Components.Pages.HomeDirections;

public partial class DirectionFeatures
{
    /// <summary>The app's home page's eight (HomePage.DayOne), in its words and with its films.</summary>
    private AppHomeFeature[] DayOne =>
    [
        new("website", BitIconName.Globe, LandingLocalizer[nameof(LandingStrings.AppHomeAFastWebsiteSearchEnginesLove)], LandingLocalizer[nameof(LandingStrings.AppHomePagesThatOpenFastAndAreReadyFor)]),
        new("two-step", BitIconName.Fingerprint, LandingLocalizer[nameof(LandingStrings.AppHomeDayOneIdentity)], LandingLocalizer[nameof(LandingStrings.AppHomeDayOneIdentityText)]),
        new("tenants", BitIconName.Org, LandingLocalizer[nameof(LandingStrings.AppHomeManyCompaniesOneApp)], LandingLocalizer[nameof(LandingStrings.AppHomeDayOneTenantsText)]),
        new("admin-panel", BitIconName.BarChartVerticalFill, LandingLocalizer[nameof(LandingStrings.NewProjectSummaryLiveDashboard)], LandingLocalizer[nameof(LandingStrings.AppHomeTheBackOfficeForYouAndYourTeamInThe)]),
        new("focused", BitIconName.Chat, LandingLocalizer[nameof(LandingStrings.AppHomeDayOneAssistant)], LandingLocalizer[nameof(LandingStrings.AppHomeDayOneAssistantText)]),
        new("rtl", BitIconName.LocaleLanguage, LandingLocalizer[nameof(LandingStrings.AppHomeDayOneLanguages)], LandingLocalizer[nameof(LandingStrings.AppHomeDayOneLanguagesText)]),
        new("offline", BitIconName.CloudDownload, LandingLocalizer[nameof(LandingStrings.AppHomeWorksOffline)], LandingLocalizer[nameof(LandingStrings.AppHomeItKeepsWorkingWithoutAConnectionAnd)]),
        new("gdpr", BitIconName.ShieldSolid, LandingLocalizer[nameof(LandingStrings.AppHomeGDPRFriendly)], LandingLocalizer[nameof(LandingStrings.AppHomeUsersChooseWhatTheyAllowDownload)])
    ];
}
