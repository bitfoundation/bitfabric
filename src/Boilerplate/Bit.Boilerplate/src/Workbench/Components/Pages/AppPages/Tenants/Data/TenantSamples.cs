using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>
/// The sample tenants (See WorkbenchDemoUsers.TenantKeys): two shops the view's user belongs to, the first still in the
/// app's own brand and the second with a brand of its own, and one that invited them, whose domain has lost its TXT record.
/// </summary>
public static class TenantSamples
{
    public static readonly Guid InvitingTenantId = new(3, 0, 0, new byte[8]);

    public static List<TenantDto> All(Func<string, string> titleOf) =>
    [
        new()
        {
            Id = WorkbenchClaims.TenantId,
            Name = "willow",
            Title = titleOf(WorkbenchDemoUsers.TenantKeys[0]),
            Domain = "willow.example.com",
            DomainVerificationToken = VerificationToken,
            DomainVerifiedOn = DateTimeOffset.UtcNow.AddDays(-40),
            CurrentUserMembershipStatus = TenantMembershipStatus.Member,
            Version = 1
        },
        new()
        {
            Id = WorkbenchTenantLogos.BrandedTenantId,
            Name = "summit",
            Title = titleOf(WorkbenchDemoUsers.TenantKeys[1]),
            Domain = "summit.example.com",
            DomainVerificationToken = VerificationToken,
            AccentColor = "#C2410C",
            CurrentUserMembershipStatus = TenantMembershipStatus.Member,
            Version = 1
        },
        new()
        {
            Id = InvitingTenantId,
            Name = "leiden-shop",
            Title = "Leiden shop",
            Domain = "leiden.example.com",
            DomainVerificationToken = VerificationToken,
            DomainVerifiedOn = DateTimeOffset.UtcNow.AddDays(-200),
            DomainRecordMissingSince = DateTimeOffset.UtcNow.AddDays(-2),
            CurrentUserMembershipStatus = TenantMembershipStatus.Invited,
            Version = 1
        }
    ];

    /// <summary>What the TXT record of a domain has to hold.</summary>
    public const string VerificationToken = "app-verification=6f1c2a9e";
}
