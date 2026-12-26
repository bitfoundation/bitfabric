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
}
