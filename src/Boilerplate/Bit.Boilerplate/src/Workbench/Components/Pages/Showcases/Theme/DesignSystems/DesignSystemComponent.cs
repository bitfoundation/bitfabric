namespace Boilerplate.Workbench.Components.Pages.Showcases.Theme.DesignSystems;

/// <summary>A row of the completeness table: a bit BlazorUI component the app draws, the Theme page tab it is on, and its cells.</summary>
/// <param name="Name">The component's type name, such as BitButton.</param>
/// <param name="Section">The key of the Theme page's tab that shows it, as its Section switch names it.</param>
/// <param name="Fluent2">Its cell in Fluent 2.</param>
/// <param name="Material">Its cell in Material 3 Expressive.</param>
/// <param name="Glass">Its cell in Glass.</param>
public sealed record DesignSystemComponent(string Name, string Section, DesignSystemCell Fluent2, DesignSystemCell Material, DesignSystemCell Glass)
{
    /// <summary>Its cell in the column of this key.</summary>
    public DesignSystemCell this[string key] => key switch
    {
        DesignSystemCompleteness.Fluent2Key => Fluent2,
        DesignSystemCompleteness.MaterialKey => Material,
        DesignSystemCompleteness.GlassKey => Glass,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, null)
    };
}
