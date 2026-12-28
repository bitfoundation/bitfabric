using Bit.Fabric.Tests.Features.Culture;

namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// The native apps' and the standalone web app's host pages are static files no server renders, so nothing but this keeps them
/// on what the served app's head reads from <see cref="AppThemePresets"/>.
/// </summary>
[TestClass]
public class StaticHostPagesTests
{
    [TestMethod, TestCategory("FastTest")]
    [DataRow("Bit.Fabric.Client.Maui")]
    [DataRow("Bit.Fabric.Client.Web")]
    public void AStaticHostPage_Should_DrawTheThemesIcons(string project)
    {
        var html = File.ReadAllText(Path.Combine(SupportedCulturesInMainActivityTests.FindRepositoryRoot(), "src", "Client", project, "wwwroot", "index.html"));

        Assert.AreEqual(AppThemePresets.IconSet, Regex.Match(html, "<html[^>]*\\sbit-icons=\"([^\"]*)\"").Groups[1].Value,
            $"{project}'s root names another icon set than the theme's, so its icons are drawn oversized in Fabric MDL2.");
        Assert.Contains($"_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.{AppThemePresets.IconSet}.css", html, $"{project} doesn't link the theme's icon set.");
    }
}
