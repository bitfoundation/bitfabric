using Bit.Fabric.Shared.Features.AppSettings;
using Bit.Fabric.Shared.Features.AppSettings.Dtos;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.Management.Data;

/// <summary>
/// The stand-in for the app's <see cref="IAppSettingsController"/>: the settings every part of the app shares and the
/// server's own (See ServerSettingsSample), with the first on-or-off one already changed, so the page shows a saved value and its reset too. What a
/// view saves or resets stays there.
/// </summary>
public sealed class WorkbenchAppSettingsController(WorkbenchScenarioState scenarioState, IConfiguration configuration)
    : WorkbenchStandIn(scenarioState, "app-settings"), IAppSettingsController
{
    private List<AppSettingRowDto>? rows;

    public Task<AppSettingsDto> GetSettings(CancellationToken cancellationToken)
        => Load("all", () => Settings(isEmpty: false), () => Settings(isEmpty: true), cancellationToken);

    /// <summary>The settings with what was saved of them, which is nothing yet when <paramref name="isEmpty"/>.</summary>
    private AppSettingsDto Settings(bool isEmpty)
    {
        var settings = AppSettingsCatalog.ToDtos(typeof(ServerSettingsSample), configuration);

        rows ??= isEmpty ? [] : [.. settings.Where(setting => setting.Kind is AppSettingKind.Boolean).Take(1)
                                            .Select(setting => new AppSettingRowDto { Key = setting.Key, Value = setting.DefaultValue is "true" ? "false" : "true", Version = 1 })];

        foreach (var setting in settings)
        {
            setting.WholeAppValue = rows.FirstOrDefault(row => row.Key == setting.Key && row.IsTenantValue is false)?.Value ?? setting.DefaultValue;
        }

        return new() { Settings = settings, Rows = rows };
    }

    public Task<AppSettingRowDto> Save(AppSettingRowDto request, CancellationToken cancellationToken)
        => Save(() =>
        {
            var saved = Copy(request);
            saved.Version++;
            rows ??= [];
            rows.RemoveAll(row => row.Key == request.Key && row.IsTenantValue == request.IsTenantValue);
            rows.Add(saved);
            return saved;
        }, cancellationToken);

    public Task Reset(AppSettingRowDto request, CancellationToken cancellationToken)
        => Save(() => rows?.RemoveAll(row => row.Key == request.Key && row.IsTenantValue == request.IsTenantValue), cancellationToken);

    /// <summary>Not a read of a page, so it doesn't follow the view's data state.</summary>
    public Task<Dictionary<string, string?>> GetClientValues(CancellationToken cancellationToken)
        => Task.FromResult((rows ?? []).Where(row => row.IsTenantValue is false).ToDictionary(row => row.Key, row => row.Value));
}
