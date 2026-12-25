//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Server.Api.Features.Identity.Configurations;

public partial class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.HasIndex(userRole => new { userRole.RoleId, userRole.UserId }).IsUnique();

        // test@bitfabric.co is the global admin.
        var defaultTestUserId = Guid.Parse("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7");
        var globalAdminRoleId = Guid.Parse("8ff71671-a1d6-5f97-abb9-d87d7b47d6e7");
        builder.HasData(new UserRole { RoleId = globalAdminRoleId, UserId = defaultTestUserId });

        //#if (multitenant == true)
        var willowAdminRoleId = Guid.Parse("7ff71671-a1d6-5f97-abb9-d87d7b47d6e9");
        var willowAdminUserId = Guid.Parse("6ff71671-a1d6-4f97-abb9-d87d7b47d6e5");
        builder.HasData(new UserRole { RoleId = willowAdminRoleId, UserId = willowAdminUserId, TenantId = TenantConfiguration.FallbackTenantId });

        var willowMembersRoleId = Guid.Parse("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8");
        var willowUserId = Guid.Parse("4ff71671-a1d6-4f97-abb9-d87d7b47d6e4");
        builder.HasData(new UserRole { RoleId = willowMembersRoleId, UserId = willowUserId, TenantId = TenantConfiguration.FallbackTenantId });

        var summitAdminRoleId = Guid.Parse("7ff71671-a1d6-5f97-abb9-d87d7b47d6ea");
        var summitAdminUserId = Guid.Parse("3ff71671-a1d6-4f97-abb9-d87d7b47d6e6");
        builder.HasData(new UserRole { RoleId = summitAdminRoleId, UserId = summitAdminUserId, TenantId = TenantConfiguration.SummitTenantId });

        var summitMembersRoleId = Guid.Parse("9ff71672-a1d5-4f97-abb7-d87d6b47d5e9");
        var summitUserId = Guid.Parse("2ff71671-a1d6-4f97-abb9-d87d7b47d6e8");
        builder.HasData(new UserRole { RoleId = summitMembersRoleId, UserId = summitUserId, TenantId = TenantConfiguration.SummitTenantId });
        //#endif
    }
}
