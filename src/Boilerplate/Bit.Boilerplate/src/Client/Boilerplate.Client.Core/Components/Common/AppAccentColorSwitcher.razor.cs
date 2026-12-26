//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Common;

public partial class AppAccentColorSwitcher
{
    [AutoInject] private BitAccentColorConfig appConfig = default!;

    [Parameter] public string? Class { get; set; }

    //#if (multitenant == true)
    [CascadingParameter] public TenantProfileDto? TenantProfile { get; set; }
    //#endif

    private BitAccentColorConfig Config =>
        //#if (multitenant == true)
        TenantProfile?.AccentColor is { } tenantColor ? new()
        {
            Accents = TenantAccentStyle.GetAccents(tenantColor),
            Persistence = appConfig.Persistence,
            FirstPaintStrategy = appConfig.FirstPaintStrategy
        } :
        //#endif
        appConfig;

    /// <summary>The first color clears the picked one, so it shows the color the app has then.</summary>
    private string? FirstSwatchStyle =>
        //#if (multitenant == true)
        TenantProfile?.AccentColor is { } tenantColor ? $"--bit-acs-ntr:{tenantColor}" :
        //#endif
        null;
}
