using System.Globalization;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Extension;

/// <summary>
/// The language of the extension's pages: the one the user picked on them, or VS Code's, or the computer's, among the
/// languages bit Boilerplate ships. VS Code has no Persian, Arabic, Danish, Dutch, Swedish or Hindi of its own, so a VS Code
/// in English says little, and the computer's language comes next.
/// </summary>
public static class ExtensionLanguage
{
    public static IReadOnlyList<(string Code, string Name)> Supported { get; } =
    [
        ("en", "English"),
        ("ar", "العربية"),
        ("da", "Dansk"),
        ("de", "Deutsch"),
        ("es", "Español"),
        ("fa", "فارسی"),
        ("fr", "Français"),
        ("hi", "हिन्दी"),
        ("nl", "Nederlands"),
        ("sv", "Svenska"),
        ("zh", "中文")
    ];

    public static string Resolve(string? picked, string? vsCode, CultureInfo computer)
    {
        if (Find(picked) is { } chosen)
            return chosen;

        if (Find(vsCode) is { } fromVsCode and not "en")
            return fromVsCode;

        return Find(computer.Name) ?? "en";
    }

    /// <summary>The supported language of a VS Code or .NET language name, such as zh-cn or fa-IR; null for another.</summary>
    public static string? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        var code = name.Split('-', '_')[0].ToLowerInvariant();
        return Supported.Any(language => language.Code == code) ? code : null;
    }

    /// <summary>
    /// Makes <paramref name="code"/> the language of every page the process serves from now on. Only the default changes:
    /// a culture set on one flow would stay with it, and a page drawn again from that flow, such as when VS Code's theme
    /// changes, would come back in the old language.
    /// </summary>
    public static void Apply(string code)
    {
        var culture = new CultureInfo(code is "zh" ? "zh-Hans" : code, useUserOverride: false);

        // .NET writes a long Persian date from its year to its weekday.
        if (code is "fa")
        {
            culture.DateTimeFormat.LongDatePattern = "dddd d MMMM yyyy";
        }

        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }

    public static bool IsRightToLeft => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;

    public static string Current => Find(CultureInfo.CurrentUICulture.Name) ?? "en";

    public static string? Picked(CliEnvironment environment) => Find(CliSettings.Load(environment).Language);
}
