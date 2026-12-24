//+:cnd:noEmit
namespace Boilerplate.Client.Core.Infrastructure.Services;

/// <summary>
/// A design system the app can be drawn in, as a layer over the Fluent 2 preset every host page links: its styles apply
/// under the root element's <see cref="AttributeName"/> attribute set to <see cref="Key"/>, its icons under
/// <see cref="IconSetAttributeName"/> set to <see cref="IconSet"/>, and <see cref="CreateParameters"/> gives the bit
/// BlazorUI defaults it sets app-wide, which <c>AppBitParams</c> puts under its own.
/// </summary>
/// <param name="Key">The value of the root's attribute and of the Workbench's <c>design</c> query key, a short lowercase token.</param>
/// <param name="Name">Its own name, the same in every language.</param>
public sealed record AppDesignSystem(string Key, string Name)
{
    public const string AttributeName = "data-design-system";

    public const string IconSetAttributeName = "bit-icons";

    /// <summary>
    /// The bit BlazorUI icon set that draws every icon, the components' own included: a host page links its
    /// <c>bit.blazorui.icons.{IconSet}.css</c> after <c>bit.blazorui.icons.css</c>. Null keeps Fabric MDL2.
    /// </summary>
    public string? IconSet { get; init; }

    /// <summary>New params objects on each call, as a render may change the ones it was given.</summary>
    public Func<IEnumerable<IBitComponentParams>> CreateParameters { get; init; } = () => [];

    //#if (signalR == true)
    /// <summary>
    /// The defaults of the AI chat's own components, which AppAiChat sets on the chat rather than AppBitParams on the app:
    /// Bit.BlazorUI.AI loads only once the user reaches for the chat, so nothing that runs as the app starts can name its types.
    /// </summary>
    public Func<IEnumerable<IBitComponentParams>> CreateAiChatParameters
    {
        // JSON reads left to right in every language, which BitAiJsonView leaves to the page.
        get => () => [.. field(), new BitAiJsonViewParams { Dir = BitDir.Ltr }];
        init;
    } = () => [];
    //#endif

    /// <summary>
    /// The page surfaces of the bit BlazorUI presets it repaints, which the native chrome and the first paint take before
    /// any stylesheet loads; <see cref="AppThemePresets.RegisterSurfaces"/> puts them in bit BlazorUI's preset table.
    /// </summary>
    public IReadOnlyList<BitThemePreset> ThemePresets { get; init; } = [];

    /// <summary>
    /// Whether the More tab of a phone's bottom bar opens the pages it holds in a menu over the tab, rather than in a sheet
    /// that rises from the bottom of the screen.
    /// </summary>
    public bool MoreAsMenu { get; init; }

    /// <summary>
    /// Whether a field's label floats inside the field, where a link beside it can't be reached, so the link goes under
    /// the field instead.
    /// </summary>
    public bool FloatingLabels { get; init; }

    //#if (multitenant == true)
    /// <summary>
    /// The variables of its own that a tenant's accent color changes, given the theme bit BlazorUI derives from the color, the
    /// color itself and whether the theme is dark (See TenantAccentStyle). None where bit's own variables are all it draws with.
    /// </summary>
    public Func<BitTheme, string, bool, Dictionary<string, string>> CreateAccentVariables { get; init; } = (_, _, _) => [];

    //#endif
    /// <summary>Whether its buttons are pills, a shape Google's own sign-in button can take too.</summary>
    public bool PillButtons { get; init; }
}
