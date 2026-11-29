using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Monitoring;

/// <summary>
/// A project's deployments (bitfabric-internal/specs/monitoring.md, A project's Deployments tab), newest first: when each
/// went out, in the viewer's time zone, its build and template, what it changed in the app's settings, and those settings
/// grouped as the app sends them, for an owner rather than in JSON.
/// </summary>
public partial class ProjectDeployments
{
    /// <summary>The environment, whose connection says whether new deployments can be seen.</summary>
    [Parameter, EditorRequired] public MonitoringDto Project { get; set; } = default!;

    /// <summary>The build the app's last report named, which tells the deployment that runs now.</summary>
    [Parameter] public string? RunningVersion { get; set; }

    /// <summary>Opens another tab of the project's page, such as Settings to reconnect it.</summary>
    [Parameter] public EventCallback<string> OnOpenTab { get; set; }

    [AutoInject] private IMonitoringsController monitoringsController = default!;

    private List<ProjectDeploymentDto>? deployments;
    private bool hasOlder;
    private bool isLoadingOlder;
    private readonly HashSet<Guid> expanded = [];

    /// <summary>The separator between the parts of a line, which in Persian isn't a middle dot (See MonitoringWords.Dot).</summary>
    private string Dot => MonitoringWords.Dot(Localizer);

    /// <summary>bit Fabric can't read the app, so a deployment now wouldn't show.</summary>
    private bool IsCutOff => Project.ConnectionStatus is ProjectConnectionStatus.ReconnectNeeded or ProjectConnectionStatus.Disconnected;

    /// <summary>"→", pointing the way the page reads.</summary>
    private static string ToIcon => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? BitIconName.Back : BitIconName.Forward;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        var page = await monitoringsController.GetDeployments(Project.Id, null, CurrentCancellationToken);
        deployments = [.. page.Deployments];
        hasOlder = page.HasOlder;
    }

    private async Task LoadOlder()
    {
        if (isLoadingOlder || deployments is null) return;
        isLoadingOlder = true;

        try
        {
            var page = await monitoringsController.GetDeployments(Project.Id, deployments.Count, CurrentCancellationToken);
            // A deployment seen in between moves the pages on by one, so one already shown may come again.
            deployments.AddRange(page.Deployments.Where(deployment => deployments.Any(shown => shown.Id == deployment.Id) is false));
            hasOlder = page.HasOlder;
        }
        finally
        {
            isLoadingOlder = false;
        }
    }

    private void Toggle(Guid id)
    {
        if (expanded.Remove(id) is false)
        {
            expanded.Add(id);
        }
    }

    private Task OpenSettings() => OnOpenTab.InvokeAsync("settings");

    /// <summary>The newest deployment, when it is the build the app's last report named.</summary>
    private bool IsRunning(ProjectDeploymentDto deployment, int index)
        => index is 0 && RunningVersion is not null && deployment.ApplicationVersion == RunningVersion;

    /// <summary>The template version it brought: the app's metadata's, or else its settings'.</summary>
    private static string? TemplateOf(ProjectDeploymentDto deployment)
        => deployment.TemplateVersion ?? ValueOf(deployment, ProjectSettingsJson.TemplateVersionPath);

    /// <summary>Whether it changed the template: by the app's metadata, or by its settings.</summary>
    private static bool UpgradedTheTemplate(ProjectDeploymentDto deployment)
        => (deployment.PreviousTemplateVersion is { } before && deployment.TemplateVersion is { } after && before != after)
           || deployment.Changes.Any(change => string.Equals(change.Path, ProjectSettingsJson.TemplateVersionPath, StringComparison.OrdinalIgnoreCase)
                                               && change.Before is not null and not "null");

    /// <summary>A text value of its settings, such as its template version; null for none.</summary>
    private static string? ValueOf(ProjectDeploymentDto deployment, string path)
    {
        if (deployment.Settings.FirstOrDefault(value => string.Equals(value.Path, path, StringComparison.OrdinalIgnoreCase))?.Value is not { } json || json.StartsWith('"') is false)
            return null;

        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetString();
    }

    /// <summary>"1.0.1" and "bbbb222" of "1.0.1+bbbb222", as the report names a build.</summary>
    private static (string? Version, string? Commit) BuildOf(string? applicationVersion)
    {
        if (string.IsNullOrEmpty(applicationVersion))
            return (null, null);

        var plus = applicationVersion.IndexOf('+');

        return plus < 0 ? (applicationVersion, null) : (applicationVersion[..plus], applicationVersion[(plus + 1)..] is { Length: > 0 } commit ? commit[..Math.Min(commit.Length, 7)] : null);
    }

    /// <summary>What sits beside its time: how many settings it changed, or why that isn't known.</summary>
    private string SummaryOf(ProjectDeploymentDto deployment) => deployment switch
    {
        { Settings.Length: 0 } => Localizer[nameof(AppStrings.MonitoringSettingsNotRead)],
        { HasSettingsBefore: false } => Localizer[nameof(AppStrings.MonitoringFirstSettingsRead)],
        { Changes.Length: 0 } => Localizer[nameof(AppStrings.MonitoringNoSettingChanged)],
        { Changes.Length: 1 } => Localizer[nameof(AppStrings.MonitoringOneSettingChanged)],
        _ => Localizer[nameof(AppStrings.MonitoringSettingsChanged), deployment.Changes.Length]
    };

    /// <summary>Its settings in their groups, in the order the app sends them, each value marked when this deployment changed it.</summary>
    private static IEnumerable<IGrouping<string, (ProjectSettingValueDto Value, bool IsChanged)>> GroupsOf(ProjectDeploymentDto deployment)
        => deployment.Settings
            .Select(value => (Value: value, IsChanged: deployment.Changes.Any(change => string.Equals(change.Path, value.Path, StringComparison.OrdinalIgnoreCase))))
            .GroupBy(entry => ProjectSettingsJson.GroupOf(entry.Value.Path), StringComparer.OrdinalIgnoreCase);

    /// <summary>"just now", "12 min ago", "3 h ago", "a day ago" or "5 days ago".</summary>
    private string Ago(DateTimeOffset at)
    {
        var elapsed = DateTimeOffset.UtcNow - at;

        return elapsed switch
        {
            { TotalMinutes: < 1 } => Localizer[nameof(AppStrings.MonitoringJustNow)],
            { TotalHours: < 1 } => Localizer[nameof(AppStrings.MonitoringMinutesAgo), (int)elapsed.TotalMinutes],
            { TotalDays: < 1 } => Localizer[nameof(AppStrings.MonitoringHoursAgo), (int)elapsed.TotalHours],
            { TotalDays: < 2 } => Localizer[nameof(AppStrings.MonitoringADayAgo)],
            _ => Localizer[nameof(AppStrings.MonitoringDaysAgo), (int)elapsed.TotalDays]
        };
    }

    private string LocalTime(DateTimeOffset at) => TimeZoneService.ToLocalTime(at).ToString("g", CultureInfo.CurrentUICulture);

    private string Sentence(ProjectSettingChangeDto change) => ProjectSettingWords.Sentence(Localizer, change);

    private string Label(string? path) => ProjectSettingWords.Label(Localizer, path);
}
