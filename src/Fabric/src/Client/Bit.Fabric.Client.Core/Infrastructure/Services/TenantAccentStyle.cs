using System.Text.RegularExpressions;
using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Client.Core.Infrastructure.Services;

/// <summary>
/// Makes a team's accent color the app's primary one, in light and in dark, with the shades and the text color bit BlazorUI
/// derives from it. The root is named twice so the style wins over the app's own look (See Styles/_brand.scss).
/// </summary>
public static partial class TenantAccentStyle
{
    /// <summary>The style element, or none for a team without a color. Only a hex color ever reaches the style.</summary>
    public static MarkupString? Build(string? accentColor)
    {
        if (accentColor is null || HexColor().IsMatch(accentColor) is false)
            return null;

        return new($"<style>:root:root:not([bit-theme$=dark]){{{Declarations(CreateTheme(accentColor, isDark: false))}}}"
            + $":root:root[bit-theme$=dark]{{{Declarations(CreateTheme(accentColor, isDark: true))}}}</style>");
    }

    /// <summary>
    /// The theme bit BlazorUI derives from the color, moved toward black in light and toward white in dark until
    /// text in it reads on the page with enough to spare for 4.5:1 on its cards, which dark themes set further apart.
    /// </summary>
    public static BitTheme CreateTheme(string accentColor, bool isDark)
    {
        var main = isDark ? BitThemeFactory.CreateDarkTheme(accentColor).Color.Primary.Main! : accentColor;
        main = MixUntil(main, isDark ? "#FFFFFF" : "#000000", color => BitThemeColorContrast.GetContrastRatio(color, AppThemePresets.Background(isDark)) >= (isDark ? 5.6 : 5));

        BitTheme theme = new();
        BitThemeColorDerivation.FillColorRoleFromMain(theme.Color.Primary, main, isDark ? BitThemeColorScheme.Dark : BitThemeColorScheme.Light);

        return theme;
    }

    private static string MixUntil(string color, string toward, Func<string, bool> isEnough)
        => Enumerable.Range(0, 101).Select(percent => Mix(toward, color, percent)).FirstOrDefault(isEnough, toward);

    /// <summary><paramref name="percent"/> of the first color in the second one, as Sass's color.mix.</summary>
    private static string Mix(string color, string other, int percent)
    {
        byte[] a = Convert.FromHexString(color.AsSpan(1)), b = Convert.FromHexString(other.AsSpan(1));

        return $"#{Convert.ToHexString([.. a.Zip(b, (x, y) => (byte)Math.Round((x * percent + y * (100 - percent)) / 100d))])}";
    }

    private static string Declarations(BitTheme theme) => string.Join(';', BitThemeUtilities.ToCssVariables(theme).Select(variable => $"{variable.Key}:{variable.Value}"));

    [GeneratedRegex(TenantDto.ACCENT_COLOR_REGEX_PATTERN)]
    private static partial Regex HexColor();
}
