using System.Text.Json.Nodes;
using Bit.Fabric.Client.Core.Components.Pages.Home.Parts;

namespace Bit.Fabric.Client.Core.Components.Pages.Home;

/// <summary>
/// bitfabric.co/feature-audit: Feature Audit, the free skill a project's own AI agent runs to find the features today's apps are
/// expected to have that the project lacks. It introduces the skill, not bit Fabric: why apps have a new standard, what it
/// checks, that only the visitor's own AI reads the code, and how to install and run it. Its end can fill the screen with a QR
/// code of its own address, for showing it at a talk or a stand.
/// </summary>
public partial class FeatureAuditPage
{
    [AutoInject] private Clipboard clipboard = default!;

    /// <summary>The line copied last, which its button says was copied.</summary>
    private string? copied;

    /// <summary>Whether the QR code fills the screen, for phones a few metres away.</summary>
    private bool isQrLarge;

    private static string GitHubUrl => AppFeatureAuditGuide.RepositoryUrl;

    /// <summary>A place on this page, with the page's own path: the site's base address is its root, so a bare #anchor leads home.</summary>
    private string InPage(string anchor) => $"{new Uri(NavigationManager.Uri).AbsolutePath}#{anchor}";

    /// <summary>What the skill is, around {0}, where its name goes, wherever a language puts it.</summary>
    private string[] IntroParts => Localizer[nameof(AppStrings.FeatureAuditIntro)].Value.Split("{0}");

    private async Task Copy(string text)
    {
        await clipboard.WriteText(text);
        copied = text;
    }

    /// <summary>Why the bar moved: building got fast, so users expect more, and checking all of it got within reach.</summary>
    private AppHomeTile[] Why =>
    [
        new(BitIconName.Rocket, Localizer[nameof(AppStrings.FeatureAuditWhyFast)],
            Localizer[nameof(AppStrings.FeatureAuditWhyFastText)]),
        new(BitIconName.FavoriteStar, Localizer[nameof(AppStrings.FeatureAuditWhyExpectations)],
            Localizer[nameof(AppStrings.FeatureAuditWhyExpectationsText)]),
        new(BitIconName.CheckList, Localizer[nameof(AppStrings.FeatureAuditWhyReach)],
            Localizer[nameof(AppStrings.FeatureAuditWhyReachText)])
    ];

    /// <summary>The checklist's groups, each with a few of its features.</summary>
    private (string Icon, string Name, string Examples)[] Groups =>
    [
        (BitIconName.Devices3, Localizer[nameof(AppStrings.FeatureAuditGroupPlatforms)], Localizer[nameof(AppStrings.FeatureAuditGroupPlatformsExamples)]),
        (BitIconName.Fingerprint, Localizer[nameof(AppStrings.MonitoringGroupIdentity)], Localizer[nameof(AppStrings.FeatureAuditGroupIdentityExamples)]),
        (BitIconName.Permissions, Localizer[nameof(AppStrings.FeatureAuditGroupAccess)], Localizer[nameof(AppStrings.FeatureAuditGroupAccessExamples)]),
        (BitIconName.Database, Localizer[nameof(AppStrings.FeatureAuditGroupData)], Localizer[nameof(AppStrings.FeatureAuditGroupDataExamples)]),
        (BitIconName.Server, Localizer[nameof(AppStrings.FeatureAuditGroupBackend)], Localizer[nameof(AppStrings.FeatureAuditGroupBackendExamples)]),
        (BitIconName.ChatBot, Localizer[nameof(AppStrings.FeatureAuditGroupAi)], Localizer[nameof(AppStrings.FeatureAuditGroupAiExamples)]),
        (BitIconName.Translate, Localizer[nameof(AppStrings.FeatureAuditGroupExperience)], Localizer[nameof(AppStrings.FeatureAuditGroupExperienceExamples)]),
        (BitIconName.Ringer, Localizer[nameof(AppStrings.MonitoringGroupMessaging)], Localizer[nameof(AppStrings.FeatureAuditGroupMessagingExamples)]),
        (BitIconName.PaymentCard, Localizer[nameof(AppStrings.AppHomePayments)], Localizer[nameof(AppStrings.FeatureAuditGroupPaymentsExamples)]),
        (BitIconName.ViewDashboard, Localizer[nameof(AppStrings.FeatureAuditGroupAdmin)], Localizer[nameof(AppStrings.FeatureAuditGroupAdminExamples)]),
        (BitIconName.Shield, Localizer[nameof(AppStrings.AppHomeSecurity)], Localizer[nameof(AppStrings.FeatureAuditGroupSecurityExamples)]),
        (BitIconName.Lock, Localizer[nameof(AppStrings.FeatureAuditGroupPrivacy)], Localizer[nameof(AppStrings.FeatureAuditGroupPrivacyExamples)]),
        (BitIconName.Health, Localizer[nameof(AppStrings.FeatureAuditGroupObservability)], Localizer[nameof(AppStrings.FeatureAuditGroupObservabilityExamples)]),
        (BitIconName.ProductRelease, Localizer[nameof(AppStrings.FeatureAuditGroupReleases)], Localizer[nameof(AppStrings.FeatureAuditGroupReleasesExamples)]),
        (BitIconName.SpeedHigh, Localizer[nameof(AppStrings.FeatureAuditGroupPerformance)], Localizer[nameof(AppStrings.FeatureAuditGroupPerformanceExamples)]),
        (BitIconName.Search, Localizer[nameof(AppStrings.FeatureAuditGroupSeo)], Localizer[nameof(AppStrings.FeatureAuditGroupSeoExamples)]),
        (BitIconName.TestBeaker, Localizer[nameof(AppStrings.FeatureAuditGroupTesting)], Localizer[nameof(AppStrings.FeatureAuditGroupTestingExamples)]),
        (BitIconName.Deploy, Localizer[nameof(AppStrings.FeatureAuditGroupDevOps)], Localizer[nameof(AppStrings.FeatureAuditGroupDevOpsExamples)]),
        (BitIconName.Robot, Localizer[nameof(AppStrings.FeatureAuditGroupAiReady)], Localizer[nameof(AppStrings.FeatureAuditGroupAiReadyExamples)]),
        (BitIconName.PlugConnected, Localizer[nameof(AppStrings.FeatureAuditGroupIntegrations)], Localizer[nameof(AppStrings.FeatureAuditGroupIntegrationsExamples)]),
        (BitIconName.Puzzle, Localizer[nameof(AppStrings.FeatureAuditGroupArchitecture)], Localizer[nameof(AppStrings.FeatureAuditGroupArchitectureExamples)])
    ];

    /// <summary>
    /// What happens to the visitor's code: their own AI reads it, on their AI provider's terms, and nothing about the review
    /// reaches bit Fabric, unless the visitor says yes to the fit check it offers at the end.
    /// </summary>
    private AppHomeTile[] Privacy =>
    [
        new(BitIconName.Robot, Localizer[nameof(AppStrings.FeatureAuditPrivacyOwnAi)], Localizer[nameof(AppStrings.FeatureAuditPrivacyOwnAiText)]),
        new(BitIconName.BlockedSite, Localizer[nameof(AppStrings.FeatureAuditPrivacyNothing)], Localizer[nameof(AppStrings.FeatureAuditPrivacyNothingText)]),
        new(BitIconName.View, Localizer[nameof(AppStrings.FeatureAuditPrivacyReads)], Localizer[nameof(AppStrings.FeatureAuditPrivacyReadsText)]),
        new(BitIconName.FileHTML, Localizer[nameof(AppStrings.FeatureAuditPrivacyFile)], Localizer[nameof(AppStrings.FeatureAuditPrivacyFileText)])
    ];

    private (string Question, string Answer)[] Questions =>
    [
        (Localizer[nameof(AppStrings.FeatureAuditQuestionFree)],
            Localizer[nameof(AppStrings.FeatureAuditAnswerFree)]),
        (Localizer[nameof(AppStrings.FeatureAuditQuestionStacks)],
            Localizer[nameof(AppStrings.FeatureAuditAnswerStacks)]),
        (Localizer[nameof(AppStrings.FeatureAuditQuestionAll)],
            Localizer[nameof(AppStrings.FeatureAuditAnswerAll)]),
        (Localizer[nameof(AppStrings.FeatureAuditQuestionChanges)],
            Localizer[nameof(AppStrings.FeatureAuditAnswerChanges)]),
        (Localizer[nameof(AppStrings.FeatureAuditQuestionYourself)],
            Localizer[nameof(AppStrings.FeatureAuditAnswerYourself)]),
        (Localizer[nameof(AppStrings.FeatureAuditQuestionScore)],
            Localizer[nameof(AppStrings.FeatureAuditAnswerScore)]),
        (Localizer[nameof(AppStrings.FeatureAuditQuestionWho)],
            Localizer[nameof(AppStrings.FeatureAuditAnswerWho)]),
        (Localizer[nameof(AppStrings.FeatureAuditQuestionEnd)],
            Localizer[nameof(AppStrings.FeatureAuditAnswerEnd)])
    ];

    /// <summary>The page as JSON-LD: the page, the skill's source code on GitHub, and the way back to the home page.</summary>
    private string BuildJsonLd()
    {
        var siteUrl = AppHomeJsonLd.SiteUrlOf(NavigationManager);
        var skillId = $"{siteUrl}/#feature-audit";
        var title = Localizer[nameof(AppStrings.FeatureAuditPageTitle)].Value;
        var description = Localizer[nameof(AppStrings.FeatureAuditPageDescription)].Value;

        var skill = new JsonObject
        {
            ["@type"] = "SoftwareSourceCode",
            ["@id"] = skillId,
            ["name"] = "Feature Audit",
            ["description"] = description,
            ["codeRepository"] = AppFeatureAuditGuide.RepositoryUrl,
            ["url"] = CanonicalUrl,
            ["publisher"] = AppHomeJsonLd.Ref(AppHomeJsonLd.OrganizationId(siteUrl))
        };

        return AppHomeJsonLd.Document(
            AppHomeJsonLd.WebPage(CanonicalUrl, siteUrl, title, description, skillId),
            skill,
            AppHomeJsonLd.Breadcrumb(CanonicalUrl, siteUrl, Localizer[nameof(AppStrings.Home)], "Feature Audit"));
    }
}
