namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.Sections;

/// <summary>
/// The Theming category: the accent color and theme switchers, which change the view they are in, as the app's own
/// menu does. A theme picked here goes into the view's scenario, so the shell and screenshots follow it.
/// </summary>
public partial class ThemingSection
{
    /// <summary>The app's own design system, as the switcher offers it; none when the app's theme is none of the packaged ones.</summary>
    private static readonly BitThemeSwitcherItem[] designSystems = [.. BitThemeSwitcher.DefaultDesignSystems.Where(system => system.LightTheme == AppThemePresets.Light)];

    private string DesignSystemText => Localizer[nameof(WorkbenchStrings.CategoryDesignSystem)];

    private string DarkSchemeText => AppLocalizer[nameof(AppStrings.SwitchToDarkThemeTitle)];

    private string LightSchemeText => AppLocalizer[nameof(AppStrings.SwitchToLightThemeTitle)];

    private Task ReportTheme(string theme) =>
        ReportScenario(Scenario with { Theme = theme.Contains("dark", StringComparison.OrdinalIgnoreCase) ? WorkbenchThemeMode.Dark : WorkbenchThemeMode.Light });
}
