using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>
/// The sample tenants (See WorkbenchDemoUsers.TenantKeys): the store, which the view's user belongs to, the head office, which
/// invited them, and one that is closed.
/// </summary>
public static class TenantSamples
{
    /// <summary>One who hasn't answered and one who left, who may both enter the tenant.</summary>
    public static List<TenantInvitationDto> Invitations() =>
    [
        new() { UserId = new(6, 0, 0, new byte[8]), InvitedAs = "lena@example.com", DisplayName = "lena@example.com" },
        new() { UserId = new(7, 0, 0, new byte[8]), DisplayName = "Omar Haddad", HasLeft = true }
    ];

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
        },
        new()
        {
            Id = new(3, 0, 0, new byte[8]),
            Name = "bluebird",
            Title = "Bluebird",
            IsActive = false,
            DeletionOn = DateTimeOffset.UtcNow.AddDays(12),
            CurrentUserMembershipStatus = TenantMembershipStatus.Member,
            Version = 1
        }
    ];
}
