namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.DesignSystems;

/// <summary>
/// A design system the completeness table has a column for, whether or not the project has it yet (<see cref="AppDesignSystems"/>).
/// </summary>
/// <param name="Key">The key it has, or will have, in <see cref="AppDesignSystems"/>.</param>
/// <param name="Name">Its own name, the same in every language.</param>
/// <param name="Reference">The home of its official guidelines.</param>
/// <param name="CodeName">The name of the official implementation its cells' <see cref="DesignSystemCell.Code"/> links lead to.</param>
public sealed record DesignSystemColumn(string Key, string Name, string Reference, string? CodeName = null)
{
    /// <summary>The project's design system of this key, which a view can be drawn in; null while the project doesn't have it.</summary>
    public AppDesignSystem? DesignSystem => AppDesignSystems.Find(Key);
}
