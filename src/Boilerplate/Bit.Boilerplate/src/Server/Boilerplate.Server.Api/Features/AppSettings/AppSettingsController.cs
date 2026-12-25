//+:cnd:noEmit
using System.Text.RegularExpressions;
using Boilerplate.Shared.Features.AppSettings;
using Boilerplate.Shared.Features.AppSettings.Dtos;
using Boilerplate.Server.Shared;

namespace Boilerplate.Server.Api.Features.AppSettings;

[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]"), Authorize]
public partial class AppSettingsController : AppControllerBase, IAppSettingsController
{
    [AutoInject] private AppSettingsStore store = default!;
    [AutoInject] private IConfiguration configuration = default!;
    [AutoInject] private IBackgroundJobClient backgroundJobClient = default!;
    [AutoInject] private ResponseCacheService responseCacheService = default!;
    //#if (multitenant == true)
    [AutoInject] private IOptionsMonitor<ServerApiSettings> settingsMonitor = default!;
    //#endif

    [HttpGet]
    //#if (multitenant == true)
    [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
    //#endif
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AppFeatures.Management.AppSettings_Manage)]
    [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<AppSettingsDto> GetSettings(CancellationToken cancellationToken)
    {
        var settings = AppSettingsCatalog.ToDtos(typeof(ServerApiSettings), configuration);

        //#if (multitenant == true)
        var canChangeWholeApp = CanChangeWholeApp();
        var tenantId = TenantProvider.GetCurrentTenantId();
        var wholeApp = settingsMonitor.CurrentValue;

        foreach (var setting in settings)
        {
            setting.WholeAppValue = AppSettingsCatalog.Format(AppSettingsCatalog.Find(typeof(ServerApiSettings), setting.Key)!.GetValue(wholeApp));
        }

        // The whole app's settings are the global admins' alone, to see as well as to change.
        settings = [.. settings.Where(setting => canChangeWholeApp || setting.Scope is AppSettingScope.Tenant)];
        //#endif

        var rows = await DbContext.AppSettings
            //#if (multitenant == true)
            .Where(row => row.TenantId == tenantId || (row.TenantId == null && canChangeWholeApp))
            //#endif
            .Select(row => new AppSettingRowDto
            {
                Key = row.Key!,
                Value = row.Value,
                //#if (multitenant == true)
                IsTenantValue = row.TenantId != null,
                //#endif
                Version = row.Version
            })
            .ToListAsync(cancellationToken);

        return new() { Settings = settings, Rows = rows };
    }

    [HttpPost]
    //#if (multitenant == true)
    [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
    //#endif
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AppFeatures.Management.AppSettings_Manage)]
    [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<AppSettingRowDto> Save(AppSettingRowDto request, CancellationToken cancellationToken)
    {
        var setting = EnsureCanChange(request);

        if (setting is not null)
        {
            var errors = AppSettingsCatalog.Validate(setting, request.Value, Localizer);

            if (errors.Count > 0)
                throw new ResourceValidationException(errors.ToArray());
        }
        else if (request.Value?.Length > AppSettingsCatalog.MaxValueLength)
        {
            throw new ResourceValidationException(Localizer[nameof(AppStrings.MaxLengthAttribute_ValidationError), request.Key, AppSettingsCatalog.MaxValueLength]);
        }

        var row = await FindRow(request, cancellationToken);

        if (row is null)
        {
            row = new()
            {
                Key = setting?.Key ?? request.Key,
                //#if (multitenant == true)
                TenantId = request.IsTenantValue ? TenantProvider.GetCurrentTenantId() : null,
                //#endif
            };

            await DbContext.AppSettings.AddAsync(row, cancellationToken);
        }
        else
        {
            row.Version = request.Version;
        }

        row.Value = request.Value;

        await DbContext.SaveChangesAsync(cancellationToken);

        await Applied(request, cancellationToken);

        return new()
        {
            Key = row.Key!,
            Value = row.Value,
            //#if (multitenant == true)
            IsTenantValue = row.TenantId is not null,
            //#endif
            Version = row.Version
        };
    }

    [HttpPost]
    //#if (multitenant == true)
    [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
    //#endif
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AppFeatures.Management.AppSettings_Manage)]
    [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task Reset(AppSettingRowDto request, CancellationToken cancellationToken)
    {
        EnsureCanChange(request);

        var row = await FindRow(request, cancellationToken)
            ?? throw new ResourceNotFoundException();

        row.Version = request.Version;

        DbContext.AppSettings.Remove(row);

        await DbContext.SaveChangesAsync(cancellationToken);

        await Applied(request, cancellationToken);
    }

    [HttpGet, AllowAnonymous]
    [AppResponseCache(MaxAge = 60, SharedMaxAge = 60 * 5, UserAgnostic = true
        //#if (multitenant == true)
        , TenantAgnostic = true
        //#endif
        )]
    public Task<Dictionary<string, string?>> GetClientValues(CancellationToken cancellationToken)
    {
        return Task.FromResult(store.WholeAppValues.Where(value => AppSettingsCatalog.Find(typeof(ServerApiSettings), value.Key) is not { } setting || IsServerOnly(setting.DeclaringType) is false)
                                                   .ToDictionary(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The setting <paramref name="request"/> changes, when the server's classes declare it, after checking the caller
    /// may change it there; null for a key only Server.Web or a client reads, which is the whole app's alone.
    /// </summary>
    private EditableSetting? EnsureCanChange(AppSettingRowDto request)
    {
        if (string.IsNullOrEmpty(request.Key) || request.Key.Length > AppSettingsCatalog.MaxKeyLength || SettingKey().IsMatch(request.Key) is false)
            throw new BadRequestException();

        var setting = AppSettingsCatalog.Find(typeof(ServerApiSettings), request.Key);

        //#if (multitenant == true)
        if (request.IsTenantValue)
        {
            if (setting?.Attribute.Scope is not AppSettingScope.Tenant)
                throw new BadRequestException();

            return setting;
        }

        if (CanChangeWholeApp() is false)
            throw new ForbiddenException();
        //#endif

        return setting;
    }

    private async Task<AppSetting?> FindRow(AppSettingRowDto request, CancellationToken cancellationToken)
    {
        //#if (multitenant == true)
        Guid? tenantId = request.IsTenantValue ? TenantProvider.GetCurrentTenantId() : null;

        //#endif
        return await DbContext.AppSettings.FirstOrDefaultAsync(row => row.Key == request.Key
            //#if (multitenant == true)
            && row.TenantId == tenantId
            //#endif
            , cancellationToken);
    }

    /// <summary>
    /// This server applies the change at once, and the others when they next load (See <see cref="AppSettingsRefresher"/>).
    /// A whole app's value may show in any cached page or answer, so all of them are purged, and again once every server
    /// and Server.Web have loaded it, since one that hadn't yet may have cached the old value meanwhile.
    //#if (multitenant == true)
    /// A tenant's value shows in its own pages alone, so only those are.
    //#endif
    /// </summary>
    private async Task Applied(AppSettingRowDto request, CancellationToken cancellationToken)
    {
        await store.Reload(cancellationToken);

        var everyServerHasIt = 2 * AppSettingsRefresher.Interval + TimeSpan.FromMinutes(1);

        //#if (multitenant == true)
        if (request.IsTenantValue)
        {
            var tenantId = TenantProvider.GetCurrentTenantId();
            var tenant = await DbContext.Tenants.Where(t => t.Id == tenantId).Select(t => new { t.Name, t.Domain }).FirstAsync(cancellationToken);
            string?[] names = [tenant.Name], domains = [tenant.Domain];

            await responseCacheService.PurgeTenantResponses(tenantId, names, domains);

            backgroundJobClient.Schedule<ResponseCacheService>(service => service.PurgeTenantResponses(tenantId, names, domains), everyServerHasIt);
            return;
        }

        //#endif
        await responseCacheService.PurgeAllResponses();

        backgroundJobClient.Schedule<ResponseCacheService>(service => service.PurgeAllResponses(), everyServerHasIt);
    }

    //#if (multitenant == true)
    private bool CanChangeWholeApp() => User.HasFeature(AppFeatures.Management.Tenant_Manage_Global);

    //#endif
    /// <summary>A setting of the server's own classes, which the clients never read.</summary>
    private static bool IsServerOnly(Type declaringType) => typeof(ServerSharedSettings).IsAssignableFrom(declaringType);

    [GeneratedRegex("^[A-Za-z0-9_]+(:[A-Za-z0-9_]+)*$")]
    private static partial Regex SettingKey();
}
