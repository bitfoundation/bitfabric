namespace Boilerplate.Client.Core.Infrastructure.Services;

/// <summary>
/// The Fluent 2 presets this app is built on, in the one place every head reads them from.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Light"/> / <see cref="Dark"/> are the bit BlazorUI presets the host pages pin as
/// <c>bit-theme-light</c> / <c>bit-theme-dark</c>, and <see cref="Background"/> is the page background the
/// native chrome is painted with - the Windows caption, the Android status bar, and every WebView before it
/// has painted anything. Those are not part of the document, so no CSS variable can reach them and the color
/// has to exist in C# before the app starts.
/// </para>
/// <para>
/// To change the page background, change the <c>ThemePresets</c> of the app's design system (See <see cref="AppDesignSystems.Current"/>)
/// and the <c>--bit-clr-bg-pri</c> its styles paint: the native chrome and the web page's head read the first. If the two
/// differ, the chrome and the page meet at a visible seam on launch and on every theme switch.
/// </para>
/// </remarks>
public static class AppThemePresets
{
    public const string Light = BitExtraThemePresets.Fluent2Light;

    public const string Dark = BitExtraThemePresets.Fluent2Dark;

    /// <summary><c>--bit-clr-bg-pri</c> of <see cref="Light"/>, as the app's design system paints it.</summary>
    public static string LightBackground => BitExtraThemeSurfaces.BackgroundPrimary[Light];

    /// <summary><c>--bit-clr-bg-pri</c> of <see cref="Dark"/>, as the app's design system paints it.</summary>
    public static string DarkBackground => BitExtraThemeSurfaces.BackgroundPrimary[Dark];

    /// <summary>The page background of the theme the app is currently on.</summary>
    public static string Background(bool isDark) => isDark ? DarkBackground : LightBackground;

    /// <summary>
    /// Replaces the packaged presets' surfaces with the ones the app's design system paints, so the native chrome and
    /// <c>BitThemeHead</c> take the page's own color. Runs at startup, before anything reads a background.
    /// </summary>
    public static void RegisterSurfaces() => BitThemePresetRegistry.Register(AppDesignSystems.Current.ThemePresets);
}
