using Bit.BlazorUI;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>The primary color a tenant's accent color gives the app (See <see cref="TenantAccentStyle"/>).</summary>
[TestClass]
public class TenantAccentStyleTests
{
    /// <summary>The style goes into the page as it is, so nothing but a hex color may reach it.</summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("red")]
    [DataRow("#12345")]
    [DataRow("#123456;}</style><script>alert(1)</script>")]
    public void OnlyAHexColorReachesThePage(string? accentColor)
    {
        Assert.IsNull(TenantAccentStyle.Build(accentColor));
    }

    /// <summary>Whichever color an admin picks, light, dark or grey, the text on it and it as text stay readable in every design system.</summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow("#ffffff")]
    [DataRow("#000000")]
    [DataRow("#ffd600")]
    [DataRow("#0a1f44")]
    [DataRow("#808080")]
    [DataRow("#e11d48")]
    public void AnyColorStaysReadable(string accentColor)
    {
        Assert.Contains("--bit-clr-pri:", TenantAccentStyle.Build(accentColor)!.Value.Value);

        foreach (var designSystem in AppDesignSystems.All)
        {
            foreach (var isDark in new[] { false, true })
            {
                var theme = isDark ? BitThemeFactory.CreateDarkTheme(accentColor) : BitThemeFactory.CreateLightTheme(accentColor);
                AssertReads(theme.Color.Primary.Text!, theme.Color.Primary.Main!);

                var variables = designSystem.CreateAccentVariables(theme, accentColor, isDark);

                if (variables.TryGetValue("--md-sys-color-primary", out var materialPrimary))
                {
                    AssertReads(variables["--md-sys-color-on-primary"], materialPrimary);
                }

                if (variables.TryGetValue("--glass-tint", out var tint))
                {
                    AssertReads("#FFFFFF", variables["--glass-tint-fill"]);
                    // As text on the page, and under the text a checked control draws on it.
                    AssertReads(tint, isDark ? "#1C1C1E" : "#F2F2F7");
                    AssertReads(isDark ? "#000000" : "#FFFFFF", tint);
                }

                void AssertReads(string text, string background) => Assert.IsGreaterThanOrEqualTo(4.5, BitThemeColorContrast.GetContrastRatio(text, background),
                    $"{designSystem.Name}, {(isDark ? "dark" : "light")}: {text} on {background}.");
            }
        }
    }
}
