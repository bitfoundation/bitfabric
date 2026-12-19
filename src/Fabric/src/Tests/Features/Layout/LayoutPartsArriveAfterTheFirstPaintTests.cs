namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// On WebAssembly the layout's parts that show nothing yet - the snack bar, the file save anchor and, below 960px, the top
/// bar's sections, hidden there until the menu button opens them in the sheet - render right after the page is first
/// painted, so a slow phone paints the page sooner (See MainLayout.partsDeferred and AppTopBar.sectionsDeferred). Each of
/// them still arrives, and the sheet still opens.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class LayoutPartsArriveAfterTheFirstPaintTests : AppPageTest
{
    /// <summary>Which of the parts the document holds once the browser task that first puts the layout in it ends.</summary>
    private const string recordTheFirstPaint = """
        new MutationObserver((_, observer) => {
            if (document.querySelector('.top-bar') === null) return;
            observer.disconnect();
            window.firstPaint = {
                snackBar: document.querySelector('.snackbar') !== null,
                fileSaveAnchor: document.querySelector('a[hidden][tabindex="-1"]') !== null,
                sections: document.querySelector('.top-bar nav.sections') !== null
            };
        }).observe(document, { childList: true, subtree: true });
        """;

    [TestMethod]
    public async Task OnAPhone_TheLayoutsIdleParts_Should_ArriveRightAfterThePageIsFirstPainted()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly);
            configuration["WebAppRender:PrerenderEnabled"] = "false";
        }).Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(390, 844);
        await Page.AddInitScriptAsync(recordTheFirstPaint);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());
        await Page.WaitForBlazorInteractive();
        await Page.WaitForFunctionAsync("() => window.firstPaint !== undefined");

        var firstPaint = await Page.EvaluateAsync<Dictionary<string, bool>>("() => window.firstPaint");
        Assert.IsFalse(firstPaint["snackBar"], "The snack bar rendered with the page's first paint.");
        Assert.IsFalse(firstPaint["fileSaveAnchor"], "The file save anchor rendered with the page's first paint.");
        Assert.IsFalse(firstPaint["sections"], "The hidden sections rendered with the page's first paint.");

        await Expect(Page.Locator(".snackbar")).ToBeAttachedAsync();
        await Expect(Page.Locator("a[hidden][tabindex='-1']")).ToBeAttachedAsync();
        await Expect(AppShellPage.MainMenu(Page)).ToBeAttachedAsync();

        await AppShellPage.OpenSheet(Page);
        await Expect(AppShellPage.SheetCard(Page, AppStrings.AppMenuCompany)).ToBeVisibleAsync();
    }
}
