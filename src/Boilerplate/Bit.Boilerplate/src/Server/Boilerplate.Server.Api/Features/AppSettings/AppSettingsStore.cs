//+:cnd:noEmit
//#if (multitenant == true)
using System.Collections.Concurrent;
//#endif

namespace Boilerplate.Server.Api.Features.AppSettings;

/// <summary>
/// Every value saved on the App settings page, kept in memory: loaded when the server starts, again every 5 minutes so
/// a save on another server or instance reaches this one (See <see cref="AppSettingsRefresher"/>), and at once after a
/// save here. The whole app's values go to <see cref="AppSettingsConfigurationProvider"/>, so <see cref="IConfiguration"/>
/// and every <see cref="IOptionsMonitor{TOptions}"/> see them.
/// </summary>
public partial class AppSettingsStore
{
    [AutoInject] private IDbContextFactory<AppDbContext> dbContextFactory = default!;
    [AutoInject] private AppSettingsConfigurationProvider configurationProvider = default!;
    //#if (multitenant == true || signalR == true)
    [AutoInject] private IConfiguration configuration = default!;
    //#endif
    //#if (multitenant == true)
    [AutoInject] private IOptionsMonitor<ServerApiSettings> settingsMonitor = default!;
    //#endif

    private readonly SemaphoreSlim reloadLock = new(1, 1);

    /// <summary>The whole app's values, every key included, as saved but for a chat with no key: the clients and Server.Web pick theirs from them.</summary>
    public IReadOnlyDictionary<string, string?> WholeAppValues { get; private set; } = new Dictionary<string, string?>();

    //#if (multitenant == true)
    private volatile TenantsSnapshot tenants = new([], Base: null, new());
    //#endif

    public async Task Reload(CancellationToken cancellationToken)
    {
        await reloadLock.WaitAsync(cancellationToken);

        try
        {
            await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

            var rows = await dbContext.AppSettings.AsNoTracking().ToArrayAsync(cancellationToken);

            //#if (multitenant == true)
            var wholeAppRows = rows.Where(row => row.TenantId is null);
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            var wholeAppRows = rows;
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif

            Dictionary<string, string?> wholeAppValues = new(StringComparer.OrdinalIgnoreCase);

            foreach (var row in wholeAppRows)
            {
                wholeAppValues[row.Key!] = row.Value;
            }

            //#if (signalR == true)
            // Without its key the chat can't answer, so it's off everywhere, whatever is saved
            if (string.IsNullOrWhiteSpace(configuration["AI:OpenAI:ChatApiKey"]))
            {
                wholeAppValues[$"{nameof(FeatureSwitches)}:{nameof(FeatureSwitches.AiChat)}"] = nameof(FeatureAccess.Off);
            }
            //#endif

            WholeAppValues = wholeAppValues;

            //#if (multitenant == true)
            // A tenant's row counts only for a setting its scope lets a tenant change; one left from before its scope
            // narrowed, or one with a value no longer valid, is ignored rather than failing the request.
            tenants = new(rows.Where(row => row.TenantId is not null)
                              .GroupBy(row => row.TenantId!.Value)
                              .Select(group => (TenantId: group.Key, Values: AppSettingsCatalog.Filter(typeof(ServerApiSettings), group.Select(row => KeyValuePair.Create(row.Key!, row.Value)))
                                                                                               .Where(value => AppSettingsCatalog.Find(typeof(ServerApiSettings), value.Key)!.Attribute.Scope is AppSettingScope.Tenant)
                                                                                               .ToArray()))
                              .Where(tenant => tenant.Values.Length > 0)
                              .ToDictionary(tenant => tenant.TenantId, tenant => tenant.Values),
                          Base: null,
                          new());
            //#endif

            configurationProvider.Set(WholeAppValues);
        }
        finally
        {
            reloadLock.Release();
        }
    }

    //#if (multitenant == true)
    /// <summary>Whether a tenant saved a value of its own, without which every request gets the whole app's settings.</summary>
    public bool HasTenantValues => tenants.Values.Count > 0;

    /// <summary>
    /// The settings of <paramref name="tenantId"/>: the whole app's, with the values the tenant saved for the settings
    /// whose scope is <see cref="AppSettingScope.Tenant"/> laid over them, but for a feature it would open further than the
    /// whole app does, or the whole app's alone without a tenant. One instance per tenant until a value changes.
    /// </summary>
    public ServerApiSettings GetSettings(Guid? tenantId)
    {
        var current = settingsMonitor.CurrentValue;
        var snapshot = tenants;

        if (tenantId is null || snapshot.Values.TryGetValue(tenantId.Value, out var values) is false)
            return current;

        if (ReferenceEquals(snapshot.Base, current) is false)
        {
            // appsettings.json or the whole app's values changed since, so every tenant's instance is built again. A
            // reload in between replaced the snapshot with a newer one, which stays.
            var rebuilt = snapshot with { Base = current, ByTenant = new() };
            Interlocked.CompareExchange(ref tenants, rebuilt, snapshot);
            snapshot = rebuilt;
        }

        return snapshot.ByTenant.GetOrAdd(tenantId.Value, _ =>
        {
            ServerApiSettings settings = new();
            configuration.Bind(settings);
            var applied = values.Where(value =>
            {
                var setting = AppSettingsCatalog.Find(typeof(ServerApiSettings), value.Key)!;
                return AppSettingsCatalog.OpensMore(setting, value.Value, AppSettingsCatalog.Format(setting.GetValue(current))) is false;
            });
            new ConfigurationBuilder().AddInMemoryCollection(applied).Build().Bind(settings);
            return settings;
        });
    }

    private sealed record TenantsSnapshot(Dictionary<Guid, KeyValuePair<string, string?>[]> Values, ServerApiSettings? Base, ConcurrentDictionary<Guid, ServerApiSettings> ByTenant);
    //#endif
}
