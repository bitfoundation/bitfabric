using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;

/// <summary>
/// The label of a choice card: an icon, the choice with its badge, and a line on what it means under it. The choice groups
/// pass their option's own Text, Suffix, Description and IconName in, so the cards stay a native radio group.
/// </summary>
public partial class NewProjectChoiceLabel
{
    [Parameter] public string? IconName { get; set; }

    [Parameter] public string? Text { get; set; }

    /// <summary>Whether the choice is a product's name, such as Fluent 2 or C# .NET 11, whose digits stay Latin in Persian.</summary>
    [Parameter] public bool IsName { get; set; }

    [Parameter] public string? Badge { get; set; }

    [Parameter] public string? Description { get; set; }
}
