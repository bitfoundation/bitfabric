//+:cnd:noEmit
namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The activity log and a product's history in every design system: the panel a row or a product's history opens, and the row a panel is open on.</summary>
[TestClass, TestCategory("UITest")]
public class AuditPagesUITests : WorkbenchPageTest
{
    private static readonly string[] designs = [.. AppDesignSystems.All.Select(designSystem => designSystem.Key)];

    /// <summary>The activity log with its newest row open, and the Products page with the first product's history open.</summary>
    private static readonly (string PageKey, string Query)[] openPanels =
    [
        ("activity-log", "sw-row=open"),
        //#if (module == "Admin")
        ("product-history", "sw-history=open")
        //#endif
    ];

    private ILocator OpenPanel => Page.GetByRole(AriaRole.Dialog).Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Level = 2 }) });

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task OnAPhone_ThePanels_Should_StayOnTheScreen(WorkbenchSurface surface)
    {
        foreach (var design in designs)
        {
            foreach (var (pageKey, query) in openPanels)
            {
                await OpenPreview(pageKey, $"?design={design}&{query}");
                await WaitUntilAtRest(OpenPanel);

                // Glass turns a sheet that fills the screen opaque a frame after it has opened, which may change its size.
                Assert.AreEqual("on the screen", await OpenPanel.EvaluateAsync<string>("""
                    async panel => {
                        await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
                        const box = panel.getBoundingClientRect();
                        return box.left >= 0 && box.right <= innerWidth + 0.5 ? 'on the screen' : `from ${box.left} to ${box.right} of ${innerWidth}`;
                    }
                    """), $"In {design}, {pageKey}'s panel reaches past the screen's sides.");
            }
        }
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task TheRowAPanelIsOpenOn_Should_StandOutFromTheOtherRows(WorkbenchSurface surface)
    {
        foreach (var design in designs)
        {
            await OpenPreview("activity-log", $"?design={design}");
            await ExpectTheRowMarked(Page.GetByRole(AriaRole.Table, new() { Name = AppStrings.AuditLogTitle, Exact = true }).GetByRole(AriaRole.Cell).First, design, "the activity log");
            //#if (module == "Admin")

            // The second row, as the products' grid stripes every other row.
            await OpenPreview("product-history", $"?design={design}");
            await ExpectTheRowMarked(Page.GetByTitle(AppStrings.AuditHistory, new() { Exact = true }).Nth(1), design, "the products' grid");
            //#endif
        }
    }

    /// <summary>Opens a row's panel through an element in it and checks that every cell of the row then paints another color than before.</summary>
    private async Task ExpectTheRowMarked(ILocator inTheRow, string design, string grid)
    {
        var row = inTheRow.Locator("xpath=ancestor::*[self::tr or @role='row'][1]");

        await Expect(row).ToBeVisibleAsync();
        await Page.Mouse.MoveAsync(0, 0);

        var before = await row.EvaluateAsync<string[]>($"row => [...row.children].map({Painted})");

        await Press(inTheRow);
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
            """, before), $"In {design}, the row of {grid} a panel is open on looks like the other rows.");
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
