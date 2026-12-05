namespace Boilerplate.Workbench.Components.Pages.Boards.EfCore;

/// <summary>A visual among a guide board's text (<see cref="EfCoreVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class EfCoreVisualView
{
    private static readonly (string Entity, string Configuration)[] Features =
    [
        ("Category.cs", "CategoryConfiguration.cs"),
        ("Product.cs", "ProductConfiguration.cs"),
        ("User.cs", "UserConfiguration.cs")
    ];

    private static readonly string[] Tables = ["Categories", "Products", "Users"];

    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}
