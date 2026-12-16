namespace Boilerplate.Shared.Features.Audit.Dtos;

/// <summary>Someone who has rows in the activity log, for its filter by person.</summary>
public partial class AuditPersonDto
{
    public Guid Id { get; set; }

    public string? Name { get; set; }
}
