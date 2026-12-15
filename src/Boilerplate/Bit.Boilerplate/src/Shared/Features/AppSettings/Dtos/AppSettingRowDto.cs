//+:cnd:noEmit
namespace Boilerplate.Shared.Features.AppSettings.Dtos;

/// <summary>A value an admin saved for a setting, which overrides its <see cref="EditableSettingDto.DefaultValue"/>.</summary>
public partial class AppSettingRowDto
{
    public string Key { get; set; } = default!;

    /// <summary>Written the way configuration writes it: invariant numbers, <c>d.hh:mm:ss</c> durations, an enum member's name.</summary>
    public string? Value { get; set; }

    //#if (multitenant == true)
    /// <summary>The current tenant's value rather than the whole app's.</summary>
    public bool IsTenantValue { get; set; }
    //#endif

    public long Version { get; set; }
}
