using Boilerplate.Shared.Features.Audit.Dtos;

namespace Boilerplate.Client.Core.Components.Common;

/// <summary>The fields one row of the activity log changed, before and after.</summary>
public partial class AuditChanges
{
    [Parameter, EditorRequired] public IReadOnlyList<AuditChangeDto> Changes { get; set; } = [];

    private AuditText Text => field ??= new(Localizer, TimeZoneService, TimeProvider, Configuration);

    private readonly HashSet<AuditChangeDto> opened = new(ReferenceEqualityComparer.Instance);

    private void Toggle(AuditChangeDto change)
    {
        if (opened.Remove(change) is false)
        {
            opened.Add(change);
        }
    }
}
