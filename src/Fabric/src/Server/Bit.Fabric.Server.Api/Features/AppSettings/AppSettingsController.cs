using System.Text.RegularExpressions;
using Bit.Fabric.Server.Api.Features.Caching;
using Bit.Fabric.Server.Shared;
using Bit.Fabric.Server.Shared.Infrastructure.Services;
using Bit.Fabric.Shared.Features.AppSettings;
using Bit.Fabric.Shared.Features.AppSettings.Dtos;

namespace Bit.Fabric.Server.Api.Features.AppSettings;

[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]"), Authorize]
public partial class AppSettingsController : AppControllerBase, IAppSettingsController
{
    [AutoInject] private AppSettingsStore store = default!;
    [AutoInject] private IConfiguration configuration = default!;
    [AutoInject] private IBackgroundJobClient backgroundJobClient = default!;
    [AutoInject] private ResponseCacheService responseCacheService = default!;
    [AutoInject] private IOptionsMonitor<ServerApiSettings> settingsMonitor = default!;

    [HttpGet]
    [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AppFeatures.Management.AppSettings_Manage)]
    [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<AppSettingsDto> GetSettings(CancellationToken cancellationToken)
    {
        var settings = AppSettingsCatalog.ToDtos(typeof(ServerApiSettings), configuration);

        var canChangeWholeApp = CanChangeWholeApp();
        var tenantId = TenantProvider.GetCurrentTenantId();
        var wholeApp = settingsMonitor.CurrentValue;

        foreach (var setting in settings)
        {
            setting.WholeAppValue = AppSettingsCatalog.Format(AppSettingsCatalog.Find(typeof(ServerApiSettings), setting.Key)!.GetValue(wholeApp));
        }

        // The whole app's settings are the global admins' alone, to see as well as to change.
        settings = [.. settings.Where(setting => canChangeWholeApp || setting.Scope is AppSettingScope.Tenant)];

        var rows = await DbContext.AppSettings
            .Where(row => row.TenantId == tenantId || (row.TenantId == null && canChangeWholeApp))
            .Select(row => new AppSettingRowDto
            {
                Key = row.Key!,
                Value = row.Value,
                IsTenantValue = row.TenantId != null,
                Version = row.Version
            })
            .ToListAsync(cancellationToken);

        return new() { Settings = settings, Rows = rows };
    }

    [HttpPost]
    [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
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
                TenantId = request.IsTenantValue ? TenantProvider.GetCurrentTenantId() : null,
            };

            await DbContext.AppSettings.AddAsync(row, cancellationToken);
        }
        else
        {
            row.Version = request.Version;
        }

        row.Value = request.Value;

        await SaveAndApply(request, cancellationToken);

        return new()
        {
            Key = row.Key!,
            Value = row.Value,
            IsTenantValue = row.TenantId is not null,
            Version = row.Version
        };
    }

    [HttpPost]
    [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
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

        await SaveAndApply(request, cancellationToken);
    }

    [HttpGet, AllowAnonymous]
    [AppResponseCache(MaxAge = 60, SharedMaxAge = 60 * 5, UserAgnostic = true, TenantAgnostic = true)]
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

        if (request.IsTenantValue)
        {
            if (setting?.Attribute.Scope is not AppSettingScope.Tenant)
                throw new BadRequestException();

            return setting;
        }

        if (CanChangeWholeApp() is false)
            throw new ForbiddenException();

        return setting;
    }

    private async Task<AppSetting?> FindRow(AppSettingRowDto request, CancellationToken cancellationToken)
    {
        Guid? tenantId = request.IsTenantValue ? TenantProvider.GetCurrentTenantId() : null;

        return await DbContext.AppSettings.FirstOrDefaultAsync(row => row.Key == request.Key
            && row.TenantId == tenantId
            , cancellationToken);
    }

    /// <summary>
    /// This server applies the change at once, and the others when they next load (See <see cref="AppSettingsRefresher"/>).
    /// A whole app's value may show in any cached page or answer, so all of them are purged, and again once every server
    /// and Server.Web have loaded it, since one that hadn't yet may have cached the old value meanwhile.
    /// </summary>
    private async Task SaveAndApply(AppSettingRowDto request, CancellationToken cancellationToken)
    {
        string[] tags = request.IsTenantValue ? [] : [AppResponseCachePolicy.AllResponsesCacheTag];

        await DbContext.PurgeOnceSaved(tags, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);

        await store.Reload(cancellationToken);

        if (request.IsTenantValue)
            return;

        await responseCacheService.PurgeNow(tags);

        backgroundJobClient.Schedule<ResponseCacheService>(service => service.PurgeCacheTags(tags), 2 * AppSettingsRefresher.Interval + TimeSpan.FromMinutes(1));
    }

    private bool CanChangeWholeApp() => User.HasFeature(AppFeatures.Management.Tenant_Manage_Global);

    /// <summary>A setting of the server's own classes, which the clients never read.</summary>
    private static bool IsServerOnly(Type declaringType) => typeof(ServerSharedSettings).IsAssignableFrom(declaringType);

    [GeneratedRegex("^[A-Za-z0-9_]+(:[A-Za-z0-9_]+)*$")]
    private static partial Regex SettingKey();
}
