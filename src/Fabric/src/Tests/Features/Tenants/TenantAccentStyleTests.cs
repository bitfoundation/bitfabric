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

    /// <summary>Whichever color a team's admin picks, light, dark or grey, the text on it and it as text stay readable.</summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow("#ffffff")]
    [DataRow("#000000")]
    [DataRow("#ffd600")]
    [DataRow("#0a1f44")]
    [DataRow("#808080")]
    [DataRow("#e11d48")]
    public void AnyColorStaysReadable(string accentColor)
    {
        foreach (var (isDark, card) in new[] { (false, "#F9F8F7"), (true, "#282726") })
        {
            var primary = TenantAccentStyle.CreateTheme(accentColor, isDark).Color.Primary;

            AssertReads(primary.Main!, AppThemePresets.Background(isDark));
            AssertReads(primary.Main!, card);
            AssertReads(primary.Text!, primary.Main!);
        }

        static void AssertReads(string text, string background) =>
            Assert.IsGreaterThanOrEqualTo(4.5, BitThemeColorContrast.GetContrastRatio(text, background), $"{text} on {background}.");
    }
}
