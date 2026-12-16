using Boilerplate.Shared.Features.Audit.Dtos;

namespace Boilerplate.Client.Core.Components.Common;

/// <summary>The details of one row of the activity log, open while <see cref="Entry"/> is set.</summary>
public partial class AuditEntryPanel
{
    [Parameter] public AuditEntryDto? Entry { get; set; }

    [Parameter] public EventCallback<AuditEntryDto?> EntryChanged { get; set; }

    private AuditText Text => field ??= new(Localizer, TimeZoneService, TimeProvider, Configuration);
}
