namespace Boilerplate.Workbench.Components.Pages.Boards.EfCore;

/// <summary>A visual among the Entity Framework Core guide's text (<see cref="EfCoreVisuals"/>), drawn in markup on the theme's tokens.</summary>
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

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class EfCoreVisuals
{
    /// <summary>Entities and their configurations, gathered by AppDbContext into the database's tables.</summary>
    public const string Context = "context";

    /// <summary>Two people save the same row; the second save fails.</summary>
    public const string Race = "race";

    /// <summary>A model change, its migration, and the start that applies it.</summary>
    public const string Loop = "loop";

    /// <summary>Who applies migrations, wherever the code runs.</summary>
    public const string Places = "places";

    /// <summary>A deployment's steps, and what a failure at each leaves behind.</summary>
    public const string Deploy = "deploy";
}
