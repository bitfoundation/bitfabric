using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;

/// <summary>
/// How the app looks, the template's theme option: each look named by whose look it is, Fluent 2 picked, and under them that
/// the look changes any time by asking the AI (bitfabric-internal/specs/getting-started.md, 2026-12-15).
/// </summary>
public partial class NewProjectLookQuestion
{
    [Parameter] public string HeadingElement { get; set; } = "h2";

    private static string Icon(NewProjectLook look) => look switch
    {
        NewProjectLook.Material => BitIconName.MapLayers,
        NewProjectLook.Glass => BitIconName.Blur,
        NewProjectLook.Basic => BitIconName.Brush,
        _ => BitIconName.Tiles
    };

    private string Description(NewProjectLook look) => look switch
    {
        NewProjectLook.Material => Localizer[nameof(LandingStrings.NewProjectLookMaterialText)],
        NewProjectLook.Glass => Localizer[nameof(LandingStrings.NewProjectLookGlassText)],
        NewProjectLook.Basic => Localizer[nameof(LandingStrings.NewProjectLookBasicText)],
        _ => Localizer[nameof(LandingStrings.NewProjectLookFluent2Text)]
    };
}
