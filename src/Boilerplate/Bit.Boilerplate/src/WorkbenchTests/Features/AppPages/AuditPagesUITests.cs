namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>
/// The activity log, Your activity and a product's history in every design system: the panel a row or a product's history
/// opens, the list of days, and the row a panel is open on.
/// </summary>
[TestClass, TestCategory("UITest")]
public class AuditPagesUITests : WorkbenchPageTest
{
    private static readonly string[] designs = ["fluent2", "material", "glass", "basic"];

    /// <summary>The activity log with its newest row open, and the Products page with Model 3's history open.</summary>
    private static readonly (string PageKey, string Query)[] openPanels = [("activity-log", "sw-row=open"), ("product-history", "sw-history=open")];

    private ILocator OpenPanel => Page.GetByRole(AriaRole.Dialog).Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Level = 2 }) });

    /// <summary>The nearest of an element and its ancestors that paints a background, and whether it is a BitCard.</summary>
    private const string Surface = """
        element => {
            for (let current = element; current; current = current.parentElement) {
                if (getComputedStyle(current).backgroundColor === 'rgba(0, 0, 0, 0)') continue;
                return current.classList.contains('bit-crd') ? 'a card' : `${current.tagName.toLowerCase()}.${current.className}`;
            }
            return 'nothing';
        }
        """;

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
    public async Task APanelsTitle_Should_TakeTheDesignSystemsPanelTitleFont(WorkbenchSurface surface)
    {
        foreach (var design in designs)
        {
            foreach (var (pageKey, query) in openPanels)
            {
                await OpenPreview(pageKey, $"?design={design}&{query}");

                Assert.AreEqual("the panel's title font", await OpenPanel.GetByRole(AriaRole.Heading, new() { Level = 2 }).EvaluateAsync<string>("""
                    title => {
                        const probe = document.createElement('span');
                        probe.style.fontSize = 'var(--bit-Panel-header-font-size, var(--bit-tpg-fs-xl))';
                        probe.style.fontWeight = 'var(--bit-Panel-header-font-weight, var(--bit-tpg-fw-semibold))';
                        title.parentElement.appendChild(probe);
                        const font = style => `${style.fontSize} ${style.fontWeight}`;
                        const [own, panels] = [font(getComputedStyle(title)), font(getComputedStyle(probe))];
                        probe.remove();
                        return own === panels ? "the panel's title font" : `${own} where the panel's title is ${panels}`;
                    }
                    """), $"In {design}, {pageKey}'s panel title isn't drawn as the design system's panel titles.");
            }
        }
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task YourActivity_Should_ListEachDayOnTheDesignSystemsCard(WorkbenchSurface surface)
    {
        foreach (var design in designs)
        {
            await OpenPreview("activity-mine", $"?design={design}");

            var days = Page.Locator("ol.rows");
            await Expect(days.First).ToBeVisibleAsync();

            foreach (var day in await days.AllAsync())
            {
                Assert.AreEqual("a card", await day.EvaluateAsync<string>(Surface), $"In {design}, a day's rows sit on a box of their own.");
            }
        }
    }

    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithoutAgent)]
    public async Task InAProductsHistory_TheSystemsChanges_Should_HaveTheSameCoinAsAPersons(WorkbenchSurface surface)
    {
        foreach (var design in designs)
        {
            await OpenPreview("product-history", $"?design={design}&sw-history=open");

            var coins = await OpenPanel.Locator("li").EvaluateAllAsync<string[]>("""
                changes => changes.map(change => {
                    const avatar = change.firstElementChild;
                    const coin = [avatar, ...avatar.querySelectorAll('*')].find(element => getComputedStyle(element).backgroundColor !== 'rgba(0, 0, 0, 0)');
                    return coin ? getComputedStyle(coin).backgroundColor : 'none';
                })
                """);

            Assert.IsGreaterThan(1, coins.Length, "Model 3's sample history has a change by the system and changes by people, which this test needs.");
            Assert.HasCount(1, coins.Distinct().ToArray(), $"In {design}, the changes' coins differ: {string.Join(", ", coins)}.");
        }
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task TheRowAPanelIsOpenOn_Should_TakeTheDesignSystemsSelectedRowWash(WorkbenchSurface surface)
    {
        foreach (var design in designs)
        {
            await OpenPreview("activity-log", $"?design={design}");
            await Press(Page.GetByRole(AriaRole.Table, new() { Name = AppStrings.AuditLogTitle, Exact = true }).GetByRole(AriaRole.Cell).First);
            await ExpectTheSelectedRowWash(design, "the activity log");

            // The second row, as the products' grid stripes every other row.
            await OpenPreview("product-history", $"?design={design}");
            await Press(Page.GetByTitle(AppStrings.AuditHistory, new() { Exact = true }).Nth(1));
            await ExpectTheSelectedRowWash(design, "the products' grid");
        }
    }

    private async Task ExpectTheSelectedRowWash(string design, string grid)
    {
        var row = Page.Locator(".selected-row");
        await Expect(row).ToHaveCountAsync(1);

        Assert.AreEqual("the wash", await row.EvaluateAsync<string>("""
            row => {
                const probe = document.createElement('div');
                probe.style.backgroundColor = 'var(--bit-DataGrid-selected-background, var(--bit-clr-pri-tint))';
                row.appendChild(probe);
                const wash = getComputedStyle(probe).backgroundColor;
                probe.remove();
                const cells = [...row.children].map(cell => getComputedStyle(cell).backgroundColor);
                return cells.every(cell => cell === wash) ? 'the wash' : `${cells.join(', ')} where the wash is ${wash}`;
            }
            """), $"In {design}, the row of {grid} a panel is open on doesn't show the design system's selected-row wash.");
    }
}
