//+:cnd:noEmit
using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The Users and User groups pages in a view: what a link opens, and how they read with large text and on a narrow screen.</summary>
[TestClass, TestCategory("UITest")]
public class ManagementPagesUITests : AppViewPageTest
{
    private const string Sofia = "Sofia";

    private ILocator Rows => Page.GetByRole(AriaRole.Option);

    /// <summary>The page alone at a phone's width, without the canvas around it.</summary>
    private async Task OpenOnAPhone(string pageKey, string query)
    {
        await Page.SetViewportSizeAsync(390, 844);
        await Page.GotoAsync(new Uri(Server.Address, $"preview/{pageKey}{query}").ToString());
        await Expect(Rows.First).ToBeVisibleAsync();
    }

    [TestMethod]
    [DataRow("users", "?sw-person=disabled&sw-tab=sessions", Sofia, nameof(AppStrings.SessionsTitle))]
    [DataRow("roles", "?sw-group=support&sw-tab=features", WorkbenchDemoUsers.SupportRole, nameof(AppStrings.Features))]
    public async Task ALink_Should_OpenThePickedRowOnThePickedTab(string pageKey, string query, string name, string tab)
    {
        await OpenWorkbench(pageKey, query);

        await Expect(View().Locator(".details-persona")).ToContainTextAsync(name);
        await Expect(View().GetByRole(AriaRole.Tab, new() { Selected = true })).ToContainTextAsync(AppStrings.ResourceManager.GetString(tab, CultureInfo.InvariantCulture)!);
    }

    [TestMethod]
    [DataRow("users")]
    [DataRow("roles")]
    public async Task ARowOfLargeText_Should_HoldAllOfItAndTheName(string pageKey)
    {
        await OpenOnAPhone(pageKey, "?text=200");

        var cut = await Rows.EvaluateAllAsync<string[]>("""
            rows => rows.map(row => ({ row, name: row.querySelector('.name-text') }))
                        .filter(({ row, name }) => row.scrollHeight > row.clientHeight + 1 || (name.scrollWidth > name.clientWidth && name.clientWidth < 128))
                        .map(({ row, name }) => `${row.innerText.replaceAll('\n', ' ')}: ${row.scrollHeight} in ${row.clientHeight}, the name ${name.scrollWidth} in ${name.clientWidth}`)
            """);

        Assert.IsEmpty(cut, string.Join(Environment.NewLine, cut));

        // The rows are one column: a tag beside or under a name moves none of them.
        var starts = await Rows.EvaluateAllAsync<double[]>("rows => rows.map(row => Math.round(row.querySelector('.list-persona').firstElementChild.getBoundingClientRect().left))");
        Assert.HasCount(1, starts.Distinct(), string.Join(", ", starts));
    }

    [TestMethod]
    public async Task AButtonOnASecondLine_Should_StartWhereThePageDoes()
    {
        await OpenOnAPhone("users", "");

        await Rows.Filter(new() { HasText = Sofia }).ClickAsync();

        var delete = await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Delete, Exact = true }).BoundingBoxAsync();
        var refresh = await Page.Locator(".details-actions button").First.BoundingBoxAsync();
        var tabs = await Page.Locator(".details-tabs").BoundingBoxAsync();

        Assert.IsGreaterThan(refresh!.Y, delete!.Y, "The button is on the first line, which this test isn't about.");
        Assert.IsGreaterThanOrEqualTo(tabs!.X, delete.X);
    }

    [TestMethod]
    public async Task EachAddButton_Should_KeepItsWidthBesideALongName()
    {
        await OpenOnAPhone("roles", "");

        await Rows.Filter(new() { HasText = WorkbenchDemoUsers.SupportRole }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.AddMembers, Exact = true }).ClickAsync();

        var buttons = Page.GetByRole(AriaRole.Dialog).Locator(".member-row button");
        await Expect(buttons.First).ToBeVisibleAsync();
        var widths = await buttons.EvaluateAllAsync<double[]>("buttons => buttons.map(button => Math.round(button.getBoundingClientRect().width))");

        Assert.HasCount(1, widths.Distinct(), string.Join(", ", widths));
    }
}
