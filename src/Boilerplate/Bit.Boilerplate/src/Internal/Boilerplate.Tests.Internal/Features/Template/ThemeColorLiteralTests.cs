using Bit.BlazorUI;

namespace Boilerplate.Tests.Internal.Features.Template;

/// <summary>
/// The theme colors that survive only as literals, and the one thing that keeps them honest.
/// <para>
/// Every head but two reads its presets and background off <c>AppThemePresets</c>, which reads the background off
/// bit BlazorUI. The static host pages cannot: no C# runs in an <c>index.html</c>, so their <c>bit-theme-light</c> /
/// <c>bit-theme-dark</c> attributes name the presets as text and their <c>theme-color</c> metas carry a hard-coded
/// <c>#RRGGBB</c>. bit BlazorUI owns the real values - <c>BitExtraThemeSurfaces.BackgroundPrimary</c>, pinned to the
/// packaged stylesheets by its own contract test - and nothing connects the two.
/// </para>
/// <para>
/// So a palette change in bit BlazorUI leaves these literals behind silently: the app still paints its native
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

    /// <summary>The design system's styles apply under the root's attribute, which a static host page names as text too.</summary>
    [TestMethod]
    public void EveryStaticHostPage_Should_NameTheAppsDesignSystem()
    {
        foreach (var page in staticHostPages)
        {
            var html = File.ReadAllText(Path.Combine(TemplateTree.Root, page.Replace('/', Path.DirectorySeparatorChar)));

            Assert.AreEqual(AppDesignSystems.Current.Key, designSystemAttribute.Match(html).Groups["key"].Value,
                $"{page} names another design system than AppDesignSystems.Current on its root, so the app is drawn without its layer.");
        }
    }

    [TestMethod]
    public void EveryHardCodedThemeColor_Should_MatchTheBackgroundBitBlazorUiPaints()
    {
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
                    $"{page} paints its {scheme} theme-color {metas[scheme]}, while bit BlazorUI paints '{preset}' with " +
                    $"{BitExtraThemeSurfaces.BackgroundPrimary[preset]}. Update the literal to the value bit BlazorUI " +
                    "paints - it is all the static host page has.");
            }
        }
    }
}
