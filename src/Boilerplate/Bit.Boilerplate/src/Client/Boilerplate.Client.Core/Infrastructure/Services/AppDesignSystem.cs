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
}
