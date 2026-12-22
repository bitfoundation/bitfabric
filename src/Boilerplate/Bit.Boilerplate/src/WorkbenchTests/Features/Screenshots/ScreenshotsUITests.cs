using System.IO.Compression;
using System.Text;
using Boilerplate.WorkbenchTests.Features.Review;
using Boilerplate.WorkbenchTests.Features.Showcases;
using Microsoft.AspNetCore.WebUtilities;

namespace Boilerplate.WorkbenchTests.Features.Screenshots;

/// <summary>The shell's screenshot buttons, the review sheet and the home page's thumbnails, used the way a reviewer uses them.</summary>
[TestClass, TestCategory("UITest"), DoNotParallelize]
public class ScreenshotsUITests : ReviewPageTest
{
    private ILocator Add(string paneId = "1") => View(paneId).GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsAdd, Exact = true });

    private async Task<(byte[] Content, IDownload Download)> Download(Func<Task> press)
    {
        var download = await Page.RunAndWaitForDownloadAsync(press, new() { Timeout = 120_000 });

        await using var stream = await download.CreateReadStreamAsync();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);

        return (memory.ToArray(), download);
    }

    /// <summary>The view's screenshot button: in its header on a desktop, in the Tools panel's header on a phone.</summary>
    private async Task PressScreenshot()
    {
        if (IsPhone)
        {
            await OpenTools();
            await Press(Page.Locator(".tools-header").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ScreenshotThisView }));
        }
        else
        {
            await Press(Page.Locator(".pane-header").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ScreenshotThisView }));
        }
    }

    private async Task PressInTheMenu(string item)
    {
        await Press(Button(WorkbenchStrings.Screenshot));
        await Press(Page.GetByText(item, new() { Exact = true }));
    }

    private static string? QueryOf(string url, string key) => WorkbenchUrls.ReadQuery(new Uri(new("http://localhost/"), url).ToString(), key);

    /// <summary>Opens the address a snapshot id restores and says whether the buildings page came back with its editor open.</summary>
    private async Task ExpectTheSnapshotToShowTheEditor(string query, bool isOpen)
    {
        await OpenPreview("buildings", query);

        if (isOpen)
        {
            await Expect(Page.GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToBeVisibleAsync();
        }
        else
        {
            await Expect(Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.BuildingsAdd, Exact = true })).ToBeVisibleAsync();
            await Expect(Page.GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToHaveCountAsync(0);
        }
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task AViewsScreenshot_Should_BeAPngAtTheDevicesPixelSizeNamedAfterItsThemeLanguageAndDataState(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme", "?device=iphone-se&theme=dark&culture=fa-IR&data=empty");

        var (png, download) = await Download(PressScreenshot);
        var info = PngInfo.Read(png);

        Assert.AreEqual((750, 1334), (info.Width, info.Height));
        Assert.IsFalse(info.HasAlpha);

        foreach (var part in new[] { "fa-ir", "dark", "empty" })
        {
            Assert.Contains(part, download.SuggestedFilename);
        }
    }

    [TestMethod]
    public async Task AScreenshot_Should_ShowWhatWasDoneOnThePage()
    {
        await OpenWorkbench("buildings", "?device=iphone-se");

        await Press(Add());
        await Expect(View().GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToBeVisibleAsync();

        var (_, download) = await Download(PressScreenshot);
        var snapshot = QueryOf(download.Url, WorkbenchUrls.SnapshotQueryKey);

        Assert.IsNotNull(snapshot);

        await ExpectTheSnapshotToShowTheEditor($"?device=iphone-se&{WorkbenchUrls.SnapshotQueryKey}={snapshot}", isOpen: true);
    }

    [TestMethod]
    public async Task AStoreScreenshot_Should_ShowItsBackdropAndCaptionInTheViewAndTheFile()
    {
        var caption = $"Made for you {Guid.NewGuid():N}"[..24];

        await OpenWorkbench("theme", "?device=store-play-phone");

        await OpenTools();
        await Press(Tools.GetByRole(AriaRole.Switch, new() { Name = WorkbenchStrings.Backdrop }));
        await Press(Tools.GetByRole(AriaRole.Radio, new() { Name = WorkbenchStrings.BackdropOcean, Exact = true }));

        var field = Tools.GetByLabel(WorkbenchStrings.Caption);

        await field.FillAsync(caption);
        await field.BlurAsync();
        await CloseTools();

        await Expect(Page).ToHaveURLAsync(new Regex("backdrop=ocean"));
        await WaitForViews();
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = caption, Exact = true })).ToBeVisibleAsync();
        await Expect(View().Locator("iframe.screen-frame")).ToBeVisibleAsync();

        var (ocean, download) = await Download(PressScreenshot);
        var info = PngInfo.Read(ocean);

        Assert.AreEqual((1080, 1920), (info.Width, info.Height));
        Assert.IsFalse(info.HasAlpha);
        Assert.AreEqual(caption, QueryOf(download.Url, "caption"));

        await OpenTools();
        await Press(Tools.GetByRole(AriaRole.Radio, new() { Name = WorkbenchStrings.BackdropSunset, Exact = true }));
        await CloseTools();

        await Expect(Page).ToHaveURLAsync(new Regex("backdrop=sunset"));
        await WaitForViews();

        var (sunset, _) = await Download(PressScreenshot);

        Assert.AreNotEqual(Convert.ToHexString(ocean), Convert.ToHexString(sunset));
    }

    [TestMethod]
    public async Task TheMenusThisView_Should_DownloadTheSelectedViewAndEachViewsHeaderThatView()
    {
        await OpenWorkbench("theme", $"?panes={WorkbenchUrls.EncodePanes([new() { Device = "iphone-se" }, new() { Device = "iphone-se", Theme = WorkbenchThemeMode.Dark }])}");

        var light = Page.Locator(".pane").Nth(0);
        var dark = Page.Locator(".pane").Nth(1);

        await Press(dark.Locator(".pane-header .pane-device"));
        await Expect(dark).ToHaveAttributeAsync("aria-current", "true");

        var (_, fromTheMenu) = await Download(() => PressInTheMenu(WorkbenchStrings.ScreenshotThisView));

        Assert.Contains("dark", fromTheMenu.SuggestedFilename);

        await Press(light.Locator(".pane-header .pane-device"));
        await Expect(light).ToHaveAttributeAsync("aria-current", "true");

        var (_, fromItsHeader) = await Download(() => Press(dark.Locator(".pane-header").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ScreenshotThisView })));

        Assert.Contains("dark", fromItsHeader.SuggestedFilename);
    }

    [TestMethod]
    public async Task ScreenshotsOfAllViews_Should_ComeAsOneArchiveWithEachViewsState()
    {
        await OpenWorkbench("buildings", $"?panes={WorkbenchUrls.EncodePanes([new() { Device = "iphone-se" }, new() { Device = "iphone-se", Theme = WorkbenchThemeMode.Dark }])}");

        var panes = await Page.Locator("iframe[data-pane-id]").EvaluateAllAsync<string[]>("frames => frames.map(f => f.dataset.paneId)");

        await Press(Add(panes[1]));
        await Expect(View(panes[1]).GetByText(WorkbenchStrings.BuildingsAddTitle, new() { Exact = true })).ToBeVisibleAsync();

        var (zip, download) = await Download(() => PressInTheMenu(WorkbenchStrings.ScreenshotAllViews));

        using var archive = new ZipArchive(new MemoryStream(zip));

        Assert.HasCount(2, archive.Entries);

        foreach (var entry in archive.Entries)
        {
            await using var stream = await entry.OpenAsync();
            using var png = new MemoryStream();
            await stream.CopyToAsync(png);

            Assert.AreEqual(750, PngInfo.Read(png.ToArray()).Width);
        }

        var shots = WorkbenchUrls.DecodeShots(QueryOf(download.Url, "shots"));

        Assert.HasCount(2, shots);

        var first = QueryHelpers.ParseQuery(shots[0].Query)[WorkbenchUrls.SnapshotQueryKey].ToString();
        var second = QueryHelpers.ParseQuery(shots[1].Query)[WorkbenchUrls.SnapshotQueryKey].ToString();

        await ExpectTheSnapshotToShowTheEditor($"?device=iphone-se&{WorkbenchUrls.SnapshotQueryKey}={second}", isOpen: true);
        await ExpectTheSnapshotToShowTheEditor($"?device=iphone-se&{WorkbenchUrls.SnapshotQueryKey}={first}", isOpen: false);
    }

    [TestMethod]
    public async Task TheReviewSheet_Should_HoldEveryViewAndTheCommentsOrSayThereAreNoneAsHtmlOrAPdf()
    {
        await ClearComments("theme");

        await OpenWorkbench("theme", "?device=iphone-se");

        var (withoutComments, _) = await Download(() => PressInTheMenu(WorkbenchStrings.ReviewSheetHtml));

        Assert.Contains(WorkbenchStrings.ReviewSheetNoComments, Encoding.UTF8.GetString(withoutComments));

        var comment = $"Bigger please <{Guid.NewGuid():N}>";

        await using (var reviewer = await WorkbenchTestReviewer.Open(Server))
        {
            await reviewer.Comment(Server, "theme", comment);
        }

        await OpenWorkbench("theme", $"?panes={WorkbenchUrls.EncodePanes([new() { Device = "iphone-se" }, new() { Device = "iphone-se", Theme = WorkbenchThemeMode.Dark }])}");

        var (html, _) = await Download(() => PressInTheMenu(WorkbenchStrings.ReviewSheetHtml));
        var sheet = Encoding.UTF8.GetString(html);

        Assert.AreEqual(2, Regex.Count(sheet, "<img [^>]*src=\"data:image/png;base64,"));
        Assert.Contains(WorkbenchStrings.ThemeDark, sheet);
        Assert.Contains(System.Text.Encodings.Web.HtmlEncoder.Default.Encode(comment), sheet);
        Assert.DoesNotContain(WorkbenchStrings.ReviewSheetNoComments, sheet);

        var (pdf, _) = await Download(() => PressInTheMenu(WorkbenchStrings.ReviewSheetPdf));

        Assert.AreEqual("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
    }

    [TestMethod]
    public async Task TheHomePage_Should_ShowALaptopAPhoneAndEachPagesThumbnailInTheShellsTheme()
    {
        await Page.GotoAsync(Server.Address.ToString());
        await WaitUntilInteractive();

        var laptop = Page.Locator(".laptop-holder img.light-only");
        var phone = Page.Locator(".phone-holder img.light-only");

        await Expect(laptop).ToBeVisibleAsync();
        await Expect(phone).ToBeVisibleAsync();
        await WorkbenchTestReviewer.WaitFor(() => laptop.EvaluateAsync<int>("image => image.naturalWidth"), width => width > 0, TimeSpan.FromMinutes(1));
        await WorkbenchTestReviewer.WaitFor(() => phone.EvaluateAsync<int>("image => image.naturalWidth"), width => width > 0, TimeSpan.FromMinutes(1));

        var card = Page.Locator("a.page-card").First;

        await card.ScrollIntoViewIfNeededAsync();

        var light = card.Locator(".thumbnail img.light-only");
        var dark = card.Locator(".thumbnail img.dark-only");

        await Expect(light).ToBeVisibleAsync();
        await Expect(dark).ToBeHiddenAsync();
        await WorkbenchTestReviewer.WaitFor(() => light.EvaluateAsync<int>("image => image.naturalWidth"), width => width > 0, TimeSpan.FromMinutes(1));

        await Press(Button(WorkbenchStrings.ToggleWorkbenchTheme));

        await Expect(dark).ToBeVisibleAsync();
        await Expect(light).ToBeHiddenAsync();
        await card.ScrollIntoViewIfNeededAsync();
        await WorkbenchTestReviewer.WaitFor(() => dark.EvaluateAsync<int>("image => image.naturalWidth"), width => width > 0, TimeSpan.FromMinutes(1));
    }

}
