using Boilerplate.Shared.Features.Audit.Dtos;

namespace Boilerplate.Shared.Features.Audit;

/// <summary>
/// The activity log's rows, newest first, filtered and paged with OData: a user's own, which needs no feature, and the tenant's
/// and an item's, which need <see cref="AppFeatures.Management.Audit_View"/>.
/// </summary>
[Route("api/v1/[controller]/[action]/"), AuthorizedApi]
public interface IAuditController : IAppController
{
    /// <summary>What the user did and what was done to their account. Another person's device and IP are left out.</summary>
    [HttpGet]
    Task<PagedResponse<AuditEntryDto>> GetMine(CancellationToken cancellationToken) => default!;

    [HttpGet]
    Task<PagedResponse<AuditEntryDto>> GetLog(CancellationToken cancellationToken) => default!;

    /// <summary>The people who have rows in <see cref="GetLog"/>.</summary>
    [HttpGet]
    Task<List<AuditPersonDto>> GetPeople(CancellationToken cancellationToken);

    [HttpGet("{itemType}/{itemId}")]
    Task<PagedResponse<AuditEntryDto>> GetItemHistory(AuditItemType itemType, string itemId, CancellationToken cancellationToken) => default!;
}
