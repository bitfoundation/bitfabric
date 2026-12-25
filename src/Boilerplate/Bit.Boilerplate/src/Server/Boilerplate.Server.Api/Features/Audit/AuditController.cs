//+:cnd:noEmit

namespace Boilerplate.Server.Api.Features.Audit;

[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
public partial class AuditController : AppControllerBase, IAuditController
{
    [HttpGet]
    public async Task<PagedResponse<AuditEntryDto>> GetMine(ODataQueryOptions<AuditEntryDto> odataQuery, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        return await Project(DbContext.AuditEntries.Where(e => e.UserId == userId || e.AboutUserId == userId), viewerId: userId)
            .ToPagedResponse(odataQuery, cancellationToken);
    }

    [HttpGet]
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS),
        Authorize(Policy = AuthPolicies.ELEVATED_ACCESS),
        //#if (multitenant == true)
        Authorize(Policy = AuthPolicies.TENANT_SELECTED),
        //#endif
        Authorize(Policy = AppFeatures.Management.Audit_View)]
    public async Task<PagedResponse<AuditEntryDto>> GetLog(ODataQueryOptions<AuditEntryDto> odataQuery, CancellationToken cancellationToken)
    {
        return await Project(TenantRows(), viewerId: null).ToPagedResponse(odataQuery, cancellationToken);
    }

    [HttpGet]
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS),
        Authorize(Policy = AuthPolicies.ELEVATED_ACCESS),
        //#if (multitenant == true)
        Authorize(Policy = AuthPolicies.TENANT_SELECTED),
        //#endif
        Authorize(Policy = AppFeatures.Management.Audit_View)]
    public async Task<List<AuditPersonDto>> GetPeople(CancellationToken cancellationToken)
    {
        var userIds = TenantRows().Where(e => e.UserId != null).Select(e => e.UserId!.Value).Distinct();

        return await DbContext.Users
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new AuditPersonDto { Id = u.Id, Name = u.FullName ?? u.Email ?? u.PhoneNumber ?? u.UserName })
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);
    }

    [HttpGet("{itemType}/{itemId}")]
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS),
        Authorize(Policy = AuthPolicies.ELEVATED_ACCESS),
        //#if (multitenant == true)
        Authorize(Policy = AuthPolicies.TENANT_SELECTED),
        //#endif
        Authorize(Policy = AppFeatures.Management.Audit_View)]
    public async Task<PagedResponse<AuditEntryDto>> GetItemHistory(AuditItemType itemType, string itemId, ODataQueryOptions<AuditEntryDto> odataQuery, CancellationToken cancellationToken)
    {
        return await Project(TenantRows().Where(e => e.ItemType == itemType && e.ItemId == itemId), viewerId: null)
            .ToPagedResponse(odataQuery, cancellationToken);
    }

    /// <summary>
    /// The rows of the tenant the user is signed into, a global admin's included, and for a global admin the whole app's,
    /// which belong to no tenant, such as its settings (See specs/audit-log.md).
    /// </summary>
    private IQueryable<AuditEntry> TenantRows()
    {
        //#if (multitenant == true)
        var tenantId = User.GetTenantId();
        var seesTheWholeApp = User.IsInRole(AppRoles.GlobalAdmin);
        return DbContext.AuditEntries.Where(e => e.TenantId == tenantId || (seesTheWholeApp && e.TenantId == null));
        //#else
        return DbContext.AuditEntries;
        //#endif
    }

    /// <summary>
    /// With <paramref name="viewerId"/>, another person's device and IP stay out, and their email unless it is the only name they
    /// have: the viewer learns who acted on their account, not where that person was. A failed sign-in has nobody behind it, and keeps both.
    /// </summary>
    private IQueryable<AuditEntryDto> Project(IQueryable<AuditEntry> rows, Guid? viewerId)
    {
        var showsOrigin = viewerId is null;

        return rows.Select(e => new AuditEntryDto
        {
            Id = e.Id,
            At = e.At,
            UserId = e.UserId,
            UserName = DbContext.Users.Where(u => u.Id == e.UserId).Select(u => u.FullName ?? u.Email ?? u.PhoneNumber ?? u.UserName).FirstOrDefault(),
            UserEmail = showsOrigin || e.UserId == viewerId ? DbContext.Users.Where(u => u.Id == e.UserId).Select(u => u.Email).FirstOrDefault() : null,
            Action = e.Action,
            ItemType = e.ItemType,
            ItemId = e.ItemId,
            ItemTitle = e.ItemTitle,
            AboutUserId = e.AboutUserId,
            AboutUserName = DbContext.Users.Where(u => u.Id == e.AboutUserId).Select(u => u.FullName ?? u.Email ?? u.PhoneNumber ?? u.UserName).FirstOrDefault(),
            Changes = e.Changes,
            Device = showsOrigin || e.UserId == null || e.UserId == viewerId ? e.Device : null,
            Ip = showsOrigin || e.UserId == null || e.UserId == viewerId ? e.Ip : null,
            Alerted = e.Alerted
        });
    }
}
