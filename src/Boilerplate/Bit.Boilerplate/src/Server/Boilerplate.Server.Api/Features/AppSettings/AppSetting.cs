//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Server.Api.Features.AppSettings;

/// <summary>
/// A value an admin saved on the App settings page for a setting <see cref="AppSettingsCatalog"/> describes. It overrides
/// the configuration's value of <see cref="Key"/>, for the whole app or, with a <see cref="TenantId"/>, for one tenant.
/// Not <c>ITenantAware</c>: a request reads the whole app's rows and its tenant's together (See <see cref="AppSettingsStore"/>).
/// </summary>
public partial class AppSetting
{
    public Guid Id { get; set; }

    //#if (multitenant == true)
    /// <summary>Null for the whole app's value.</summary>
    public Guid? TenantId { get; set; }

    [ForeignKey(nameof(TenantId))]
    public Tenant? Tenant { get; set; }
    //#endif

    /// <summary>The setting's configuration path, such as <c>Identity:Password:RequiredLength</c>.</summary>
    [Required, MaxLength(AppSettingsCatalog.MaxKeyLength)]
    public string? Key { get; set; }

    /// <summary>Written the way configuration writes it (See <see cref="AppSettingsCatalog.Format"/>).</summary>
    [MaxLength(AppSettingsCatalog.MaxValueLength)]
    public string? Value { get; set; }

    public long Version { get; set; }
}
