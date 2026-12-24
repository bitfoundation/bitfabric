using Bit.BlazorUI;

namespace Bit.Fabric.Tests.Features.Tenants;

/// <summary>The primary color a team's accent color gives its status pages (See <see cref="TenantAccentStyle"/>).</summary>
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

    /// <summary>Whichever color an admin picks, light, dark or grey, the text on it stays readable in light and in dark.</summary>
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

        foreach (var theme in new[] { BitThemeFactory.CreateLightTheme(accentColor), BitThemeFactory.CreateDarkTheme(accentColor) })
        {
            Assert.IsGreaterThanOrEqualTo(4.5, BitThemeColorContrast.GetContrastRatio(theme.Color.Primary.Text!, theme.Color.Primary.Main!),
                $"{theme.Color.Primary.Text} on {theme.Color.Primary.Main}.");
        }
    }
}
