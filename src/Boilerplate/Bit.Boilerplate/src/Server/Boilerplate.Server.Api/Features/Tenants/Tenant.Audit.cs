namespace Boilerplate.Server.Api.Features.Tenants;

public partial class Tenant : IAuditable
{
    AuditItemType IAuditable.AuditItemType => AuditItemType.Tenant;

    string? IAuditable.AuditTitle => Title ?? Name;
}
