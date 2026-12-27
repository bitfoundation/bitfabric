namespace Bit.Fabric.Client.Core.Components.Pages.Monitoring;

/// <summary>What several tabs of a project's page pass to their components.</summary>
public static class ProjectStyles
{
    /// <summary>A strip of tabs whose first text starts where the page does; its padding hangs outside.</summary>
    public static readonly BitPivotClassStyles Tabs = new() { Header = "margin-inline-start:-0.5rem" };

    /// <summary>A field whose value, such as an address, runs left to right in every language, under a label that doesn't.</summary>
    public static readonly BitTextFieldClassStyles LeftToRight = new() { FieldGroup = "direction:ltr" };
}
