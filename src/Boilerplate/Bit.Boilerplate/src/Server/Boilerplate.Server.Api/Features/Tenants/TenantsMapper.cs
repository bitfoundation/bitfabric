using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Server.Api.Features.Tenants;

/// <summary>
/// More info at src/Server/Boilerplate.Server.Api/Features/Mappers.md
/// </summary>
[Mapper]
public static partial class TenantsMapper
{
    public static partial IQueryable<TenantDto> Project(this IQueryable<Tenant> query);

    public static partial TenantDto Map(this Tenant source);
    // The server alone writes the verification token, when the domain was verified and since when its record is gone, and the logo changes only through AttachmentController.UploadTenantLogo.
    [MapperIgnoreTarget(nameof(@Tenant.DomainVerificationToken)), MapperIgnoreTarget(nameof(@Tenant.DomainVerifiedOn)), MapperIgnoreTarget(nameof(@Tenant.DomainRecordMissingSince)), MapperIgnoreTarget(nameof(@Tenant.LogoId))]
    public static partial Tenant Map(this TenantDto source);
    [MapperIgnoreTarget(nameof(@Tenant.DomainVerificationToken)), MapperIgnoreTarget(nameof(@Tenant.DomainVerifiedOn)), MapperIgnoreTarget(nameof(@Tenant.DomainRecordMissingSince)), MapperIgnoreTarget(nameof(@Tenant.LogoId))]
    public static partial void Patch(this TenantDto source, Tenant destination);
}
