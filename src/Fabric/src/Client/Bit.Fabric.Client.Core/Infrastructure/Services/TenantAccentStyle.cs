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

        return new($"<style>:root:root:not([bit-theme$=dark]){{{Declarations(BitThemeFactory.CreateLightTheme(accentColor))}}}"
            + $":root:root[bit-theme$=dark]{{{Declarations(BitThemeFactory.CreateDarkTheme(accentColor))}}}</style>");
    }

    private static string Declarations(BitTheme theme) => string.Join(';', BitThemeUtilities.ToCssVariables(theme).Select(variable => $"{variable.Key}:{variable.Value}"));

    [GeneratedRegex(TenantDto.ACCENT_COLOR_REGEX_PATTERN)]
    private static partial Regex HexColor();
}
