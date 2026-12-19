using System.Text.Json.Nodes;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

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
    private string[] IntroParts => Localizer[nameof(LandingStrings.FeatureAuditIntro)].Value.Split("{0}");

    private async Task Copy(string text)
    {
        await clipboard.WriteText(text);
        copied = text;
    }

    /// <summary>Why the bar moved: building got fast, so users expect more, and checking all of it got within reach.</summary>
    private AppHomeTile[] Why =>
    [
        new(BitIconName.Rocket, Localizer[nameof(LandingStrings.FeatureAuditWhyFast)],
            Localizer[nameof(LandingStrings.FeatureAuditWhyFastText)]),
        new(BitIconName.FavoriteStar, Localizer[nameof(LandingStrings.FeatureAuditWhyExpectations)],
            Localizer[nameof(LandingStrings.FeatureAuditWhyExpectationsText)]),
        new(BitIconName.CheckList, Localizer[nameof(LandingStrings.FeatureAuditWhyReach)],
            Localizer[nameof(LandingStrings.FeatureAuditWhyReachText)])
    ];

    /// <summary>The checklist's groups, each with a few of its features.</summary>
    private (string Icon, string Name, string Examples)[] Groups =>
    [
        (BitIconName.Devices3, Localizer[nameof(LandingStrings.FeatureAuditGroupPlatforms)], Localizer[nameof(LandingStrings.FeatureAuditGroupPlatformsExamples)]),
        (BitIconName.Fingerprint, Localizer[nameof(LandingStrings.MonitoringGroupIdentity)], Localizer[nameof(LandingStrings.FeatureAuditGroupIdentityExamples)]),
        (BitIconName.Permissions, Localizer[nameof(LandingStrings.FeatureAuditGroupAccess)], Localizer[nameof(LandingStrings.FeatureAuditGroupAccessExamples)]),
        (BitIconName.Database, Localizer[nameof(LandingStrings.FeatureAuditGroupData)], Localizer[nameof(LandingStrings.FeatureAuditGroupDataExamples)]),
        (BitIconName.Server, Localizer[nameof(LandingStrings.FeatureAuditGroupBackend)], Localizer[nameof(LandingStrings.FeatureAuditGroupBackendExamples)]),
        (BitIconName.ChatBot, Localizer[nameof(LandingStrings.FeatureAuditGroupAi)], Localizer[nameof(LandingStrings.FeatureAuditGroupAiExamples)]),
        (BitIconName.Translate, Localizer[nameof(LandingStrings.FeatureAuditGroupExperience)], Localizer[nameof(LandingStrings.FeatureAuditGroupExperienceExamples)]),
        (BitIconName.Ringer, Localizer[nameof(LandingStrings.MonitoringGroupMessaging)], Localizer[nameof(LandingStrings.FeatureAuditGroupMessagingExamples)]),
        (BitIconName.PaymentCard, Localizer[nameof(LandingStrings.AppHomePayments)], Localizer[nameof(LandingStrings.FeatureAuditGroupPaymentsExamples)]),
        (BitIconName.ViewDashboard, Localizer[nameof(LandingStrings.FeatureAuditGroupAdmin)], Localizer[nameof(LandingStrings.FeatureAuditGroupAdminExamples)]),
        (BitIconName.Shield, Localizer[nameof(LandingStrings.AppHomeSecurity)], Localizer[nameof(LandingStrings.FeatureAuditGroupSecurityExamples)]),
        (BitIconName.Lock, Localizer[nameof(LandingStrings.FeatureAuditGroupPrivacy)], Localizer[nameof(LandingStrings.FeatureAuditGroupPrivacyExamples)]),
        (BitIconName.Health, Localizer[nameof(LandingStrings.FeatureAuditGroupObservability)], Localizer[nameof(LandingStrings.FeatureAuditGroupObservabilityExamples)]),
        (BitIconName.ProductRelease, Localizer[nameof(LandingStrings.FeatureAuditGroupReleases)], Localizer[nameof(LandingStrings.FeatureAuditGroupReleasesExamples)]),
        (BitIconName.SpeedHigh, Localizer[nameof(LandingStrings.FeatureAuditGroupPerformance)], Localizer[nameof(LandingStrings.FeatureAuditGroupPerformanceExamples)]),
        (BitIconName.Search, Localizer[nameof(LandingStrings.FeatureAuditGroupSeo)], Localizer[nameof(LandingStrings.FeatureAuditGroupSeoExamples)]),
        (BitIconName.TestBeaker, Localizer[nameof(LandingStrings.FeatureAuditGroupTesting)], Localizer[nameof(LandingStrings.FeatureAuditGroupTestingExamples)]),
        (BitIconName.Deploy, Localizer[nameof(LandingStrings.FeatureAuditGroupDevOps)], Localizer[nameof(LandingStrings.FeatureAuditGroupDevOpsExamples)]),
        (BitIconName.Robot, Localizer[nameof(LandingStrings.FeatureAuditGroupAiReady)], Localizer[nameof(LandingStrings.FeatureAuditGroupAiReadyExamples)]),
        (BitIconName.PlugConnected, Localizer[nameof(LandingStrings.FeatureAuditGroupIntegrations)], Localizer[nameof(LandingStrings.FeatureAuditGroupIntegrationsExamples)]),
        (BitIconName.Puzzle, Localizer[nameof(LandingStrings.FeatureAuditGroupArchitecture)], Localizer[nameof(LandingStrings.FeatureAuditGroupArchitectureExamples)])
    ];

    /// <summary>
    /// What happens to the visitor's code: their own AI reads it, on their AI provider's terms, and nothing about the review
    /// reaches bit Fabric, unless the visitor says yes to the fit check it offers at the end.
    /// </summary>
    private AppHomeTile[] Privacy =>
    [
        new(BitIconName.Robot, Localizer[nameof(LandingStrings.FeatureAuditPrivacyOwnAi)], Localizer[nameof(LandingStrings.FeatureAuditPrivacyOwnAiText)]),
        new(BitIconName.BlockedSite, Localizer[nameof(LandingStrings.FeatureAuditPrivacyNothing)], Localizer[nameof(LandingStrings.FeatureAuditPrivacyNothingText)]),
        new(BitIconName.View, Localizer[nameof(LandingStrings.FeatureAuditPrivacyReads)], Localizer[nameof(LandingStrings.FeatureAuditPrivacyReadsText)]),
        new(BitIconName.FileHTML, Localizer[nameof(LandingStrings.FeatureAuditPrivacyFile)], Localizer[nameof(LandingStrings.FeatureAuditPrivacyFileText)])
    ];

    private (string Question, string Answer)[] Questions =>
    [
        (Localizer[nameof(LandingStrings.FeatureAuditQuestionFree)],
            Localizer[nameof(LandingStrings.FeatureAuditAnswerFree)]),
        (Localizer[nameof(LandingStrings.FeatureAuditQuestionStacks)],
            Localizer[nameof(LandingStrings.FeatureAuditAnswerStacks)]),
        (Localizer[nameof(LandingStrings.FeatureAuditQuestionAll)],
            Localizer[nameof(LandingStrings.FeatureAuditAnswerAll)]),
        (Localizer[nameof(LandingStrings.FeatureAuditQuestionChanges)],
            Localizer[nameof(LandingStrings.FeatureAuditAnswerChanges)]),
        (Localizer[nameof(LandingStrings.FeatureAuditQuestionYourself)],
            Localizer[nameof(LandingStrings.FeatureAuditAnswerYourself)]),
        (Localizer[nameof(LandingStrings.FeatureAuditQuestionScore)],
            Localizer[nameof(LandingStrings.FeatureAuditAnswerScore)]),
        (Localizer[nameof(LandingStrings.FeatureAuditQuestionWho)],
            Localizer[nameof(LandingStrings.FeatureAuditAnswerWho)]),
        (Localizer[nameof(LandingStrings.FeatureAuditQuestionEnd)],
            Localizer[nameof(LandingStrings.FeatureAuditAnswerEnd)])
    ];

    /// <summary>The page as JSON-LD: the page, the skill's source code on GitHub, and the way back to the home page.</summary>
    private string BuildJsonLd()
    {
        var siteUrl = AppHomeJsonLd.SiteUrlOf(NavigationManager);
        var skillId = $"{siteUrl}/#feature-audit";
        var title = Localizer[nameof(LandingStrings.FeatureAuditPageTitle)].Value;
        var description = Localizer[nameof(LandingStrings.FeatureAuditPageDescription)].Value;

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
            AppHomeJsonLd.Breadcrumb(CanonicalUrl, siteUrl, Localizer[nameof(LandingStrings.Home)], "Feature Audit"));
    }
}
