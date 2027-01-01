using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Server.Api.Features.Tenants;

/// <summary>
/// More info at src/Server/Bit.Fabric.Server.Api/Features/Mappers.md
/// </summary>
[Mapper]
public static partial class TenantsMapper
{
    public static partial IQueryable<TenantDto> Project(this IQueryable<Tenant> query);

    public static partial TenantDto Map(this Tenant source);
    // The logo changes only through AttachmentController.UploadTeamLogo, and the deletion's date only through TenantClosing.
    [MapperIgnoreTarget(nameof(@Tenant.LogoId)), MapperIgnoreTarget(nameof(@Tenant.DeletionOn)), MapperIgnoreTarget(nameof(@Tenant.DeletionReminderSentOn))]
    public static partial Tenant Map(this TenantDto source);
    [MapperIgnoreTarget(nameof(@Tenant.LogoId)), MapperIgnoreTarget(nameof(@Tenant.DeletionOn)), MapperIgnoreTarget(nameof(@Tenant.DeletionReminderSentOn))]
    public static partial void Patch(this TenantDto source, Tenant destination);
}
