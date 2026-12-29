using Bunit;

namespace Bit.Fabric.WorkbenchTests.Features.Shell;

/// <summary>The page list and the View tab, rendered in memory.</summary>
[TestClass, TestCategory("UnitTest")]
public class ShellComponentsTests
{
    private static string[] PageLinks(IRenderedComponent<PageNavigator> cut) =>
        [.. cut.FindAll("a.item").Select(a => a.GetAttribute("href")!).Where(href => href.StartsWith("/pages/", StringComparison.Ordinal))];

    [TestMethod]
    public async Task ThePageList_Should_ListEveryPageAndKeepTheViewsInItsLinks()
    {
        await using var ctx = WorkbenchBunit.Create();

        var store = ctx.Services.GetRequiredService<WorkbenchStore>();
        store.ChangeScenario(new WorkbenchScenario { Theme = WorkbenchThemeMode.Dark, Variant = "cards" }.WithSwitch("density", "compact"));

        var cut = ctx.Render<PageNavigator>(p => p.Add(x => x.CurrentKey, "theme").Add(x => x.Query, store.QueryString));

        // A long group shows its first few pages until it is opened.
        while (cut.FindAll(".show-all[aria-expanded='false']") is { Count: > 0 } folded)
        {
            folded[0].Click();
        }

        var links = PageLinks(cut);

        Assert.HasCount(WorkbenchPageCatalog.Pages.Count, links);
        Assert.Contains("/pages/theme?theme=dark&variant=cards&sw-density=compact", links, "The current page keeps its design option and switches.");
        Assert.Contains("/pages/assistant?theme=dark", links, "Another page gets the same views without them.");
        Assert.AreEqual("page", cut.Find("a.item.active").GetAttribute("aria-current"));
    }

    [TestMethod]
    [DataRow("BitAiChat", "assistant")]
    [DataRow("TIMELINE", "background-jobs")]
    [DataRow("Theme and", "theme")]
    public async Task SearchingThePageList_Should_MatchTitlesDescriptionsAndComponents(string search, string expected)
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = ctx.Render<PageNavigator>(p => p.Add(x => x.CurrentKey, "theme"));

        cut.Find($"input[aria-label='{WorkbenchStrings.SearchPages}']").Input(search);

        cut.WaitForAssertion(() =>
        {
            var links = PageLinks(cut);

            Assert.Contains(link => link.StartsWith($"/pages/{expected}", StringComparison.Ordinal), links);
            Assert.IsLessThan(WorkbenchPageCatalog.Pages.Count, links.Length);
        });
    }

    [TestMethod]
    public async Task TheViewTab_Should_SendEveryChangeAsANewScenario()
    {
        await using var ctx = WorkbenchBunit.Create();

        WorkbenchScenario? changed = null;
        var cut = ctx.Render<ScenarioInspector>(p => p
            .Add(x => x.Page, WorkbenchPageCatalog.Find("theme"))
            .Add(x => x.Value, new WorkbenchScenario())
            .Add(x => x.ValueChanged, (WorkbenchScenario scenario) => changed = scenario));

        ButtonNamed(cut, WorkbenchStrings.DataEmpty).Click();
        Assert.AreEqual(WorkbenchDataState.Empty, changed!.Data);

        ButtonNamed(cut, WorkbenchStrings.ThemeDark).Click();
        Assert.AreEqual(WorkbenchThemeMode.Dark, changed!.Theme);

        ButtonNamed(cut, WorkbenchStrings.SignedOut).Click();
        Assert.AreEqual(WorkbenchAuthState.SignedOut, changed!.Auth);

        ButtonNamed(cut, WorkbenchStrings.Landscape).Click();
        Assert.IsTrue(changed!.Rotated);

        ButtonNamed(cut, "130%").Click();
        Assert.AreEqual(130, changed!.TextScale);

        ButtonNamed(cut, WorkbenchStrings.ThemeDensityCompact).Click();
        Assert.AreEqual("compact", changed!.GetSwitch("density"));
    }

    [TestMethod]
    public async Task AStoreSize_Should_ShowThatStoresRules()
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = ctx.Render<ScenarioInspector>(p => p.Add(x => x.Value, new WorkbenchScenario { Device = "store-apple-iphone-69" }));

        Assert.Contains(WorkbenchStrings.StoreRuleAppStore, cut.Markup);

        cut.Render(p => p.Add(x => x.Value, new WorkbenchScenario { Device = "store-play-phone" }));

        Assert.Contains(WorkbenchStrings.StoreRuleGooglePlay, cut.Markup);

        cut.Render(p => p.Add(x => x.Value, new WorkbenchScenario { Device = "store-microsoft" }));

        Assert.Contains(WorkbenchStrings.StoreRuleMicrosoftStore, cut.Markup);
    }

    [TestMethod]
    public async Task TheNotificationSwitch_Should_FollowTheSavedStateOnceItIsBack()
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = ctx.Render<NotifyToggle>();

        Assert.AreEqual("false", cut.Find("[role='switch']").GetAttribute("aria-checked"));

        ctx.Services.GetRequiredService<WorkbenchStore>().SetReplyNotifications(true);

        cut.WaitForAssertion(() => Assert.AreEqual("true", cut.Find("[role='switch']").GetAttribute("aria-checked")));
    }

    private static AngleSharp.Dom.IElement ButtonNamed<T>(IRenderedComponent<T> cut, string text) where T : IComponent
    {
        return cut.FindAll("button").Single(b => b.TextContent.Trim() == text);
    }
}
