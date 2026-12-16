//+:cnd:noEmit
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Boilerplate.Client.Core.Infrastructure.Services;

/// <summary>
/// A design system the app can be drawn in, as a layer over the Fluent 2 preset every host page links: its styles apply
/// under the root element's <see cref="AttributeName"/> attribute set to <see cref="Key"/>, and
/// <see cref="CreateParameters"/> gives the bit BlazorUI defaults it sets app-wide, which <c>AppBitParams</c> puts under its own.
/// </summary>
/// <param name="Key">The value of the root's attribute and of the Workbench's <c>design</c> query key, a short lowercase token.</param>
/// <param name="Name">Its own name, the same in every language.</param>
public sealed record AppDesignSystem(string Key, string Name)
{
    public const string AttributeName = "data-design-system";

    /// <summary>New params objects on each call, as a render may change the ones it was given.</summary>
    public Func<IEnumerable<IBitComponentParams>> CreateParameters { get; init; } = () => [];

    //#if (signalR == true)
    /// <summary>
    /// The defaults of the AI chat's own components, which AppAiChat sets on the chat rather than AppBitParams on the app:
    /// Bit.BlazorUI.AI loads only once the user reaches for the chat, so nothing that runs as the app starts can name its types.
    /// </summary>
    public Func<IEnumerable<IBitComponentParams>> CreateAiChatParameters { get; init; } = () => [];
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

    private static readonly ConcurrentDictionary<(string DesignSystem, Type Classes), object?> defaultClasses = new();

    /// <summary>
    /// The classes a component instance passes, after the ones this design system's defaults give its component: an instance's
    /// Classes replaces its BitParams' as a whole (See specs/workarounds.md), so an instance that passes classes of its own
    /// passes them through here, as AppComponentBase.DesignSystemClasses does.
    /// </summary>
    public T WithClasses<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T>(T own)
        where T : class, new()
    {
        if (defaultClasses.GetOrAdd((Key, typeof(T)), _ => FindClasses(typeof(T))) is not T defaults) return own;

        var merged = new T();

        foreach (var property in typeof(T).GetProperties().Where(property => property.CanWrite))
        {
            var ownValue = property.GetValue(own);
            var defaultValue = property.GetValue(defaults);

            property.SetValue(merged, ownValue is string ownClasses && defaultValue is string designSystemClasses ? $"{designSystemClasses} {ownClasses}" : ownValue ?? defaultValue);
        }

        return merged;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Every BitXParams keeps all its members, through the DynamicDependency of its constructor.")]
    private object? FindClasses(Type classesType)
    {
        foreach (var parameters in CreateParameters())
        {
            var classes = parameters.GetType().GetProperty("Classes");

            if (classes?.PropertyType == classesType) return classes.GetValue(parameters);
        }

        return null;
    }
}
