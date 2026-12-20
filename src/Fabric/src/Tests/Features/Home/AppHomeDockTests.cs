using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;
using Bunit;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// "Get started" on the screen's edge is told by its page whether to show, on every callback of the observers that watch the
/// hero and the closing band, and renders only when that changes: on /features a render of the page is hundreds of components,
/// which a phone running WebAssembly felt on every scroll past either of them (#540).
/// </summary>
[TestClass, TestCategory("FastTest")]
public class AppHomeDockTests
{
    [TestMethod]
    public async Task TheDock_Should_RenderOnlyWhenItsVisibilityChanges()
    {
        await using var ctx = new BunitContext();

        var cut = ctx.Render<AppHomeDock>(parameters => parameters.AddChildContent("<a class=\"ah-dock-button\">Get started</a>"));
        var dock = () => cut.Find(".ah-dock");

        Assert.AreEqual(1, cut.RenderCount);
        Assert.IsFalse(dock().ClassList.Contains("is-shown"), "The dock shows before the page's own button has scrolled away.");
        Assert.IsTrue(dock().HasAttribute("inert"), "The hidden dock's button can still be reached.");

        await cut.Instance.SetShown(false);
        Assert.AreEqual(1, cut.RenderCount, "Told what it already is, the dock rendered.");

        await cut.Instance.SetShown(true);
        await cut.Instance.SetShown(true);
        Assert.AreEqual(2, cut.RenderCount, "Shown, the dock should render once, however often it's told.");
        Assert.IsTrue(dock().ClassList.Contains("is-shown"), "Told to show, the dock didn't.");
        Assert.IsFalse(dock().HasAttribute("inert"), "The shown dock's button can't be reached.");

        await cut.Instance.SetShown(false);
        Assert.AreEqual(3, cut.RenderCount);
        Assert.IsFalse(dock().ClassList.Contains("is-shown"), "Told to hide, the dock didn't.");
        Assert.IsTrue(dock().HasAttribute("inert"), "The hidden dock's button can still be reached.");
    }
}
