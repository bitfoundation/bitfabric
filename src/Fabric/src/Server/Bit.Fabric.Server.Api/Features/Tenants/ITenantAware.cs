namespace Bit.Fabric.Server.Api.Features.Tenants;

/// <summary>
/// Entities implementing this interface are tenant scoped:
/// - Reads are protected by a global query filter added in AppDbContext.OnModelCreating (Row level security).
/// - Creates get <see cref="TenantId"/> stamped by AppDbContext as soon as they're added, when it is still default, resolved
///   through TenantProvider - which throws when there is no HttpContext (a background job); a request without a team
///   can't add one. Assign it yourself when the row belongs to a tenant other than the current one
///   (See TenantController.Create as an example).
/// </summary>
public interface ITenantAware
{
    public Guid TenantId { get; set; }

    [ForeignKey(nameof(TenantId))]
    public Tenant? Tenant { get; set; }
}
