namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.DesignSystems;

/// <summary>A component in one design system: how far it reads as it, and what it is checked against.</summary>
/// <param name="Status">How far it reads as the design system.</param>
/// <param name="Reference">The design system's official page the component is checked against.</param>
/// <param name="Code">The page of the design system's own implementation of it, when it has one.</param>
/// <param name="Issue">The upstream issue a <see cref="DesignSystemStatus.Workaround"/> waits on.</param>
public sealed record DesignSystemCell(DesignSystemStatus Status, string Reference, string? Code = null, string? Issue = null);
