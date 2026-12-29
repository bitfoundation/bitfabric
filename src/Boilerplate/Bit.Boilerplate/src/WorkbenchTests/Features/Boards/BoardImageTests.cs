using Bunit;
using System.Globalization;
using Boilerplate.Workbench.Components.Boards;

namespace Boilerplate.WorkbenchTests.Features.Boards;

/// <summary>
/// A picture on a board, rendered in memory: a click shows it large over the page in its frame's viewer, with the viewer's
/// buttons in the board's language, and nothing opens it in a new tab.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class BoardImageTests
{
    [TestMethod]
    public async Task APicture_Should_OpenLargeOverThePageWhenClicked()
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = ctx.Render<BoardFrame>(p => p
            .Add(x => x.Title, "Before and after")
            .Add(x => x.Language, "fa")
            .AddChildContent<BoardBlock>(block => block
                .Add(x => x.Title, "Sign in")
                .AddChildContent<BoardImage>(image => image
                    .Add(x => x.Src, "images/boards/test/sign-in.png")
                    .Add(x => x.Alt, "The sign-in page")
                    .Add(x => x.AspectRatio, "412/720"))));

        Assert.IsNull(cut.Find(".board-image").QuerySelector("a"), "A picture is no link that leaves the page.");
        Assert.IsEmpty(cut.FindAll("[aria-modal=true]"));

        cut.Find(".board-image [role=button]").Click();

        cut.WaitForAssertion(() =>
        {
            var viewer = cut.Find("[aria-modal=true]");

            var image = viewer.QuerySelector("img");
            Assert.IsNotNull(image);
            Assert.AreEqual("images/boards/test/sign-in.png", image.GetAttribute("src"));
            // A block slides in as it scrolls into view, which would hold a viewer inside it to the block's own size.
            Assert.IsNull(viewer.Closest(".block"), "The viewer covers the page from outside the board's blocks.");

            var zoomIn = WorkbenchStrings.ResourceManager.GetString(nameof(WorkbenchStrings.ZoomIn), CultureInfo.GetCultureInfo("fa"));
            Assert.Contains(zoomIn, viewer.QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")), "Its buttons speak the board's language.");
        });
    }
}
