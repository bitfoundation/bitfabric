namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>Says a pane's Workbenches couldn't be read, with a retry.</summary>
public partial class ReadFailure
{
    [Parameter] public EventCallback OnRetry { get; set; }

    /// <summary>What couldn't be read; the running Workbenches when null.</summary>
    [Parameter] public string? Message { get; set; }
}
