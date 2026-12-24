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

        return new($"<style>{root}:not([bit-theme$=dark]){{{Declarations(BitThemeFactory.CreateLightTheme(accentColor), accentColor, isDark: false)}}}"
            + $"{root}[bit-theme$=dark]{{{Declarations(BitThemeFactory.CreateDarkTheme(accentColor), accentColor, isDark: true)}}}</style>");
    }

    private static string Declarations(BitTheme theme, string accentColor, bool isDark)
    {
        var variables = BitThemeUtilities.ToCssVariables(theme).Concat(AppDesignSystems.Current.CreateAccentVariables(theme, accentColor, isDark));

        return string.Join(';', variables.Select(variable => $"{variable.Key}:{variable.Value}"));
    }

    [GeneratedRegex(TenantDto.ACCENT_COLOR_REGEX_PATTERN)]
    private static partial Regex HexColor();
}
