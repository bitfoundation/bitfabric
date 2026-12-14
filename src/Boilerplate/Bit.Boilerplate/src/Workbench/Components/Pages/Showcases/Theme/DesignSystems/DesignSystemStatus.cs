namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.DesignSystems;

/// <summary>How far a component reads as a design system, checked against that design system's own reference.</summary>
public enum DesignSystemStatus
{
    NotStarted,

    /// <summary>Some of its states, sizes or parts don't read as the design system yet.</summary>
    Partial,

    /// <summary>It reads as the design system through a workaround of what bit BlazorUI's public API can't do, reported upstream.</summary>
    Workaround,

    /// <summary>Every state of it reads as the design system, in light, dark and right to left.</summary>
    Complete
}
