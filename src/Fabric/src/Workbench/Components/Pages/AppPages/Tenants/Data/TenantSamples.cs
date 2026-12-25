using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>
/// The sample tenants (See WorkbenchDemoUsers.TenantKeys): the store, which the view's user belongs to, and the head office,
/// which invited them.
/// </summary>
public static class TenantSamples
{
    public static List<TenantDto> All(Func<string, string> titleOf) =>
    [
        new()
        {
            Id = WorkbenchClaims.TenantId,
            Name = "store",
            Title = titleOf(WorkbenchDemoUsers.TenantKeys[0]),
            WebsiteUrl = "https://store.example.com",
            CanCurrentUserEdit = true,
            CurrentUserMembershipStatus = TenantMembershipStatus.Member,
            Version = 1
        },
        new()
        {
            Id = new(2, 0, 0, new byte[8]),
            Name = "head-office",
            Title = titleOf(WorkbenchDemoUsers.TenantKeys[1]),
            CurrentUserMembershipStatus = TenantMembershipStatus.Invited,
            Version = 1
        }
    ];
}
