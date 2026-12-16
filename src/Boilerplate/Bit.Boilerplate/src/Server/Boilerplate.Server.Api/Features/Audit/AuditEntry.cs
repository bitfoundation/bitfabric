//+:cnd:noEmit
using System.ComponentModel.DataAnnotations.Schema;
using Boilerplate.Shared.Features.Audit;

namespace Boilerplate.Server.Api.Features.Audit;

/// <summary>
/// One row of the activity log (See specs/audit-log.md). Rows are only ever added, in the same SaveChanges as the change
/// they record; <see cref="AppDbContext"/> refuses to change or delete one, and only the retention job and personal data
/// erasure touch them afterwards. No foreign key on <see cref="UserId"/> or <see cref="ItemId"/>: a row outlives both.
/// </summary>
public partial class AuditEntry
{
    public Guid Id { get; set; }

    //#if (multitenant == true)
    /// <summary>The tenant whose log shows the row; null for what belongs to no tenant, such as the whole app's settings.</summary>
    public Guid? TenantId { get; set; }
    //#endif

    public DateTimeOffset At { get; set; }

    /// <summary>Who did it; null for the app's own work and for a failed sign-in.</summary>
    public Guid? UserId { get; set; }

    public AuditAction Action { get; set; }

    public AuditItemType ItemType { get; set; }

    [MaxLength(64)]
    public string? ItemId { get; set; }

    /// <summary>The item's name at the time.</summary>
    [MaxLength(256)]
    public string? ItemTitle { get; set; }

    /// <summary>Whose account the row touches.</summary>
    public Guid? AboutUserId { get; set; }

    public List<AuditChangeDto> Changes { get; set; } = [];

    [MaxLength(128)]
    public string? Device { get; set; }

    [MaxLength(64)]
    public string? Ip { get; set; }

    /// <summary>A sign-in from an IP the user hadn't signed in from in a year, which sent them a New sign-in message.</summary>
    public bool Alerted { get; set; }

    /// <summary>Written by the recorder for a change of an entity, rather than added by the code for an event.</summary>
    [NotMapped]
    internal bool Recorded { get; set; }
}
