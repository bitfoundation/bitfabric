using Bit.BlazorUI;
using System.Text.Json;
using System.Runtime.CompilerServices;
using Boilerplate.Client.Core.DesignSystems.Glass;
using Boilerplate.Client.Core.DesignSystems.Material;

namespace Boilerplate.Tests.Internal.Features.Template;

/// <summary>
/// The theme colors that survive only as literals, and the one thing that keeps them honest.
/// <para>
/// Every head but two reads its presets and background off <c>AppThemePresets</c>, which reads the background off
/// bit BlazorUI's preset table once the app's design system has put its own surfaces there. The static host pages
/// cannot: no C# runs in an <c>index.html</c>, so their <c>bit-theme-light</c> / <c>bit-theme-dark</c> attributes name
/// the presets as text and their <c>theme-color</c> metas carry a hard-coded <c>#RRGGBB</c>, and nothing connects the two.
/// </para>
/// <para>
/// So a palette change in bit BlazorUI or in the design system leaves these literals behind silently: the app still paints its native
/// chrome correctly, and the installed PWA's status bar, plus the browser chrome of every generated project, keeps
/// the old color and meets the page at a seam. No build and no other test sees it.
/// </para>
/// </summary>
[TestClass, TestCategory(TestCategories.Template)]
public class ThemeColorLiteralTests
{
    /// <summary>The host pages with no C# in them, which is why their colors are literals in the first place.</summary>
    private static readonly string[] staticHostPages =
    [
        "src/Client/Boilerplate.Client.Web/wwwroot/index.html",
        "src/Client/Boilerplate.Client.Maui/wwwroot/index.html"
    ];

    private static readonly Regex themeColorMeta = new(
        @"<meta\s+name=""theme-color""\s+content=""(?<color>#[0-9A-Fa-f]{6})""\s+media=""\(prefers-color-scheme:\s*(?<scheme>light|dark)\)""",
        RegexOptions.Compiled);

    private static readonly Regex presetAttribute = new(@"\sbit-theme-(?<scheme>light|dark)=""(?<preset>[^""]*)""", RegexOptions.Compiled);

    private static readonly Regex designSystemAttribute = new(@"\sdata-design-system=""(?<key>[^""]*)""", RegexOptions.Compiled);

    private static readonly Regex iconSetAttribute = new(@"\sbit-icons=""(?<set>[^""]*)""", RegexOptions.Compiled);

    /// <summary>
    /// The page backgrounds of bit BlazorUI's own presets, which a design system without <see cref="AppDesignSystem.ThemePresets"/>
    /// of its own, such as Basic, keeps. Read before any test registers the app's design system's over them.
    /// </summary>
    private static Dictionary<string, string> packagedBackgrounds = [];

    [ModuleInitializer]
    internal static void ReadThePackagedBackgrounds() => packagedBackgrounds = BitExtraThemeSurfaces.BackgroundPrimary.ToDictionary();

    /// <summary>The design system's styles apply under the root's attribute, which a static host page names as text too.</summary>
    [TestMethod]
    public void EveryStaticHostPage_Should_NameTheAppsDesignSystem()
    {
        foreach (var page in staticHostPages)
        {
            var html = File.ReadAllText(Path.Combine(TemplateTree.Root, page.Replace('/', Path.DirectorySeparatorChar)));

            Assert.AreEqual(AppDesignSystems.Current.Key, designSystemAttribute.Match(html).Groups["key"].Value,
                $"{page} names another design system than AppDesignSystems.Current on its root, so the app is drawn without its layer.");

            Assert.AreEqual(AppDesignSystems.Current.IconSet ?? "", iconSetAttribute.Match(html).Groups["set"].Value,
                $"{page} names another icon set than AppDesignSystems.Current's on its root, so its icons are drawn in another set.");
        }
    }

    /// <summary>A set draws only where its stylesheet is linked, which every host page does under its design system's condition.</summary>
    [TestMethod]
    public void EveryHostPage_Should_LinkEachDesignSystemsIconSet()
    {
        string[] hostPages = [.. staticHostPages, "src/Server/Boilerplate.Server.Web/Components/App.razor", "src/Workbench/Components/App.razor"];

        foreach (var page in hostPages)
        {
            var source = File.ReadAllText(Path.Combine(TemplateTree.Root, page.Replace('/', Path.DirectorySeparatorChar)));

            foreach (var iconSet in AppDesignSystems.All.Select(designSystem => designSystem.IconSet).OfType<string>())
            {
                Assert.Contains($"_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.{iconSet}.css", source, $"{page} doesn't link the {iconSet} icon set.");
            }
        }
    }

    [TestMethod]
    public void EveryHardCodedThemeColor_Should_MatchTheBackgroundTheAppPaints()
    {
        AppThemePresets.RegisterSurfaces();

        foreach (var page in staticHostPages)
        {
            var html = File.ReadAllText(Path.Combine(TemplateTree.Root, page.Replace('/', Path.DirectorySeparatorChar)));

            var presets = presetAttribute.Matches(html)
                                         .ToDictionary(attribute => attribute.Groups["scheme"].Value, attribute => attribute.Groups["preset"].Value);

            Assert.AreEqual(AppThemePresets.Light, presets.GetValueOrDefault("light"),
                $"{page} pins bit-theme-light to another preset than AppThemePresets.Light, so its first paint and the " +
                "native chrome come from two different themes.");

            Assert.AreEqual(AppThemePresets.Dark, presets.GetValueOrDefault("dark"),
                $"{page} pins bit-theme-dark to another preset than AppThemePresets.Dark, so its first paint and the " +
                "native chrome come from two different themes.");

            var metas = themeColorMeta.Matches(html)
                                      .ToDictionary(meta => meta.Groups["scheme"].Value, meta => meta.Groups["color"].Value);

            Assert.HasCount(2, metas,
                $"{page} should carry one theme-color meta per color scheme, written as a literal this test can " +
                $"read. Found: {(metas.Count is 0 ? "none" : string.Join(", ", metas.Select(m => $"{m.Key} {m.Value}")))}.");

            foreach (var (scheme, preset) in new[] { ("light", AppThemePresets.Light), ("dark", AppThemePresets.Dark) })
            {
                Assert.AreEqual(BitExtraThemeSurfaces.BackgroundPrimary[preset], metas[scheme], ignoreCase: true,
                    $"{page} paints its {scheme} theme-color {metas[scheme]}, while the app paints '{preset}' with " +
                    $"{BitExtraThemeSurfaces.BackgroundPrimary[preset]}. Update the literal to the value the app " +
                    "paints - it is all the static host page has.");
            }
        }
    }

    /// <summary>
    /// A project on another design system gets its key and backgrounds on the static host pages from template.json's switches,
    /// which nothing else holds to the design system's own key and <see cref="AppDesignSystem.ThemePresets"/>.
    /// </summary>
    [TestMethod]
    public void TheThemeSwitches_Should_WriteEachDesignSystemsKeyAndBackgrounds()
    {
        using var template = TemplateTree.LoadTemplateJson();

        var symbols = template.RootElement.GetProperty("symbols");
        var choices = symbols.GetProperty("theme").GetProperty("choices").EnumerateArray().Select(choice => choice.GetProperty("choice").GetString()!).ToArray();

        Assert.HasCount(AppDesignSystems.All.Count, choices, "Every design system of the template tree is a --theme choice, and every choice is one of them.");

        foreach (var choice in choices)
        {
            var designSystem = AppDesignSystems.Find(choice);

            Assert.IsNotNull(designSystem, $"--theme {choice} names no design system of AppDesignSystems.All by its key.");

            var backgrounds = new Dictionary<string, string>(packagedBackgrounds);

            foreach (var preset in designSystem.ThemePresets)
            {
                backgrounds[preset.Name] = preset.BackgroundPrimary;
            }

            Assert.AreEqual($"{AppDesignSystem.AttributeName}=\"{designSystem.Key}\"", SwitchValue(symbols, "themeDesignSystemKey", choice));
            Assert.AreEqual(designSystem.IconSet is null ? "" : $" {AppDesignSystem.IconSetAttributeName}=\"{designSystem.IconSet}\"", SwitchValue(symbols, "themeIconSet", choice));
            Assert.Contains($"content=\"{backgrounds[AppThemePresets.Light]}\"", SwitchValue(symbols, "themeLightBackground", choice), choice);
            Assert.Contains($"content=\"{backgrounds[AppThemePresets.Dark]}\"", SwitchValue(symbols, "themeDarkBackground", choice), choice);
            Assert.Contains($"\"theme_color\": \"{backgrounds[AppThemePresets.Light]}\"", SwitchValue(symbols, "themeManifestColor", choice), choice);
        }

        foreach (var page in staticHostPages)
        {
            var html = File.ReadAllText(Path.Combine(TemplateTree.Root, page.Replace('/', Path.DirectorySeparatorChar)));

            foreach (var symbol in (string[])["themeDesignSystemKey", "themeIconSet", "themeLightBackground", "themeDarkBackground"])
            {
                Assert.Contains(symbols.GetProperty(symbol).GetProperty("replaces").GetString()!, html,
                    $"{page} no longer holds the text {symbol} replaces, so a project on another design system ships the default one's.");
            }
        }

        var manifest = File.ReadAllText(Path.Combine(TemplateTree.Root, "src", "Client", "Boilerplate.Client.Web", "wwwroot", "manifest.json"));

        Assert.Contains(symbols.GetProperty("themeManifestColor").GetProperty("replaces").GetString()!, manifest,
            "manifest.json no longer holds the text themeManifestColor replaces, so a project on another design system ships the default one's.");
    }

    /// <summary>
    /// Material's color roles are precomputed per accent of the accent switcher (<c>_material-colors.scss</c>), so a new
    /// accent there needs its scheme, or picking it leaves Material's roles on the seed's.
    /// </summary>
    [TestMethod]
    public void EveryAccentOfTheSwitcher_Should_HaveAMaterialScheme()
    {
        var colors = File.ReadAllText(Path.Combine(TemplateTree.Root, "src", "Client", "Boilerplate.Client.Core", "DesignSystems", "Material", "_material-colors.scss"));

        foreach (var accent in BitAccentColorSwitcher.DefaultAccents)
        {
            Assert.Contains($"\"{accent.Color.TrimStart('#').ToLowerInvariant()}\": (", colors, $"_material-colors.scss has no tonal spot scheme for {accent.Color}.");
        }
    }

    /// <summary>
    /// The native chrome paints Material's <see cref="MaterialDesignSystem.ThemePresets"/>, while the page paints the
    /// seed's surface roles, so the two must be the same colors or they meet in a seam.
    /// </summary>
    [TestMethod]
    public void MaterialsThemePresets_Should_BeTheSeedsSurfaces()
    {
        var colors = File.ReadAllText(Path.Combine(TemplateTree.Root, "src", "Client", "Boilerplate.Client.Core", "DesignSystems", "Material", "_material-colors.scss"));

        var seed = Regex.Match(colors, @"\$material-seed:\s*""(?<seed>[0-9a-f]{6})""").Groups["seed"].Value;
        var scheme = colors[colors.IndexOf($"\"{seed}\": (", StringComparison.Ordinal)..];
        (string Light, string Dark) Role(string role)
        {
            var match = Regex.Match(scheme, $@"\s{role}:\s*\((?<light>#[0-9A-Fa-f]{{6}}),\s*(?<dark>#[0-9A-Fa-f]{{6}})\)");
            return (match.Groups["light"].Value, match.Groups["dark"].Value);
        }

        var presets = MaterialDesignSystem.ThemePresets.ToDictionary(preset => preset.Name);

        Assert.AreEqual(Role("surface").Light, presets[AppThemePresets.Light].BackgroundPrimary, ignoreCase: true);
        Assert.AreEqual(Role("surface").Dark, presets[AppThemePresets.Dark].BackgroundPrimary, ignoreCase: true);
        Assert.AreEqual(Role("surface-container-low").Light, presets[AppThemePresets.Light].BackgroundSecondary, ignoreCase: true);
        Assert.AreEqual(Role("surface-container-low").Dark, presets[AppThemePresets.Dark].BackgroundSecondary, ignoreCase: true);
    }

    /// <summary>
    /// Glass's tint is precomputed per accent of the accent switcher (<c>_glass-colors.scss</c>), so a new accent there needs
    /// its tints, or picking it leaves Glass on the seed's.
    /// </summary>
    [TestMethod]
    public void EveryAccentOfTheSwitcher_Should_HaveAGlassTint()
    {
        var colors = File.ReadAllText(Path.Combine(TemplateTree.Root, "src", "Client", "Boilerplate.Client.Core", "DesignSystems", "Glass", "_glass-colors.scss"));

        foreach (var accent in BitAccentColorSwitcher.DefaultAccents)
        {
            Assert.Contains($"\"{accent.Color.TrimStart('#').ToLowerInvariant()}\": (", colors, $"_glass-colors.scss has no tint for {accent.Color}.");
        }
    }

    /// <summary>
    /// The native chrome paints Glass's <see cref="GlassDesignSystem.ThemePresets"/>, while the page paints iOS's grouped
    /// backgrounds, so the two must be the same colors or they meet in a seam.
    /// </summary>
    [TestMethod]
    public void GlassThemePresets_Should_BeTheGroupedBackgrounds()
    {
        var tokens = File.ReadAllText(Path.Combine(TemplateTree.Root, "src", "Client", "Boilerplate.Client.Core", "DesignSystems", "Glass", "_glass-tokens.scss"));

        var values = Regex.Matches(tokens, @"--glass-(?<role>bg|bg-2):\s*(?<color>#[0-9A-Fa-f]{6});")
                          .GroupBy(match => match.Groups["role"].Value)
                          .ToDictionary(group => group.Key, group => group.Select(match => match.Groups["color"].Value).ToArray());

        var presets = GlassDesignSystem.ThemePresets.ToDictionary(preset => preset.Name);

        Assert.AreEqual(values["bg"][0], presets[AppThemePresets.Light].BackgroundPrimary, ignoreCase: true);
        Assert.AreEqual(values["bg"][1], presets[AppThemePresets.Dark].BackgroundPrimary, ignoreCase: true);
        Assert.AreEqual(values["bg-2"][0], presets[AppThemePresets.Light].BackgroundSecondary, ignoreCase: true);
        Assert.AreEqual(values["bg-2"][1], presets[AppThemePresets.Dark].BackgroundSecondary, ignoreCase: true);
    }

    /// <summary>The value a switch generator writes for a --theme choice: its own case, or the default one without a condition.</summary>
    private static string SwitchValue(JsonElement symbols, string symbol, string choice)
    {
        var cases = symbols.GetProperty(symbol).GetProperty("parameters").GetProperty("cases").EnumerateArray().ToArray();
        var match = cases.Where(item => item.GetProperty("condition").GetString() == $"(theme == '{choice}')")
                         .Concat(cases.Where(item => item.GetProperty("condition").GetString() is ""))
                         .First();

        return match.GetProperty("value").GetString()!;
    }
}
