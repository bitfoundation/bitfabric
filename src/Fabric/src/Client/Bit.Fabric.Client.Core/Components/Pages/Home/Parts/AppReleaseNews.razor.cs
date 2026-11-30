namespace Bit.Fabric.Client.Core.Components.Pages.Home.Parts;

/// <summary>How <see cref="AppReleaseNews"/> shows itself before it is opened.</summary>
public enum AppReleaseNewsLook
{
    /// <summary>A pill with a "New" chip, in a bar or above a title.</summary>
    Pill,

    /// <summary>A strip across the top of the page.</summary>
    Bar,

    /// <summary>A card in the screen's bottom corner, which the visitor can close.</summary>
    Card
}

/// <summary>
/// Says bit Fabric 11 has been released, with only its title until a click opens a side panel with the release's
/// highlights a visitor who isn't a developer understands and gains from, picked from bit Fabric's and bit platform's
/// release notes of 11.0.0 and said in plain words (bitfabric-internal/specs/getting-started.md and home-page.md). The
/// license isn't among them: the pricing page says it. The prerendered page carries the title and the highlights in a hidden
/// section, so crawlers and the page's copy read them.
/// </summary>
public partial class AppReleaseNews
{
    private sealed record Highlight(string Icon, string Title, string Text);

    private sealed record Group(string Title, Highlight[] Highlights);

    /// <summary>How it shows itself before it is opened.</summary>
    [Parameter] public AppReleaseNewsLook Look { get; set; }

    /// <summary>Whether this one writes the highlights into the prerendered page: one per page, so the copy has them once.</summary>
    [Parameter] public bool Prerenders { get; set; } = true;

    private bool isOpen;

    private bool isDismissed;

    private void Open() => isOpen = true;

    private void Close() => isOpen = false;

    private void Dismiss() => isDismissed = true;

    private Group[] Groups =>
    [
        new(Localizer[nameof(AppStrings.NewProjectReleaseGroupBuild)],
        [
            new(BitIconName.Devices3, Localizer[nameof(AppStrings.NewProjectReleaseWorkbench)], Localizer[nameof(AppStrings.NewProjectReleaseWorkbenchText)]),
            new(BitIconName.TaskList, Localizer[nameof(AppStrings.NewProjectReleaseProgress)], Localizer[nameof(AppStrings.NewProjectReleaseProgressText)]),
            new(BitIconName.Import, Localizer[nameof(AppStrings.NewProjectReleaseBring)], Localizer[nameof(AppStrings.NewProjectReleaseBringText)]),
            new(BitIconName.Permissions, Localizer[nameof(AppStrings.NewProjectReleaseSetup)], Localizer[nameof(AppStrings.NewProjectReleaseSetupText)])
        ]),
        new(Localizer[nameof(AppStrings.NewProjectReleaseGroupLive)],
        [
            new(BitIconName.CloudUpload, Localizer[nameof(AppStrings.NewProjectReleaseLive)], Localizer[nameof(AppStrings.NewProjectReleaseLiveText)]),
            new(BitIconName.Tag, Localizer[nameof(AppStrings.NewProjectReleaseProduction)], Localizer[nameof(AppStrings.NewProjectReleaseProductionText)]),
            new(BitIconName.ShieldSolid, Localizer[nameof(AppStrings.NewProjectReleaseScans)], Localizer[nameof(AppStrings.NewProjectReleaseScansText)]),
            new(BitIconName.Health, Localizer[nameof(AppStrings.NewProjectReleaseUp)], Localizer[nameof(AppStrings.NewProjectReleaseUpText)])
        ]),
        new(Localizer[nameof(AppStrings.NewProjectReleaseGroupApp)],
        [
            new(BitIconName.Globe, Localizer[nameof(AppStrings.NewProjectReleaseWebsite)], Localizer[nameof(AppStrings.NewProjectReleaseWebsiteText)]),
            new(BitIconName.ChatBot, Localizer[nameof(AppStrings.NewProjectReleaseChat)], Localizer[nameof(AppStrings.NewProjectReleaseChatText)]),
            new(BitIconName.Lock, Localizer[nameof(AppStrings.NewProjectReleaseSafe)], Localizer[nameof(AppStrings.NewProjectReleaseSafeText)]),
            new(BitIconName.Sync, Localizer[nameof(AppStrings.NewProjectReleaseBetter)], Localizer[nameof(AppStrings.NewProjectReleaseBetterText)])
        ])
    ];

    private static string ArrowIcon => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? BitIconName.ChevronLeft : BitIconName.ChevronRight;
}
