using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>
/// bitfabric.co/trust: who makes bit Fabric, what of a project never reaches it by design, where
/// everything of the visitor's lives, what happens if it stops, how to check it all, how to report a security problem, and
/// where bitfabric.co's own privacy notice is. Built from the Workbench's "Trust first" design, with only what is settled:
/// no data processing agreement, no list of services beyond the privacy notice, no certification, and no "no tracking",
/// which isn't settled yet.
/// </summary>
public partial class TrustPage
{
    private static string GetStartedUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.NewProject);

    private static string TermsUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Terms);

    private static string CliUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Cli);

    private string SecurityTxtUrl => $"{AppHomeJsonLd.SiteUrlOf(NavigationManager)}/.well-known/security.txt";

    /// <summary>The line the wizard's green shield gives to check a build's attestation (See NewProjectLineSteps).</summary>
    private const string AttestationLine = "gh attestation verify <bit.dll> --repo bitfoundation/bitfabric";

    /// <summary>The installers the pasted line runs, as the wizard links them: one for macOS and Linux, one for Windows.</summary>
    private static (string Name, string Url)[] Installers =>
    [
        ("install.sh", $"{NewProjectAnswers.InstallerHost}/install.sh"),
        ("install.ps1", $"{NewProjectAnswers.InstallerHost}/install.ps1")
    ];

    /// <summary>
    /// The Trust and privacy of bitfabric-internal/specs/product.md, row by row: what of a project never reaches bit Fabric
    /// by design, and where each stays. Only that: what bitfabric.co itself holds is in its privacy notice, which the page
    /// links last. <c>HomePageSeoTests</c> reads these rows against the spec's list.
    /// </summary>
    private (string Topic, string Text)[] NeverReaches =>
    [
        (Localizer[nameof(LandingStrings.TrustNeverHosting)], Localizer[nameof(LandingStrings.TrustNeverHostingText)]),
        (Localizer[nameof(LandingStrings.TrustNeverData)], Localizer[nameof(LandingStrings.TrustNeverDataText)]),
        (Localizer[nameof(LandingStrings.TrustNeverUsers)], Localizer[nameof(LandingStrings.TrustNeverUsersText)]),
        (Localizer[nameof(LandingStrings.TrustNeverPrompts)], Localizer[nameof(LandingStrings.TrustNeverPromptsText)]),
        (Localizer[nameof(LandingStrings.TrustNeverCode)], Localizer[nameof(LandingStrings.TrustNeverCodeText)]),
        (Localizer[nameof(LandingStrings.TrustNeverKeys)], Localizer[nameof(LandingStrings.TrustNeverKeysText)])
    ];

    /// <summary>Where each piece lives: the home page's four tiles, with their own texts, and the server they run on.</summary>
    private AppHomeTile[] Where =>
    [
        new(BitIconName.Code, Localizer[nameof(LandingStrings.AppHomeCompareYourCode)], Localizer[nameof(LandingStrings.AppHomeOwnCodeText)]),
        new(BitIconName.Server, Localizer[nameof(LandingStrings.TrustWhereServer)], Localizer[nameof(LandingStrings.TrustWhereServerText)]),
        new(BitIconName.People, Localizer[nameof(LandingStrings.AppHomeCompareYourUsers)], Localizer[nameof(LandingStrings.AppHomeOwnUsersText)]),
        new(BitIconName.Permissions, Localizer[nameof(LandingStrings.AppHomeOwnKeys)], Localizer[nameof(LandingStrings.AppHomeOwnKeysText)]),
        new(BitIconName.Robot, Localizer[nameof(LandingStrings.AppHomeOwnAI)], Localizer[nameof(LandingStrings.AppHomeOwnAIText)])
    ];

    /// <summary>
    /// How to check it, in the words of the wizard's "Why is this line safe?": the installer
    /// to read, how the tool is built and signed, and the line that verifies its attestation.
    /// </summary>
    private AppHomeTile[] Check(RenderFragment installers, RenderFragment verify) =>
    [
        new(BitIconName.ReportDocument, Localizer[nameof(LandingStrings.TrustCheckScript)], Localizer[nameof(LandingStrings.NewProjectSafeInstaller)], More: installers),
        new(BitIconName.Code, Localizer[nameof(LandingStrings.TrustCheckOpen)], Localizer[nameof(LandingStrings.NewProjectSafeSigned)]),
        new(BitIconName.Certificate, Localizer[nameof(LandingStrings.TrustCheckSigned)], Localizer[nameof(LandingStrings.NewProjectSafeVerify), "⁨bit about⁩"], More: verify)
    ];

    /// <summary>
    /// The page as JSON-LD: the company in full, as the home page describes it (the same @id), a WebPage about it, and the way
    /// back to the home page. Only what the page shows.
    /// </summary>
    private string BuildJsonLd()
    {
        var siteUrl = AppHomeJsonLd.SiteUrlOf(NavigationManager);
        var title = Localizer[nameof(LandingStrings.TrustPageTitle)].Value;

        return AppHomeJsonLd.Document(
            AppHomeJsonLd.Organization(siteUrl),
            AppHomeJsonLd.WebPage(CanonicalUrl, siteUrl, title, Localizer[nameof(LandingStrings.TrustPageDescription)], AppHomeJsonLd.OrganizationId(siteUrl)),
            AppHomeJsonLd.Breadcrumb(CanonicalUrl, siteUrl, Localizer[nameof(LandingStrings.Home)], Localizer[nameof(LandingStrings.Trust)]));
    }
}
