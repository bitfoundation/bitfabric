//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components.Pages.Tenants;

public partial class TenantBrandCard
{
    private string Text =>
        //#if (signalR == true)
        Localizer[nameof(AppStrings.TenantBrandCardText)];
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    Localizer[nameof(AppStrings.TenantBrandCardTextWithoutAssistant)];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif
}
