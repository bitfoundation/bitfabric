using Bunit;
using Boilerplate.Workbench.Components.Boards;

namespace Boilerplate.WorkbenchTests.Features.Boards;

/// <summary>
/// A board's versions, rendered in memory: every board in the catalog declares them, the board shows its current one,
/// which opens what changed in each, newest first, in the board's own language and on the Gregorian calendar, and each card
/// on the section's own board shows its version.
/// </summary>
[TestClass, TestCategory("UITest")]
public class BoardVersionsTests
{
    private static IRenderedComponent<CascadingValue<WorkbenchBoard>> Render(BunitContext ctx, WorkbenchBoard board, string language)
    {
        return ctx.Render<CascadingValue<WorkbenchBoard>>(p => p
            .Add(x => x.Value, board)
            .Add(x => x.IsFixed, true)
            .AddChildContent<BoardFrame>(frame => frame
                .Add(x => x.Title, "Taking payments")
                .Add(x => x.Language, language)));
    }

    [TestMethod]
    public void EveryBoard_Should_DeclareItsVersionsFromOneUp()
    {
        foreach (var board in WorkbenchBoardCatalog.Boards)
        {
            var numbers = board.Versions.Select(version => version.Number).Order().ToArray();

            Assert.IsNotEmpty(numbers, $"The board {board.Id} declares no version.");
            Assert.AreSequenceEqual(Enumerable.Range(1, numbers.Length).ToArray(), numbers, $"The board {board.Id} skips or repeats a version.");
            Assert.DoesNotContain(version => string.IsNullOrWhiteSpace(version.NoteKey), board.Versions, $"A version of the board {board.Id} says nothing of what changed.");
        }
    }

    [TestMethod]
    public async Task ABoardInPersian_Should_ShowItsVersionsNewestFirstInPersianInAnEnglishWorkbench()
    {
        await using var ctx = WorkbenchBunit.Create();

        var board = WorkbenchBoardCatalog.Find("payments")! with
        {
            Id = $"test-{Guid.NewGuid():N}",
            Versions = [new(1, new(2026, 11, 25), "نسخهٔ نخست"), new(2, new(2026, 12, 1), "ماشین‌حساب تازه")]
        };

        var cut = Render(ctx, board, "fa");
        var persian = CultureInfo.GetCultureInfo("fa");

        Assert.AreEqual("نسخهٔ 2", cut.Find(".version-chip").TextContent.Trim());
        Assert.AreEqual(string.Format(persian, WorkbenchStrings.ResourceManager.GetString(nameof(WorkbenchStrings.BoardVersion), persian)!, 2), cut.Find(".version-chip").TextContent.Trim());

        cut.Find(".version-chip").Click();

        cut.WaitForAssertion(() => Assert.AreEqual(WorkbenchStrings.ResourceManager.GetString(nameof(WorkbenchStrings.BoardVersions), persian), cut.Find(".versions-title").TextContent.Trim()));
        Assert.AreSequenceEqual(new[] { "نسخهٔ 2", "نسخهٔ 1" }, cut.FindAll(".version-name").Select(name => name.TextContent.Trim()).ToArray());
        Assert.AreSequenceEqual(new[] { "1 دسامبر 2026", "25 نوامبر 2026" }, cut.FindAll(".version-date").Select(date => date.TextContent.Trim()).ToArray(), "Its dates are Gregorian, as the boards' own are.");

        var markup = cut.Markup;
        Assert.IsLessThan(markup.IndexOf("نسخهٔ نخست", StringComparison.Ordinal), markup.IndexOf("ماشین‌حساب تازه", StringComparison.Ordinal), "The newest note comes first.");
    }

    [TestMethod]
    public async Task ABoardWithNoVersions_Should_ShowNone()
    {
        await using var ctx = WorkbenchBunit.Create();

        var board = WorkbenchBoardCatalog.Find("payments")! with { Id = $"test-{Guid.NewGuid():N}", Versions = [] };

        Assert.IsEmpty(Render(ctx, board, "en").FindAll(".version-chip"));
    }

    [TestMethod]
    public async Task TheBoardsCards_Should_ShowEachBoardsVersion()
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = ctx.Render<BoardsOverview>();

        foreach (var board in WorkbenchBoardCatalog.Boards)
        {
            var card = cut.Find($"a.board-card[href='{WorkbenchUrls.Board(board.Id)}']");

            Assert.AreEqual(string.Format(CultureInfo.CurrentUICulture, WorkbenchStrings.BoardVersion, board.Version!.Number), card.QuerySelector(".card-version")!.TextContent.Trim());
        }
    }
}
