using Boilerplate.Workbench.Components.Pages.Audit.Data;

namespace Boilerplate.Workbench.Components.Pages.Audit;

/// <summary>The fields one row of the activity log changed, before and after.</summary>
public partial class AuditChanges
{
    [Parameter, EditorRequired] public AuditChange[] Changes { get; set; } = [];
}
