//+:cnd:noEmit
using Boilerplate.Shared.Features.AppSettings;
using Boilerplate.Shared.Features.AppSettings.Dtos;
//#if (multitenant == true)
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;
//#endif

namespace Boilerplate.Workbench.Components.Pages.AppPages.Management.Data;

/// <summary>
/// The stand-in for the app's <see cref="IAppSettingsController"/>: the settings every part of the app shares (See
/// SharedSettings), with the first on-or-off one already changed, so the page shows a saved value and its reset too. What a
/// view saves or resets stays there.
/// </summary>
public sealed class WorkbenchAppSettingsController(WorkbenchScenarioState scenarioState, IConfiguration configuration
    //#if (multitenant == true)
    , WorkbenchTenants tenants
    //#endif
    )
    : WorkbenchStandIn(scenarioState, "app-settings"), IAppSettingsController
{
    /// <summary>Each saved value with the tenant it's for, or null for the whole app's.</summary>
    private List<(Guid? TenantId, AppSettingRowDto Row)>? rows;

    public Task<AppSettingsDto> GetSettings(CancellationToken cancellationToken)
        => Load("all", () =>
        {
            var settings = AppSettingsCatalog.ToDtos(typeof(SharedSettings), configuration);

            rows ??= [.. settings.Where(setting => setting.Kind is AppSettingKind.Boolean).Take(1)
                                 .Select(setting => ((Guid?)null, new AppSettingRowDto { Key = setting.Key, Value = setting.DefaultValue is "true" ? "false" : "true", Version = 1 }))];

            //#if (multitenant == true)
            foreach (var setting in settings)
            {
                setting.WholeAppValue = rows.FirstOrDefault(row => row.TenantId is null && row.Row.Key == setting.Key).Row?.Value ?? setting.DefaultValue;
            }

            //#endif
            return new AppSettingsDto { Settings = settings, Rows = [.. rows.Where(row => row.TenantId is null || row.TenantId == CurrentTenantId).Select(row => row.Row)] };
        }, () => new AppSettingsDto(), cancellationToken);

    public Task<AppSettingRowDto> Save(AppSettingRowDto request, CancellationToken cancellationToken)
        => Save(() =>
        {
            var saved = Copy(request);
            saved.Version++;

            Remove(request);
            rows!.Add((TenantOf(request), saved));
            Follow(request, request.Value);

            return saved;
        }, cancellationToken);

    public Task Reset(AppSettingRowDto request, CancellationToken cancellationToken)
        => Save(() =>
        {
            Remove(request);
            Follow(request, null);
        }, cancellationToken);

    /// <summary>Not a read of a page, so it doesn't follow the view's data state.</summary>
    public Task<Dictionary<string, string?>> GetClientValues(CancellationToken cancellationToken)
        => Task.FromResult((rows ?? []).Where(row => row.TenantId is null).ToDictionary(row => row.Row.Key, row => row.Row.Value));

    private void Remove(AppSettingRowDto request)
    {
        rows ??= [];
        rows.RemoveAll(row => row.Row.Key == request.Key && row.TenantId == TenantOf(request));
    }

    private Guid? CurrentTenantId =>
        //#if (multitenant == true)
        tenants.Current?.Id;
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    null;
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    private Guid? TenantOf(AppSettingRowDto request) =>
        //#if (multitenant == true)
        request.IsTenantValue ? CurrentTenantId :
        //#endif
        null;

    /// <summary>The assistant's name shows in the view at once, as the tenant's profile brings it to the app's pages.</summary>
    private void Follow(AppSettingRowDto request, string? value)
    {
        //#if (multitenant == true && signalR == true)
        if (request.Key == nameof(SharedSettings.AssistantName))
        {
            tenants.NameAssistant(TenantOf(request), value);
        }
        //#endif
    }
}
