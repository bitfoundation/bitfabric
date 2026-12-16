namespace Boilerplate.Shared.Features.Audit.Dtos;

/// <summary>One row of the activity log: who did what to which item, when, from where, and each field it changed.</summary>
public partial class AuditEntryDto
{
    public Guid Id { get; set; }

    public DateTimeOffset At { get; set; }

    /// <summary>Null for the app's own work and for a failed sign-in, whoever tried.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Null when <see cref="UserId"/> is a user who was deleted since.</summary>
    public string? UserName { get; set; }

    public string? UserEmail { get; set; }

    public AuditAction Action { get; set; }

    public AuditItemType ItemType { get; set; }

    public string? ItemId { get; set; }

    /// <summary>The item's name when the row was written.</summary>
    public string? ItemTitle { get; set; }

    /// <summary>The user whose account the row touches, who sees it in their own activity even when someone else did it.</summary>
    public Guid? AboutUserId { get; set; }

    public string? AboutUserName { get; set; }

    public List<AuditChangeDto> Changes { get; set; } = [];

    public string? Device { get; set; }

    public string? Ip { get; set; }

    /// <summary>A sign-in from an IP the user hadn't signed in from in a year, which sent them a New sign-in message.</summary>
    public bool Alerted { get; set; }
}
