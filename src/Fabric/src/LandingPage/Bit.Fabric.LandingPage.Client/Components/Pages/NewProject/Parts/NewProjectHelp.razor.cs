using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;

/// <summary>
/// The side panel behind every "Help me choose": what the question means in plain words, our advice, the prompts that change
/// the answer later, the live demos and the common questions. Its content is written for someone who has never set up a
/// project: what the choice means for their product, never how the template implements it.
/// </summary>
public partial class NewProjectHelp
{
    private sealed record HelpContent(string Title,
                                      string? Lead,
                                      string? Advice,
                                      IReadOnlyList<string> Later,
                                      IReadOnlyList<(string Text, string Url)> Demos,
                                      IReadOnlyList<(string Question, string Answer)> Faq,
                                      string? LaterNote = null);

    /// <summary>
    /// The free space the project takes with no native app set up, the same the summary shows until the visitor picks one, so
    /// the page names one number for it (bitfabric-internal/specs/getting-started.md).
    /// </summary>
    private int WebOnlyDiskGb => (Answers with { PickedDevices = [] }).DiskGb;

    private void Close(bool isOpen)
    {
        if (isOpen is false)
        {
            Store.OpenHelp(null);
        }
    }

    private HelpContent? Content(string? topic) => topic switch
    {
        NewProjectHelpTopics.Name => new(
            Localizer[nameof(LandingStrings.NewProjectHelpNameTitle)],
            Localizer[nameof(LandingStrings.NewProjectHelpNameLead)],
            Localizer[nameof(LandingStrings.NewProjectHelpNameAdvice)],
            [Localizer[nameof(LandingStrings.NewProjectHelpNameLater)]],
            [],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqRename)], Localizer[nameof(LandingStrings.NewProjectFaqRenameAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqEnglishLetters)], Localizer[nameof(LandingStrings.NewProjectFaqEnglishLettersAnswer)])
            ]),

        NewProjectHelpTopics.Goal => new(
            Localizer[nameof(LandingStrings.NewProjectHelpGoalTitle)],
            Localizer[nameof(LandingStrings.NewProjectHelpGoalLead)],
            Localizer[nameof(LandingStrings.NewProjectHelpGoalAdvice)],
            [Localizer[nameof(LandingStrings.NewProjectHelpGoalLater)]],
            [(Localizer[nameof(LandingStrings.NewProjectDemoSamplePages)], "https://todo.bitfabric.co/todo")],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqTryToReal)], Localizer[nameof(LandingStrings.NewProjectFaqTryToRealAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqRealInstallsMore)], Localizer[nameof(LandingStrings.NewProjectFaqRealInstallsMoreAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqGoalCost)], Localizer[nameof(LandingStrings.NewProjectFaqGoalCostAnswer)])
            ]),

        NewProjectHelpTopics.Start => new(
            Localizer[nameof(LandingStrings.NewProjectHelpStartTitle)],
            Localizer[nameof(LandingStrings.NewProjectHelpStartLead)],
            Localizer[nameof(LandingStrings.NewProjectHelpStartAdvice)],
            [Localizer[nameof(LandingStrings.NewProjectHelpStartLater)]],
            [(Localizer[nameof(LandingStrings.NewProjectDemoAdminPanel)], "https://adminpanel.bitfabric.co/dashboard"), (Localizer[nameof(LandingStrings.NewProjectDemoStore)], "https://sales.bitfabric.co")],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqAdminPanel)], Localizer[nameof(LandingStrings.NewProjectFaqAdminPanelAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqStore)], Localizer[nameof(LandingStrings.NewProjectStartStoreText)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqBoth)], Localizer[nameof(LandingStrings.NewProjectFaqBothAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqCodeMine)], Localizer[nameof(LandingStrings.NewProjectFaqCodeMineAnswer)])
            ]),

        NewProjectHelpTopics.Customers => new(
            Localizer[nameof(LandingStrings.NewProjectCustomersMany)],
            Localizer[nameof(LandingStrings.NewProjectHelpCustomersLead)],
            Localizer[nameof(LandingStrings.NewProjectHelpCustomersAdvice)],
            [Localizer[nameof(LandingStrings.NewProjectHelpCustomersLater)]],
            [(Localizer[nameof(LandingStrings.NewProjectDemoTenants)], "https://adminpanel.bitfabric.co/dashboard"), .. AppHomeNumbers.WhiteLabelStores.Select(store => (store.Name, store.Url))],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqTryDemo)], Localizer[nameof(LandingStrings.NewProjectFaqTryDemoAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqDataApart)], Localizer[nameof(LandingStrings.NewProjectFaqDataApartAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqCustomersLater)], Localizer[nameof(LandingStrings.NewProjectFaqCustomersLaterAnswer)])
            ]),

        NewProjectHelpTopics.Features => new(
            Localizer[nameof(LandingStrings.NewProjectHelpFeaturesTitle)],
            Localizer[nameof(LandingStrings.NewProjectHelpFeaturesLead)],
            Localizer[nameof(LandingStrings.NewProjectHelpFeaturesAdvice)],
            [Localizer[nameof(LandingStrings.NewProjectHelpFeaturesLater)]],
            [],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqAssistantCost)], Localizer[nameof(LandingStrings.NewProjectFaqAssistantCostAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqAssistantNotBuilder)], Localizer[nameof(LandingStrings.NewProjectFaqAssistantNotBuilderAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqPushCost)], Localizer[nameof(LandingStrings.NewProjectFaqPushCostAnswer)])
            ]),

        NewProjectHelpTopics.Offline => new(
            Localizer[nameof(LandingStrings.NewProjectHelpOfflineTitle)],
            Localizer[nameof(LandingStrings.NewProjectHelpOfflineLead)],
            Localizer[nameof(LandingStrings.NewProjectHelpOfflineAdvice)],
            [Localizer[nameof(LandingStrings.NewProjectHelpOfflineLater)]],
            [(Localizer[nameof(LandingStrings.NewProjectDemoOffline)], "https://todo-offline.bitfabric.co")],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqOfflineSync)], Localizer[nameof(LandingStrings.NewProjectFaqOfflineSyncAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqOfflineConflict)], Localizer[nameof(LandingStrings.NewProjectFaqOfflineConflictAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqOfflineSize)], Localizer[nameof(LandingStrings.NewProjectFaqOfflineSizeAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqOfflineLater)], Localizer[nameof(LandingStrings.NewProjectFaqOfflineLaterAnswer)])
            ]),

        NewProjectHelpTopics.Errors => new(
            Localizer[nameof(LandingStrings.NewProjectHelpErrorsTitle)],
            Localizer[nameof(LandingStrings.NewProjectHelpErrorsLead)],
            Localizer[nameof(LandingStrings.NewProjectHelpErrorsAdvice)],
            [Localizer[nameof(LandingStrings.NewProjectHelpErrorsLater)]],
            [],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqErrorsCost)], Localizer[nameof(LandingStrings.NewProjectFaqErrorsCostAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqErrorsAccount)], Localizer[nameof(LandingStrings.NewProjectFaqErrorsAccountAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqErrorsLater)], Localizer[nameof(LandingStrings.NewProjectFaqErrorsLaterAnswer)])
            ]),

        NewProjectHelpTopics.Look => new(
            Localizer[nameof(LandingStrings.NewProjectHelpLookTitle)],
            Localizer[nameof(LandingStrings.NewProjectHelpLookLead)],
            Localizer[nameof(LandingStrings.NewProjectHelpLookAdvice)],
            [Localizer[nameof(LandingStrings.NewProjectHelpLookLater)], Localizer[nameof(LandingStrings.NewProjectHelpLookLaterSite)]],
            [],
            [],
            Localizer[nameof(LandingStrings.NewProjectHelpLookLaterAnySite)]),

        NewProjectHelpTopics.Devices => new(
            Localizer[nameof(LandingStrings.NewProjectHelpDevicesTitle)],
            Localizer[nameof(LandingStrings.NewProjectHelpDevicesLead)],
            Localizer[nameof(LandingStrings.NewProjectHelpDevicesAdvice)],
            [Localizer[nameof(LandingStrings.NewProjectHelpDevicesLater)]],
            [],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqPhone)], Localizer[nameof(LandingStrings.NewProjectFaqPhoneAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqLoseApps)], Localizer[nameof(LandingStrings.NewProjectFaqLoseAppsAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqIphoneOnWindows)], Localizer[nameof(LandingStrings.NewProjectFaqIphoneOnWindowsAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqAndroidNeeds)], Localizer[nameof(LandingStrings.NewProjectFaqAndroidNeedsAnswer)])
            ]),

        NewProjectHelpTopics.Database => new(
            Localizer[nameof(LandingStrings.NewProjectHelpDatabaseTitle)],
            Localizer[nameof(LandingStrings.NewProjectHelpDatabaseLead)],
            Localizer[nameof(LandingStrings.NewProjectHelpDatabaseAdvice)],
            [Localizer[nameof(LandingStrings.NewProjectHelpDatabaseLater)]],
            [],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqInstallDatabase)], Localizer[nameof(LandingStrings.NewProjectFaqInstallDatabaseAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqSqlServer)], Localizer[nameof(LandingStrings.NewProjectFaqSqlServerAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqMySql)], Localizer[nameof(LandingStrings.NewProjectMySqlLicense)])
            ]),

        NewProjectHelpTopics.GitHub => new(
            Localizer[nameof(LandingStrings.NewProjectHelpGitHubTitle)],
            Localizer[nameof(LandingStrings.NewProjectHelpGitHubLead)],
            Localizer[nameof(LandingStrings.NewProjectHelpGitHubAdvice)],
            [Localizer[nameof(LandingStrings.NewProjectHelpGitHubLater)]],
            [],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqWhoSeesCode)], Localizer[nameof(LandingStrings.NewProjectFaqWhoSeesCodeAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqGitLab)], Localizer[nameof(LandingStrings.NewProjectFaqGitLabAnswer)])
            ]),

        NewProjectHelpTopics.Line => new(
            Localizer[nameof(LandingStrings.NewProjectHelpLineTitle)],
            Localizer[nameof(LandingStrings.NewProjectHelpLineLead)],
            null,
            [],
            [],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqLineSafe)], Localizer[nameof(LandingStrings.NewProjectFaqLineSafeAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqLineChanges)], Localizer[nameof(LandingStrings.NewProjectFaqLineChangesAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqLineAdmin)], Localizer[nameof(LandingStrings.NewProjectFaqLineAdminAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqLineFails)], Localizer[nameof(LandingStrings.NewProjectFaqLineFailsAnswer)])
            ]),

        NewProjectHelpTopics.General => new(
            Localizer[nameof(LandingStrings.NewProjectHelpGeneralTitle)],
            null,
            null,
            [],
            [],
            [
                (Localizer[nameof(LandingStrings.NewProjectFaqCode)], Localizer[nameof(LandingStrings.NewProjectFaqCodeAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqAccount)], Localizer[nameof(LandingStrings.NewProjectFaqAccountAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqCost)], Localizer[nameof(LandingStrings.NewProjectFaqCostAnswer), Home.AppPricing.Server]),
                (Localizer[nameof(LandingStrings.NewProjectFaqReady)], Localizer[nameof(LandingStrings.NewProjectFaqReadyAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqNeverReaches)], Localizer[nameof(LandingStrings.NewProjectFaqNeverReachesAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqDisappears)], Localizer[nameof(LandingStrings.NewProjectFaqDisappearsAnswer)]),
                (Localizer[nameof(LandingStrings.NewProjectFaqComputer)], Localizer[nameof(LandingStrings.NewProjectFaqComputerAnswer), WebOnlyDiskGb]),
                (Localizer[nameof(LandingStrings.NewProjectFaqOnPhone)], Localizer[nameof(LandingStrings.NewProjectFaqOnPhoneAnswer)])
            ]),

        _ => null
    };
}
