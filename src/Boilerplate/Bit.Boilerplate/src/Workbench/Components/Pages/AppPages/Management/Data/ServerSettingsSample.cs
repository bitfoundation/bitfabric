//+:cnd:noEmit
using Boilerplate.Shared.Features.AppSettings;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Management.Data;

/// <summary>
/// What the App settings page lists: the shared settings, and a sample of the server's own (ServerApiSettings, which the
/// Workbench doesn't reference), with its names, limits and defaults: a duration, a number and a switch of the Security group.
/// </summary>
public sealed class ServerSettingsSample : SharedSettings
{
    [Range(typeof(TimeSpan), "30.00:00:00", "3650.00:00:00")]
    [EditableSetting(nameof(AppStrings.AppSettingAuditRetention), AppSettingGroup.Security, Description = nameof(AppStrings.AppSettingAuditRetentionDescription))]
    public TimeSpan AuditRetention { get; set; } = TimeSpan.FromDays(365);

    public IdentitySample Identity { get; set; } = new();

    public sealed class IdentitySample
    {
        [Range(typeof(TimeSpan), "00:00:30", "1.00:00:00")]
        [EditableSetting(nameof(AppStrings.AppSettingOtpTokenLifetime), AppSettingGroup.Security)]
        public TimeSpan OtpTokenLifetime { get; set; } = TimeSpan.FromMinutes(2);

        [Range(AppQuotas.UNLIMITED, int.MaxValue)]
        [EditableSetting(nameof(AppStrings.AppSettingMaxPrivilegedSessionsCount), AppSettingGroup.Security,
            //#if (multitenant == true)
            Scope = AppSettingScope.Tenant,
            //#endif
            Description = nameof(AppStrings.AppSettingMaxPrivilegedSessionsCountDescription))]
        public int MaxPrivilegedSessionsCount { get; set; } = 3;

        public PasswordSample Password { get; set; } = new();
    }

    public sealed class PasswordSample
    {
        [Range(8, 128)]
        [EditableSetting(nameof(AppStrings.AppSettingPasswordRequiredLength), AppSettingGroup.Security)]
        public int RequiredLength { get; set; } = 8;

        [EditableSetting(nameof(AppStrings.AppSettingPasswordRequireDigit), AppSettingGroup.Security)]
        public bool RequireDigit { get; set; }
    }
}
