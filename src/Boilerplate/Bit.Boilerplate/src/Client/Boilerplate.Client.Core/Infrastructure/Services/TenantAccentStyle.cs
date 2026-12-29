using System.Drawing;
using System.Text.RegularExpressions;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Infrastructure.Services;

/// <summary>
/// Makes a tenant's accent color the app's primary one, in light and in dark, with the shades and the text color bit
/// BlazorUI derives from it. An accent color the user picks in the app's menu marks the root with
/// <see cref="BitAccentColorNames.Attribute"/>, and these styles give way to it.
/// </summary>
public static partial class TenantAccentStyle
{
    /// <summary>The style element, or none for a tenant without a color. Only a hex color ever reaches the style.</summary>
    public static MarkupString? Build(string? accentColor)
    {
        if (accentColor is null || HexColor().IsMatch(accentColor) is false)
            return null;

        const string root = $":root:root:not([{BitAccentColorNames.Attribute}])";

        return new($"<style>{root}:not([bit-theme$=dark]){{{Declarations(accentColor, isDark: false)}}}"
            + $"{root}[bit-theme$=dark]{{{Declarations(accentColor, isDark: true)}}}</style>");
    }

    /// <summary>
    /// The theme bit BlazorUI derives from the color, moved toward black in light and toward white in dark until
    /// text in it reads on the page with enough to spare for 4.5:1 on its cards, which dark themes set further apart.
    /// </summary>
    public static BitTheme CreateTheme(string accentColor, string background, bool isDark)
    {
        var main = isDark ? BitThemeFactory.CreateDarkTheme(accentColor).Color.Primary.Main! : accentColor;
        main = MixUntil(main, isDark ? "#FFFFFF" : "#000000", color => BitThemeColorContrast.GetContrastRatio(color, background) >= (isDark ? 5.6 : 5));

        BitTheme theme = new();
        BitThemeColorDerivation.FillColorRoleFromMain(theme.Color.Primary, main, isDark ? BitThemeColorScheme.Dark : BitThemeColorScheme.Light);

        return theme;
    }

    public static string MixUntil(string color, string toward, Func<string, bool> isEnough)
        => Enumerable.Range(0, 101).Select(percent => Mix(toward, color, percent)).FirstOrDefault(isEnough, toward);

    /// <summary><paramref name="percent"/> of the first color in the second one, as Sass's color.mix.</summary>
    public static string Mix(string color, string other, int percent)
    {
        byte[] a = Convert.FromHexString(color.AsSpan(1)), b = Convert.FromHexString(other.AsSpan(1));

        return $"#{Convert.ToHexString([.. a.Zip(b, (x, y) => (byte)Math.Round((x * percent + y * (100 - percent)) / 100d))])}";
    }

    /// <summary>
    /// The accent colors the app's menu offers under a tenant's color. The first clears the picked one, so it is the tenant's
    /// here rather than bit's blue, and a blue follows it unless the tenant's color is one.
    /// </summary>
    public static IReadOnlyList<BitAccentColorItem> GetAccents(string accentColor)
    {
        var accents = BitAccentColorSwitcher.DefaultAccents;

        return IsBlue(accentColor) ? accents : [accents[0], new() { Name = "Blue", Color = Blue }, .. accents.Skip(1)];
    }

    // Fluent 2's own brand blue: the switcher takes BitAccentColorPresets.Blue for "no picked color".
    private const string Blue = "#0F6CBD";

    private static bool IsBlue(string accentColor)
    {
        var color = ColorTranslator.FromHtml(accentColor);

        return color.GetHue() is > 195 and < 240 && color.GetSaturation() > 0.3f;
    }

    private static string Declarations(string accentColor, bool isDark)
    {
        var theme = CreateTheme(accentColor, AppThemePresets.Background(isDark), isDark);
        var variables = BitThemeUtilities.ToCssVariables(theme).Concat(AppDesignSystems.Current.CreateAccentVariables(theme, accentColor, isDark));

        return string.Join(';', variables.Select(variable => $"{variable.Key}:{variable.Value}"));
    }

    [GeneratedRegex(TenantDto.ACCENT_COLOR_REGEX_PATTERN)]
    private static partial Regex HexColor();
}
