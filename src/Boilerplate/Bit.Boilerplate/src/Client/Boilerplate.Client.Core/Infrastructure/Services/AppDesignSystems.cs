using Boilerplate.Client.Core.DesignSystems.Fluent2;

namespace Boilerplate.Client.Core.Infrastructure.Services;

/// <summary>
/// The design systems this project has. The app is drawn in <see cref="Current"/>; the Workbench can draw a view in any of
/// <see cref="All"/>, and offers the choice only when there is more than one.
/// </summary>
public static class AppDesignSystems
{
    public static AppDesignSystem Fluent2 { get; } = new("fluent2", "Fluent 2") { CreateParameters = Fluent2DesignSystem.CreateParameters, ThemePresets = Fluent2DesignSystem.ThemePresets };

    public static AppDesignSystem Current => Fluent2;

    public static IReadOnlyList<AppDesignSystem> All { get; } = [Fluent2];

    /// <summary>The design system with this key, ignoring case, or null when the project has none by that key.</summary>
    public static AppDesignSystem? Find(string? key) => All.FirstOrDefault(designSystem => string.Equals(designSystem.Key, key, StringComparison.OrdinalIgnoreCase));
}
