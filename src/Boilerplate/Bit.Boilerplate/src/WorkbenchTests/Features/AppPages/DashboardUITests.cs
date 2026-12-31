using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The app's dashboard in the Workbench: its figures and charts for each demo user, the layout the view keeps, and its data states, as the app shows each.</summary>
[TestClass, TestCategory("UITest")]
public class DashboardUITests : AppViewPageTest
{
    private ILocator Widgets => View().GetByRole(AriaRole.List, new() { Name = AppStrings.Dashboard, Exact = true }).Locator("[role=listitem][class*='span-']");

    private ILocator EditButton => View().GetByRole(AriaRole.Button, new() { Name = AppStrings.Edit, Exact = true });

    private ILocator KeyFigures => View().GetByRole(AriaRole.List, new() { Name = AppStrings.DashboardKeyFigures, Exact = true });

    private ILocator Kpis => Widgets.Filter(new() { Has = KeyFigures });

    private ILocator RevenueChart => Widgets.Filter(new() { HasText = AppStrings.DashboardRevenueByMonth });

    private ILocator ProductsChart => Widgets.Filter(new() { HasText = AppStrings.DashboardProductsPerCategory });

    private ILocator TopProducts => Widgets.Filter(new() { HasText = AppStrings.DashboardTopProducts });

    private ILocator MostLovedProducts => Widgets.Filter(new() { HasText = AppStrings.DashboardMostLovedProducts });
    private ILocator Reviews => Widgets.Filter(new() { HasText = AppStrings.DashboardReviewsSubtitle });
    private ILocator RecentOrders => Widgets.Filter(new() { HasText = AppStrings.DashboardRecentOrders });

    private ILocator Unreachable => View().GetByText(AppStrings.LoadFailed, new() { Exact = true }).First;

    /// <summary>A widget's place in the layout the page keeps on the device, as the view saves it: its id, span and whether it's hidden.</summary>
    private static string SavedLayout(string widget, int span, bool hidden) => $"{widget}:{span}:{hidden}";

    private ILocator Figure(string label) => KeyFigures.GetByRole(AriaRole.Listitem).Filter(new() { HasText = label }).Locator(".kpi-value");

    private static async Task<int> SpanOf(ILocator widget) => int.Parse(Regex.Match(await widget.GetAttributeAsync("class") ?? string.Empty, @"\bspan-(\d+)\b").Groups[1].Value, CultureInfo.InvariantCulture);

    private ILocator ResizeButton(ILocator widget) => widget.GetByRole(AriaRole.Button, new() { Name = AppStrings.Resize, Exact = true });

    private ILocator HideButton(ILocator widget) => widget.GetByRole(AriaRole.Button, new() { Name = AppStrings.Hide, Exact = true });

    [TestMethod]
    public async Task TheDashboard_Should_ShowItsFiguresChartsAndListsToEveryDemoUser()
    {
        await OpenWorkbench("dashboard");

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AppDashboardTitle);

        foreach (var label in new[] { AppStrings.DashboardRevenue, AppStrings.DashboardOrders, AppStrings.DashboardVisits, AppStrings.DashboardVisitToOrder })
        {
            await Expect(Figure(label)).ToHaveTextAsync(new Regex(@"\d"));
        }

        await Expect(RevenueChart.GetByRole(AriaRole.Application, new() { Name = AppStrings.DashboardRevenueByMonth, Exact = true })).ToBeVisibleAsync();
        await Expect(ProductsChart.GetByRole(AriaRole.Application, new() { Name = AppStrings.DashboardProductsPerCategory, Exact = true })).ToBeVisibleAsync();
        await Expect(TopProducts.GetByRole(AriaRole.Listitem).First).ToBeVisibleAsync();
        await Expect(RecentOrders.GetByRole(AriaRole.Listitem).First).ToBeVisibleAsync();
        await Expect(MostLovedProducts.GetByRole(AriaRole.Listitem).First).ToBeVisibleAsync();
        await Expect(Reviews.GetByRole(AriaRole.Listitem).First).ToBeVisibleAsync();

        foreach (var user in new[] { 1, 2 })
        {
            await OpenWorkbench("dashboard", $"?user={user}");

            await Expect(Kpis).ToBeVisibleAsync();
            await Expect(View().GetByText(AppStrings.NotAuthorizedSignedOutTitle)).ToHaveCountAsync(0);
        }
    }

    [TestMethod]
    public async Task AHiddenOrResizedWidget_Should_StayThatWayAfterAReload()
    {
        // A phone shows the widgets in one column, so it has no Resize.
        await OpenWorkbench("dashboard", "?device=desktop-1536");

        await Press(EditButton);

        var span = await SpanOf(Kpis);

        await Press(ResizeButton(Kpis));
        await Expect(Kpis).Not.ToHaveClassAsync(new Regex($@"\bspan-{span}\b"));

        span = await SpanOf(Kpis);

        await Press(HideButton(ProductsChart));
        await Expect(HideButton(ProductsChart)).ToHaveAttributeAsync("aria-pressed", "true");

        await Press(EditButton);

        await Expect(ProductsChart).ToHaveCountAsync(0);

        await WaitUntilSaved(state => state.Contains(SavedLayout("KpisWidget", span, hidden: false), StringComparison.Ordinal)
                                      && Regex.IsMatch(state, @"ProductsPerCategoryWidget:\d+:True"));
        await ReloadTheView();

        await Expect(Kpis).ToHaveClassAsync(new Regex($@"\bspan-{span}\b"));
        await Expect(ProductsChart).ToHaveCountAsync(0);

        await Press(EditButton);
        await Press(HideButton(ProductsChart));
        await Expect(HideButton(ProductsChart)).ToHaveAttributeAsync("aria-pressed", "false");
        await Press(EditButton);

        await Expect(ProductsChart.GetByRole(AriaRole.Application)).ToBeVisibleAsync();
    }

    // A drag is a mouse's on a desktop and a held finger's on a phone.
    [TestMethod, OnADesktopAndAPhone]
    public async Task AWidget_Should_BeDraggedToAnotherPlaceOnlyWhileEditingAndStayThereAfterAReload(WorkbenchSurface surface)
    {
        await OpenWorkbench("dashboard");

        await Expect(RevenueChart.GetByRole(AriaRole.Application)).ToBeVisibleAsync();

        await Drag(RevenueChart.GetByRole(AriaRole.Heading), Kpis);

        await Expect(Widgets.First.GetByRole(AriaRole.List, new() { Name = AppStrings.DashboardKeyFigures, Exact = true })).ToBeVisibleAsync();

        await Press(EditButton);

        // A user lets go once the list shows the move: until the server has taken it up, which takes longer in Material, a drop puts the widget back.
        await Drag(RevenueChart.GetByRole(AriaRole.Heading), Kpis, () => Expect(Widgets.First).ToContainTextAsync(AppStrings.DashboardRevenueByMonth));

        await Expect(Widgets.First).ToContainTextAsync(AppStrings.DashboardRevenueByMonth);
        await Expect(Widgets.Nth(1).GetByRole(AriaRole.List, new() { Name = AppStrings.DashboardKeyFigures, Exact = true })).ToBeVisibleAsync();

        await ReloadTheViewOnceSaved("\"dashboard-widgets\":\"RevenueWidget");

        await Expect(Widgets.First).ToContainTextAsync(AppStrings.DashboardRevenueByMonth);
    }

    [TestMethod]
    public async Task TheDataStates_Should_ReachTheProductsPerCategory()
    {
        await OpenWorkbench("dashboard", "?data=loading");

        await Expect(RevenueChart.GetByRole(AriaRole.Application)).ToBeVisibleAsync();
        await Expect(ProductsChart.GetByRole(AriaRole.Application)).ToHaveCountAsync(0);
        await Expect(ProductsChart.GetByText(AppStrings.DashboardNoProductsYet)).ToHaveCountAsync(0);
        await Expect(Unreachable).ToHaveCountAsync(0);

        await OpenWorkbench("dashboard", "?data=empty");

        await Expect(ProductsChart.GetByText(AppStrings.DashboardNoProductsYet)).ToBeVisibleAsync();
        await Expect(ProductsChart.GetByRole(AriaRole.Application)).ToHaveCountAsync(0);
        await Expect(Unreachable).ToHaveCountAsync(0);

        await OpenWorkbench("dashboard", "?data=error");

        await Expect(Unreachable).ToBeVisibleAsync();
        await Expect(ProductsChart.GetByRole(AriaRole.Application)).ToHaveCountAsync(0);
        await Expect(RevenueChart.GetByRole(AriaRole.Application)).ToBeVisibleAsync();
    }

    /// <summary>
    /// Drags with the mouse, or a finger held long enough for a drag on a phone, and lets go over the part of the target in sight
    /// under the app's header: let go over the header, the widget moves only if the server took up the drag before the pointer left the list.
    /// It lets go once <paramref name="beforeLettingGo"/>, when given, is done.
    /// </summary>
    private async Task Drag(ILocator from, ILocator to, Func<Task>? beforeLettingGo = null)
    {
        await from.ScrollIntoViewIfNeededAsync();

        var source = (await from.BoundingBoxAsync())!;
        var target = (await to.BoundingBoxAsync())!;
        var header = (await Header.BoundingBoxAsync())!;

        var (startX, startY) = (source.X + source.Width / 2, source.Y + source.Height / 2);
        var endY = (Math.Max(target.Y, header.Y + header.Height) + target.Y + target.Height) / 2;

        if (IsPhone is false)
        {
            // In steps: a single jump never finds the drop.
            await Page.Mouse.MoveAsync(startX, startY);
            await Page.Mouse.DownAsync();
            await Page.Mouse.MoveAsync(target.X + target.Width / 4, endY, new() { Steps = 12 });

            if (beforeLettingGo is not null)
            {
                await beforeLettingGo();
            }

            await Page.Mouse.UpAsync();
            return;
        }

        await SwipeWithAFinger((startX, startY), (target.X + target.Width / 2, endY), holdMilliseconds: 300, beforeLettingGo);

        // Outside editing the swipe scrolls the page, and a tap while it coasts only stops it.
        await from.EvaluateAsync("""
            () => new Promise(resolve => {
                let still = setTimeout(resolve, 150);
                document.addEventListener('scroll', () => { clearTimeout(still); still = setTimeout(resolve, 150); }, true);
            })
            """);
    }
}
