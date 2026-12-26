//+:cnd:noEmit
//#if (theme == "Fluent2")
using Boilerplate.Client.Core.DesignSystems.Fluent2;
//#endif
//#if (theme == "Material")
using Boilerplate.Client.Core.DesignSystems.Material;
//#endif
//#if (theme == "Glass")
using Boilerplate.Client.Core.DesignSystems.Glass;
//#endif

namespace Boilerplate.Client.Core.Infrastructure.Services;

/// <summary>
/// The design systems this project has. The app is drawn in <see cref="Current"/>; the Workbench can draw a view in any of
/// <see cref="All"/>, and offers the choice only when there is more than one.
/// </summary>
public static class AppDesignSystems
{
    //#if (theme == "Fluent2")
    public static AppDesignSystem Fluent2 { get; } = new("fluent2", "Fluent 2")
    {
        CreateParameters = Fluent2DesignSystem.CreateParameters,
        ThemePresets = Fluent2DesignSystem.ThemePresets,
        //#if (multitenant == true)
        CreateAccentVariables = Fluent2DesignSystem.CreateAccentVariables,
        //#endif
        IconSet = "fluent",
        //#if (signalR == true)
        CreateAiChatParameters = Fluent2DesignSystem.CreateAiChatParameters
        //#endif
    };
    //#endif
    //#if (theme == "Material")
    public static AppDesignSystem Material { get; } = new("material", "Material")
    {
        CreateParameters = MaterialDesignSystem.CreateParameters,
        ThemePresets = MaterialDesignSystem.ThemePresets,
        //#if (multitenant == true)
        CreateAccentVariables = MaterialDesignSystem.CreateAccentVariables,
        //#endif
        IconSet = "material",
        FloatingLabels = true,
        PillButtons = true,
        //#if (signalR == true)
        CreateAiChatParameters = MaterialDesignSystem.CreateAiChatParameters
        //#endif
    };
    //#endif
    //#if (theme == "Glass")
    public static AppDesignSystem Glass { get; } = new("glass", "Glass")
    {
        CreateParameters = GlassDesignSystem.CreateParameters,
        ThemePresets = GlassDesignSystem.ThemePresets,
        //#if (multitenant == true)
        CreateAccentVariables = GlassDesignSystem.CreateAccentVariables,
        //#endif
        // Phosphor's line is the closest to SF Symbols that every platform can draw.
        IconSet = "phosphor",
        MoreAsMenu = true,
        PillButtons = true,
        //#if (signalR == true)
        CreateAiChatParameters = GlassDesignSystem.CreateAiChatParameters
        //#endif
    };
    //#endif
    //#if (theme == "Basic")
    /// <summary>bit BlazorUI's Fluent 2 preset with no layer over it: no defaults, no page backgrounds and no icon set of its own.</summary>
    public static AppDesignSystem Basic { get; } = new("basic", "Basic");
    //#endif

    //#if (theme == "Material")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static AppDesignSystem Current => Material;
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#elif (theme == "Glass")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static AppDesignSystem Current => Glass;
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#elif (theme == "Basic")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static AppDesignSystem Current => Basic;
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    public static AppDesignSystem Current => Fluent2;
    //#endif

    public static IReadOnlyList<AppDesignSystem> All { get; } =
    [
        //#if (theme == "Fluent2")
        Fluent2,
        //#endif
        //#if (theme == "Material")
        Material,
        //#endif
        //#if (theme == "Glass")
        Glass,
        //#endif
        //#if (theme == "Basic")
        Basic,
        //#endif
    ];

    /// <summary>The design system with this key, ignoring case, or null when the project has none by that key.</summary>
    public static AppDesignSystem? Find(string? key) => All.FirstOrDefault(designSystem => string.Equals(designSystem.Key, key, StringComparison.OrdinalIgnoreCase));
}
