using Bit.Fabric.Shared.Features.Tenants.Dtos;
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>The view's own <see cref="TenantSamples"/>, and the one of them it's in, kept with what the view's device keeps.</summary>
public sealed class WorkbenchTenants(WorkbenchDeviceStore deviceStore, IStringLocalizer<WorkbenchStrings> localizer)
{
    private const string TenantItem = "tenant";

    public const int ClosingDays = 30;

    private readonly HashSet<Guid> left = [];

    private List<TenantDto> All => field ??= TenantSamples.All(key => localizer[key]);

    public TenantDto Current => All.Find(tenant => tenant.DeletionOn is null && tenant.Id.ToString() == deviceStore.Items.GetValueOrDefault(TenantItem))
        ?? All.Find(tenant => tenant.DeletionOn is null)
        ?? All[0];

    /// <summary>
    /// As the server lists them for the view's user: one they left is an invitation again, and a global admin, who gets every
    /// tenant, has no membership in one they never joined.
    /// </summary>
    public List<TenantDto> ListFor(WorkbenchDemoUser user) => TenantSamples.All(key => localizer[key]).ConvertAll(tenant =>
    {
        if (left.Contains(tenant.Id))
        {
            tenant.CurrentUserMembershipStatus = TenantMembershipStatus.Invited;
        }
        else if (tenant.Id == Current.Id)
        {
            tenant.CurrentUserMembershipStatus = TenantMembershipStatus.Member;
        }
        else if (tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Invited && user.Role is AppRoles.GlobalAdmin)
        {
            tenant.CurrentUserMembershipStatus = TenantMembershipStatus.None;
        }

        var known = All.Find(t => t.Id == tenant.Id)!;
        (tenant.IsActive, tenant.DeletionOn) = (known.IsActive, known.DeletionOn);

        if (user.Role is AppRoles.GlobalAdmin or AppRoles.TenantAdmin && tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Member)
        {
            tenant.ClosingDays = ClosingDays;
        }

        return tenant;
    });

    /// <summary>Entering a tenant that invited the user accepts the invitation, as on the server.</summary>
    public void Enter(Guid tenantId)
    {
        left.Remove(tenantId);
        deviceStore.SetItem(TenantItem, tenantId.ToString());
    }

    public TenantDto Close(Guid tenantId)
    {
        var tenant = All.Single(tenant => tenant.Id == tenantId);
        (tenant.IsActive, tenant.DeletionOn) = (false, DateTimeOffset.UtcNow.AddDays(ClosingDays));
        return tenant;
    }

    public TenantDto OpenAgain(Guid tenantId)
    {
        var tenant = All.Single(tenant => tenant.Id == tenantId);
        (tenant.IsActive, tenant.DeletionOn) = (true, null);
        return tenant;
    }

    public void Leave(Guid tenantId) => left.Add(tenantId);

    public void Replace(TenantDto tenant) => All[All.FindIndex(t => t.Id == tenant.Id)] = tenant;
}
