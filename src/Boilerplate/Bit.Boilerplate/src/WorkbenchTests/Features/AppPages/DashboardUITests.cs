//+:cnd:noEmit
//#if (module == "Admin")
using Boilerplate.WorkbenchTests.Features.Chrome;
using Boilerplate.WorkbenchTests.Features.Showcases;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The app's dashboard in the Workbench: its figures and charts on the app's sample data, editing its layout, and who may open it.</summary>
[TestClass, TestCategory("UITest")]
public class DashboardUITests : AppViewPageTest
{
    // Only the widgets: the figures, the top models and the orders are lists of their own inside them.
    private ILocator Widgets => View().GetByRole(AriaRole.List, new() { Name = AppStrings.Dashboard, Exact = true }).Locator("[role=listitem][class*='span-']");

    private ILocator EditButton => View().GetByRole(AriaRole.Button, new() { Name = AppStrings.Edit, Exact = true });

    private ILocator KeyFigures => View().GetByRole(AriaRole.List, new() { Name = AppStrings.DashboardKeyFigures, Exact = true });

    private ILocator Kpis => Widgets.Filter(new() { Has = KeyFigures });

    private ILocator RevenueChart => Widgets.Filter(new() { HasText = AppStrings.DashboardRevenueByMonth });

    private ILocator BrandsChart => Widgets.Filter(new() { HasText = AppStrings.DashboardSalesByBrand });

    private ILocator TopModels => Widgets.Filter(new() { HasText = AppStrings.DashboardTopModels });

    private ILocator RecentOrders => Widgets.Filter(new() { HasText = AppStrings.DashboardRecentOrders });

    /// <summary>A widget's place in the layout the page keeps on the device, as the view saves it: its id, span and whether it's hidden.</summary>
    private static string SavedLayout(string widget, int span, bool hidden) => $"{widget}:{span}:{hidden}";

    /// <summary>The figure of the tile whose text has the label: no label is part of another tile's text.</summary>
    private ILocator Figure(string label) => KeyFigures.GetByRole(AriaRole.Listitem).Filter(new() { HasText = label }).Locator(".kpi-value");

    private ILocator ResizeButton(ILocator widget) => widget.GetByRole(AriaRole.Button, new() { Name = AppStrings.Resize, Exact = true });

    private ILocator HideButton(ILocator widget) => widget.GetByRole(AriaRole.Button, new() { Name = AppStrings.Hide, Exact = true });

    [TestMethod, EverySurface]
    public async Task TheDashboard_Should_ShowItsFiguresChartsAndLists(WorkbenchSurface surface)
    {
        await OpenWorkbench("dashboard");

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AppDashboardTitle);
        await Expect(Widgets).ToHaveCountAsync(5);
        await Expect(View().GetByText(AppStrings.DashboardSampleData, new() { Exact = true })).ToBeVisibleAsync();

        // The sample data's figures, in US dollars whatever the language (See DashboardSampleData).
        foreach (var (label, value) in new[]
        {
            (AppStrings.DashboardRevenue, "$4,826,400"),
            (AppStrings.DashboardCarsSold, "86"),
            (AppStrings.DashboardTestDrives, "214"),
            (AppStrings.DashboardTestDriveToSale, "40.2%")
        })
        {
            await Expect(Figure(label)).ToHaveTextAsync(value);
        }

        await Expect(RevenueChart.GetByRole(AriaRole.Application, new() { Name = AppStrings.DashboardRevenueByMonth, Exact = true })).ToBeVisibleAsync();
        await Expect(BrandsChart.GetByRole(AriaRole.Application, new() { Name = AppStrings.DashboardSalesByBrand, Exact = true })).ToBeVisibleAsync();
        await Expect(TopModels.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(5);
        await Expect(TopModels.GetByRole(AriaRole.Listitem).First).ToContainTextAsync("Tesla Model Y");
        await Expect(RecentOrders.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(6);
        await Expect(RecentOrders.GetByText(AppStrings.DashboardOrderDelivered, new() { Exact = true }).First).ToBeVisibleAsync();
    }

    [TestMethod, EverySurface]
    public async Task ASignedOutVisitor_Should_SeeTheNotAuthorizedPage(WorkbenchSurface surface)
    {
        await OpenWorkbench("dashboard", "?auth=signedout");

        await Expect(View().GetByText(AppStrings.YouAreNotAuthorized)).ToBeVisibleAsync();
        await Expect(Widgets).ToHaveCountAsync(0);
    }

    [TestMethod, EverySurface]
    public async Task EveryDemoUser_Should_OpenTheDashboard(WorkbenchSurface surface)
    {
        foreach (var user in new[] { 1, 2 })
        {
            await OpenWorkbench("dashboard", $"?user={user}");

            await Expect(Widgets).ToHaveCountAsync(5);
            await Expect(View().GetByText(AppStrings.YouAreNotAuthorized)).ToHaveCountAsync(0);
        }
    }

    [TestMethod, EverySurface]
    public async Task EditMode_Should_OfferResizingAndHidingAndEndWithAReload(WorkbenchSurface surface)
    {
        await OpenWorkbench("dashboard");

        await Expect(ResizeButton(Kpis)).ToHaveCountAsync(0);

        await Press(EditButton);

        await Expect(EditButton).ToHaveAttributeAsync("aria-pressed", "true");

        foreach (var widget in new[] { Kpis, RevenueChart, BrandsChart, TopModels, RecentOrders })
        {
            await Expect(ResizeButton(widget)).ToBeVisibleAsync();
            await Expect(HideButton(widget)).ToBeVisibleAsync();
        }

        // As in the app, editing lasts while the page is open.
        await ReloadTheView();

        await Expect(Kpis).ToBeVisibleAsync();
        await Expect(ResizeButton(Kpis)).ToHaveCountAsync(0);
    }

    [TestMethod, EverySurface]
    public async Task AHiddenWidget_Should_GoWhenEditingEndsStayHiddenAndComeBack(WorkbenchSurface surface)
    {
        await OpenWorkbench("dashboard");

        await Press(EditButton);
        await Press(HideButton(BrandsChart));

        await Expect(HideButton(BrandsChart)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(BrandsChart.GetByRole(AriaRole.Application)).ToBeVisibleAsync();

        await Press(EditButton);

        await Expect(BrandsChart).ToHaveCountAsync(0);
        await Expect(Kpis).ToBeVisibleAsync();

        await ReloadTheViewOnceSaved(SavedLayout("BrandsWidget", 2, hidden: true));

        await Expect(BrandsChart).ToHaveCountAsync(0);

        await Press(EditButton);
        await Press(HideButton(BrandsChart));

        await Expect(HideButton(BrandsChart)).ToHaveAttributeAsync("aria-pressed", "false");

        await Press(EditButton);

        await Expect(BrandsChart.GetByRole(AriaRole.Application)).ToBeVisibleAsync();
    }

    [TestMethod, EverySurface]
    public async Task Resizing_Should_GoThroughTheSpansAndStayAfterAReload(WorkbenchSurface surface)
    {
        await OpenWorkbench("dashboard");

        await Press(EditButton);

        await Expect(Kpis).ToHaveClassAsync(new Regex(@"\bspan-6\b"));

        await Press(ResizeButton(Kpis));
        await Expect(Kpis).ToHaveClassAsync(new Regex(@"\bspan-2\b"));

        await Press(ResizeButton(Kpis));
        await Expect(Kpis).ToHaveClassAsync(new Regex(@"\bspan-3\b"));

        await Press(ResizeButton(Kpis));
        await Expect(Kpis).ToHaveClassAsync(new Regex(@"\bspan-4\b"));

        await ReloadTheViewOnceSaved(SavedLayout("KpisWidget", 4, hidden: false));

        await Expect(Kpis).ToHaveClassAsync(new Regex(@"\bspan-4\b"));

        await Press(EditButton);
        await Press(ResizeButton(Kpis));
        await Expect(Kpis).ToHaveClassAsync(new Regex(@"\bspan-6\b"));
    }

    // A wide view has the columns a span takes up, which a phone's screen is too narrow for.
    [TestMethod, OnDesktops]
    public async Task AWideWidget_Should_TakeUpTheWidthItsSpanSays(WorkbenchSurface surface)
    {
        await OpenWorkbench("dashboard", "?device=desktop-1536");

        await Press(EditButton);

        await Press(ResizeButton(Kpis));
        await Expect(Kpis).ToHaveClassAsync(new Regex(@"\bspan-2\b"));

        var narrow = (await Kpis.BoundingBoxAsync())!.Width;

        await Press(ResizeButton(Kpis));
        await Press(ResizeButton(Kpis));
        await Press(ResizeButton(Kpis));
        await Expect(Kpis).ToHaveClassAsync(new Regex(@"\bspan-6\b"));

        var wide = (await Kpis.BoundingBoxAsync())!.Width;

        Assert.IsGreaterThan(narrow * 2, wide);
    }

    [TestMethod, EverySurface]
    public async Task AWidget_Should_BeDraggedToAnotherPlaceOnlyWhileEditingAndStayThereAfterAReload(WorkbenchSurface surface)
    {
        await OpenWorkbench("dashboard");

        await Press(EditButton);

        await Expect(Widgets.First.GetByRole(AriaRole.List, new() { Name = AppStrings.DashboardKeyFigures, Exact = true })).ToBeVisibleAsync();
        await Expect(RevenueChart.GetByRole(AriaRole.Application)).ToBeVisibleAsync();

        await Drag(RevenueChart.GetByRole(AriaRole.Heading), Kpis);

        await Expect(Widgets.First).ToContainTextAsync(AppStrings.DashboardRevenueByMonth);
        await Expect(Widgets.Nth(1).GetByRole(AriaRole.List, new() { Name = AppStrings.DashboardKeyFigures, Exact = true })).ToBeVisibleAsync();

        await ReloadTheViewOnceSaved("\"dashboard-widgets\":\"RevenueWidget");

        await Expect(Widgets.First).ToContainTextAsync(AppStrings.DashboardRevenueByMonth);
    }

    [TestMethod, EverySurface]
    public async Task AWidget_Should_StayInPlaceWhenNotEditing(WorkbenchSurface surface)
    {
        await OpenWorkbench("dashboard");

        await Expect(RevenueChart.GetByRole(AriaRole.Application)).ToBeVisibleAsync();

        await Drag(RevenueChart.GetByRole(AriaRole.Heading), Kpis);

        await Expect(Widgets.First.GetByRole(AriaRole.List, new() { Name = AppStrings.DashboardKeyFigures, Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>Drags with the mouse, or a finger held long enough for a drag on a phone.</summary>
    private async Task Drag(ILocator from, ILocator to)
    {
        if (IsPhone is false)
        {
            // Moved in steps, as a hand moves: the list starts the drag on the first move and finds the drop on the ones
            // after it, which a single jump to the target never gives it.
            await from.ScrollIntoViewIfNeededAsync();

            var source = (await from.BoundingBoxAsync())!;
            var target = (await to.BoundingBoxAsync())!;

            await Page.Mouse.MoveAsync(source.X + source.Width / 2, source.Y + source.Height / 2);
            await Page.Mouse.DownAsync();
            await Page.Mouse.MoveAsync(target.X + target.Width / 4, target.Y + target.Height / 2, new() { Steps = 12 });
            await Page.Mouse.UpAsync();
            return;
        }

        await from.ScrollIntoViewIfNeededAsync();

        var start = (await from.BoundingBoxAsync())!;
        var end = (await to.BoundingBoxAsync())!;

        await SwipeWithAFinger((start.X + start.Width / 2, start.Y + start.Height / 2), (end.X + end.Width / 2, Math.Max(end.Y + end.Height / 4, 1)), holdMilliseconds: 300);
    }
}
//#endif
