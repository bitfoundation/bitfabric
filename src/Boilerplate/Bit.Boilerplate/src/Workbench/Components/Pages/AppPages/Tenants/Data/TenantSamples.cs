using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>
/// The sample tenants (See WorkbenchDemoUsers.TenantKeys): two shops the view's user belongs to, the first still in the
/// app's own brand and the second with a brand of its own, one that invited them, whose domain has lost its TXT record,
/// one that disabled their access, and one that is closed. My tenants' <see cref="Switch"/> picks fewer or more of them.
/// </summary>
public static class TenantSamples
{
    public const string Switch = "tenants";

    public const string EveryKindCase = "every-kind";
    public const string InvitedCase = "invited";
    public const string NoneCase = "none";
    public const string ManyCase = "many";

    public static readonly Guid InvitingTenantId = new(3, 0, 0, new byte[8]);

    /// <summary>The tenants of a view whose <see cref="Switch"/> has this value.</summary>
    public static List<TenantDto> Of(string? tenantsCase, Func<string, string> titleOf) => tenantsCase switch
    {
        InvitedCase => All(titleOf).FindAll(tenant => tenant.Id == InvitingTenantId),
        NoneCase => [],
        ManyCase => [.. All(titleOf), .. More()],
        _ => All(titleOf)
    };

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
        },
        new()
        {
            Id = new(4, 0, 0, new byte[8]),
            Name = "hoorn-shop",
            Title = "Hoorn shop",
            CurrentUserMembershipStatus = TenantMembershipStatus.Disabled,
            Version = 1
        },
        new()
        {
            Id = new(20, 0, 0, new byte[8]),
            Name = "breda-shop",
            Title = "Breda shop",
            IsActive = false,
            DeletionOn = DateTimeOffset.UtcNow.AddDays(12),
            CurrentUserMembershipStatus = TenantMembershipStatus.Member,
            Version = 1
        }
    ];

    /// <summary>Four more, with the longest name (63 characters) and the longest title (64) a tenant can have.</summary>
    private static IEnumerable<TenantDto> More()
    {
        (string Name, string? Title, string? Domain)[] tenants =
        [
            ("internationalharbourandcanalshippingbrokerageandinsurancegroups", null, null),
            ("amsterdam-rotterdam-utrecht", "The Amsterdam, Rotterdam, and Utrecht Outdoor and Travel Company", "shop.amsterdamrotterdamutrechtoutdoorandtravel.example.com"),
            ("delft-shop", "Delft shop", null),
            ("zwolle-shop", "Zwolle shop", null)
        ];

        return tenants.Select((tenant, index) => new TenantDto
        {
            Id = new(index + 5, 0, 0, new byte[8]),
            Name = tenant.Name,
            Title = tenant.Title,
            Domain = tenant.Domain,
            DomainVerificationToken = tenant.Domain is null ? null : VerificationToken,
            CurrentUserMembershipStatus = TenantMembershipStatus.Member,
            Version = 1
        });
    }

    /// <summary>What the TXT record of a domain has to hold.</summary>
    public const string VerificationToken = "app-verification=6f1c2a9e";
}
