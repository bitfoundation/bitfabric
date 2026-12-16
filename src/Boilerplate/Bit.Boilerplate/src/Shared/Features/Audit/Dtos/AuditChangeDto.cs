namespace Boilerplate.Shared.Features.Audit.Dtos;

/// <summary>One field of an item: what it held before and after. Null when it held nothing, and for a secret's value.</summary>
public partial class AuditChangeDto
{
    public AuditChangeDto() { }

    public AuditChangeDto(string field, string? before, string? after)
    {
        Field = field;
        Before = before;
        After = after;
    }

    public string Field { get; set; } = default!;

    public string? Before { get; set; }

    public string? After { get; set; }
}
