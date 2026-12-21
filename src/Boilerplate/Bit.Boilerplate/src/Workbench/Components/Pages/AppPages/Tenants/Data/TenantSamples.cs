using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>
/// The sample tenants (See WorkbenchDemoUsers.TenantKeys): the store, on a domain of its own, which the view's user belongs to,
/// and the head office, which invited them, on a domain not verified yet.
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
            Domain = "store.example.com",
            DomainVerifiedOn = DateTimeOffset.UtcNow.AddDays(-40),
            CurrentUserMembershipStatus = TenantMembershipStatus.Member,
            Version = 1
        },
        new()
        {
            Id = new(2, 0, 0, new byte[8]),
            Name = "head-office",
            Title = titleOf(WorkbenchDemoUsers.TenantKeys[1]),
            Domain = "office.example.com",
            DomainVerificationToken = "app-verification=6f1c2a9e",
            CurrentUserMembershipStatus = TenantMembershipStatus.Invited,
            Version = 1
        }
    ];
}
