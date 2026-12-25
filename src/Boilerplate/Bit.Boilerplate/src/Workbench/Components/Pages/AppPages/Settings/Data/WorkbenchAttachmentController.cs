//+:cnd:noEmit
using Boilerplate.Shared.Features.Attachments;
//#if (multitenant == true)
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;
//#endif

namespace Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;

/// <summary>
/// The stand-in for the app's <see cref="IAttachmentController"/>: removing the profile image and the tenant's logo.
/// Uploading one goes to the address the Workbench serves (See WorkbenchProfileImages), as the app's page posts the file itself.
/// </summary>
public sealed class WorkbenchAttachmentController(WorkbenchScenarioState scenarioState, SettingsSampleAccount account
    //#if (multitenant == true)
    , WorkbenchTenants tenants
    //#endif
    )
    : WorkbenchStandIn(scenarioState, "settings"), IAttachmentController
{
    public Task DeleteUserProfileImage(CancellationToken cancellationToken) => Save(account.RemovePicture, cancellationToken);

    //#if (multitenant == true)

    public Task DeleteTenantLogo(CancellationToken cancellationToken) => Save(() => WorkbenchTenantLogos.Remove(tenants.Current!.Id), cancellationToken);
    //#endif
}
