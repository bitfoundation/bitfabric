namespace Bit.Fabric.WorkbenchTests.Features.AppPages;

/// <summary>The activity log in a view: the panel a row opens, and the row a panel is open on.</summary>
[TestClass, TestCategory("UITest")]
public class AuditPagesUITests : WorkbenchPageTest
{
    private ILocator OpenPanel => Page.GetByRole(AriaRole.Dialog).Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Level = 2 }) });

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task OnAPhone_ThePanel_Should_StayOnTheScreen(WorkbenchSurface surface)
    {
        await OpenPreview("activity-log", "?sw-row=open");
        await WaitUntilAtRest(OpenPanel);

        Assert.AreEqual("on the screen", await OpenPanel.EvaluateAsync<string>("""
            panel => {
                const box = panel.getBoundingClientRect();
                return box.left >= 0 && box.right <= innerWidth + 0.5 ? 'on the screen' : `from ${box.left} to ${box.right} of ${innerWidth}`;
            }
            """));
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task TheRowAPanelIsOpenOn_Should_StandOutFromTheOtherRows(WorkbenchSurface surface)
    {
        await OpenPreview("activity-log");

        var cell = Page.GetByRole(AriaRole.Table, new() { Name = AppStrings.AuditLogTitle, Exact = true }).GetByRole(AriaRole.Cell).First;
        var row = cell.Locator("xpath=ancestor::*[self::tr or @role='row'][1]");

        await Expect(row).ToBeVisibleAsync();
        await Page.Mouse.MoveAsync(0, 0);

        var before = await row.EvaluateAsync<string[]>($"row => [...row.children].map({Painted})");

        await Press(cell);
        await Page.Mouse.MoveAsync(0, 0);

        Assert.AreEqual("marked", await row.EvaluateAsync<string>($$"""
            async (row, before) => {
                const painted = {{Painted}};
                const deadline = performance.now() + 2000;
                let after;
                do {
                    after = [...row.children].map(painted);
                    if (after.every((color, index) => color !== before[index])) return 'marked';
                    await new Promise(resolve => setTimeout(resolve, 50));
                } while (performance.now() < deadline);
                return `${after.join(', ')} where it was ${before.join(', ')}`;
            }
            """, before), "The row a panel is open on looks like the other rows.");
    }

    /// <summary>The color a cell shows: its own background, or the nearest one painted behind it.</summary>
    private const string Painted = """
        cell => {
            for (let current = cell; current; current = current.parentElement) {
                const color = getComputedStyle(current).backgroundColor;
                if (color !== 'rgba(0, 0, 0, 0)') return color;
            }
            return 'none';
        }
        """;
}
