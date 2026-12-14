namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.DesignSystems;

/// <summary>
/// The Design systems tab of the Theme page: how complete each component the app draws is in each design system, with the
/// official page it is checked against. A status of a design system the project has opens the component in it.
/// </summary>
public partial class DesignSystemsSection
{
    private static int Total => DesignSystemCompleteness.Components.Count;

    /// <summary>The rows under the name of the tab that shows them, in the order of the tabs.</summary>
    private IEnumerable<(string Title, DesignSystemComponent[] Rows)> Groups
    {
        get
        {
            var tabs = WorkbenchPageCatalog.Find("theme")?.Switches.FirstOrDefault(s => s.Key == "section")?.Options ?? [];

            return tabs.Select(tab => (Title: Localizer[tab.TextKey].Value, Rows: DesignSystemCompleteness.Components.Where(row => row.Section == tab.Value).ToArray()))
                       .Where(group => group.Rows.Length > 0);
        }
    }

    private static int Count(DesignSystemColumn column, DesignSystemStatus status) => DesignSystemCompleteness.Components.Count(row => row[column.Key].Status == status);

    /// <summary>How many of its components are in each status but complete, as "Partial: 3 · Not started: 40".</summary>
    private string StatusCounts(DesignSystemColumn column) =>
        string.Join(" · ", new[] { DesignSystemStatus.Partial, DesignSystemStatus.Workaround, DesignSystemStatus.NotStarted }
                                .Select(status => (status, count: Count(column, status)))
                                .Where(pair => pair.count > 0)
                                .Select(pair => $"{StatusText(pair.status)}: {pair.count.ToString(CultureInfo.CurrentCulture)}"));

    private string StatusText(DesignSystemStatus status) => Localizer[$"DesignSystem{status}"];

    private static string StatusIconName(DesignSystemStatus status) => status switch
    {
        DesignSystemStatus.Complete => BitIconName.CompletedSolid,
        DesignSystemStatus.Partial => BitIconName.CircleHalfFull,
        DesignSystemStatus.Workaround => BitIconName.Repair,
        _ => BitIconName.CircleRing
    };

    private static BitColor StatusColor(DesignSystemStatus status) => status switch
    {
        DesignSystemStatus.Complete => BitColor.Success,
        DesignSystemStatus.Partial => BitColor.Warning,
        DesignSystemStatus.Workaround => BitColor.SevereWarning,
        _ => BitColor.SecondaryForeground
    };

    /// <summary>
    /// Opens the component's tab and brings it into sight. Another design system needs the view drawn again, as it
    /// is set on the view's root and in its BitParams when the view loads.
    /// </summary>
    private Task Open(DesignSystemComponent row, AppDesignSystem designSystem)
    {
        var scenario = Scenario.WithSwitch(ThemePage.SectionSwitch, row.Section == ThemePage.DefaultSection ? null : row.Section)
                               .WithSwitch(ThemePage.ComponentSwitch, row.Name.ToLowerInvariant())
                           with { Design = designSystem == AppDesignSystems.Current ? null : designSystem.Key };

        return ReportScenario(scenario, isApplied: scenario.DesignSystem == Scenario.DesignSystem);
    }
}
