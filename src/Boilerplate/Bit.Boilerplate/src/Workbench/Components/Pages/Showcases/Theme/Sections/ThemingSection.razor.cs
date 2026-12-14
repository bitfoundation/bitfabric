namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.Sections;

/// <summary>
/// The Theming category: the design system of the view when the project has more than one, and the accent color and theme
/// switchers, which change the view they are in, as the app's own menu does. A theme or design system picked here goes
/// into the view's scenario, so the shell and screenshots follow it.
/// </summary>
public partial class ThemingSection
{
    private static readonly BitChoiceGroupItem<string>[] designSystemItems = [.. AppDesignSystems.All.Select(designSystem => new BitChoiceGroupItem<string> { Value = designSystem.Key, Text = designSystem.Name, Class = "app-latin-digits" })];

    private string DesignSystemText => Localizer[nameof(WorkbenchStrings.CategoryDesignSystem)];

    private string DarkSchemeText => AppLocalizer[nameof(AppStrings.SwitchToDarkThemeTitle)];

    private string LightSchemeText => AppLocalizer[nameof(AppStrings.SwitchToLightThemeTitle)];

    private Task ReportTheme(string theme) =>
        ReportScenario(Scenario with { Theme = theme.Contains("dark", StringComparison.OrdinalIgnoreCase) ? WorkbenchThemeMode.Dark : WorkbenchThemeMode.Light });

    /// <summary>Draws the view again in the design system picked, which is set on its root and in its BitParams as it loads.</summary>
    private Task ReportDesignSystem(string? key)
    {
        var designSystem = AppDesignSystems.Find(key) ?? AppDesignSystems.Current;

        return ReportScenario(Scenario with { Design = designSystem == AppDesignSystems.Current ? null : designSystem.Key }, isApplied: false);
    }
}
