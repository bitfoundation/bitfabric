using Bunit;
using Boilerplate.Workbench.Components.Boards;

namespace Boilerplate.WorkbenchTests.Features.Boards;

/// <summary>
/// A board's versions, rendered in memory: every board in the catalog declares them, the board shows its current one,
/// which opens what changed in each, newest first, in the board's own language and on the Gregorian calendar, each date
/// with a tooltip that says its time in the viewer's time zone, and each card on the section's own board shows its version
/// and when it last changed.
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
            Versions = [new(1, "2026-11-25T10:00:00+01:00", "نسخهٔ نخست"), new(2, "2026-12-01T12:30:00+01:00", "ماشین‌حساب تازه")]
        };

        var cut = Render(ctx, board, "fa");
        var persian = CultureInfo.GetCultureInfo("fa");

        Assert.AreEqual("نسخهٔ 2", cut.Find(".version-chip").TextContent.Trim());
        Assert.AreEqual(string.Format(persian, WorkbenchStrings.ResourceManager.GetString(nameof(WorkbenchStrings.BoardVersion), persian)!, 2), cut.Find(".version-chip").TextContent.Trim());

        cut.Find(".version-chip").Click();

        cut.WaitForAssertion(() => Assert.AreEqual(WorkbenchStrings.ResourceManager.GetString(nameof(WorkbenchStrings.BoardVersions), persian), cut.Find(".versions-title").TextContent.Trim()));
        Assert.AreSequenceEqual(new[] { "نسخهٔ 2", "نسخهٔ 1" }, cut.FindAll(".version-name").Select(name => name.TextContent.Trim()).ToArray());
        // Until the browser names the viewer's time zone, the dates are this machine's, which can be a day either side.
        var gregorian = WorkbenchTimes.Gregorian(persian);
        Assert.AreEqual("1 دسامبر 2026", new DateTime(2026, 12, 1).ToString("d MMMM yyyy", gregorian), "Its dates are Gregorian, as the boards' own are.");
        Assert.AreSequenceEqual(board.Versions.OrderByDescending(version => version.Number).Select(version => TimeZoneInfo.ConvertTime(version.At, TimeZoneInfo.Local).ToString("d MMMM yyyy", gregorian)).ToArray(), cut.FindAll(".version-date").Select(date => date.TextContent.Trim()).ToArray());
        Assert.AreEqual("2026-12-01T12:30:00.0000000+01:00", cut.Find(".version-date").GetAttribute("datetime"));
        Assert.AreEqual("0", cut.Find(".version-date").GetAttribute("tabindex"), "Its time shows on keyboard focus too.");

        // Until the browser names the viewer's time zone, the time is this machine's.
        var time = TimeZoneInfo.ConvertTime(board.Version!.At, TimeZoneInfo.Local).ToString("t", persian);
        Assert.Contains(time, cut.Find(".versions-timeline").TextContent, "The tooltip says the time.");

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
            var card = cut.Find($"a.board-card[href='{WorkbenchUrls.Board(board.Id)}']").ParentElement!;
            var changed = TimeZoneInfo.ConvertTime(board.LastChanged!.Value, TimeZoneInfo.Local);

            Assert.AreEqual(string.Format(CultureInfo.CurrentUICulture, WorkbenchStrings.BoardVersion, board.Version!.Number), card.QuerySelector(".card-version")!.TextContent.Trim());
            Assert.AreEqual(changed.ToString("d MMM yyyy", CultureInfo.CurrentUICulture), card.QuerySelector(".card-time")!.TextContent.Trim());
            Assert.Contains(changed.ToString("t", CultureInfo.CurrentUICulture), card.QuerySelector(".card-date")!.TextContent, "The tooltip says the time.");
        }
    }
}
