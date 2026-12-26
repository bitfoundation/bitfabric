using Microsoft.Playwright.TestAdapter;

namespace Boilerplate.WorkbenchTests.Infrastructure;

/// <summary>
/// A browser test against a shared Workbench, in a fresh browser context with nothing saved. Only the Workbench
/// answers it, so a map tile or anything else from the internet can't make a test slow or flaky. A test with
/// <see cref="SurfacesAttribute"/> runs once per surface, and any other on a desktop with an agent.
/// </summary>
public class WorkbenchPageTest : PageTest
{
    private static readonly TimeSpan defaultTimeout = TimeSpan.FromSeconds(30);

    protected WorkbenchTestServer Server { get; private set; } = default!;

    private readonly ConcurrentQueue<string> failedRequests = new();

    /// <summary>The surface this run of the test is on.</summary>
    protected WorkbenchSurface Surface => TestContext.TestData?.OfType<WorkbenchSurface>().Select(surface => (WorkbenchSurface?)surface).FirstOrDefault() ?? WorkbenchSurface.DesktopWithAgent;

    protected bool IsPhone => Surface is WorkbenchSurface.PhoneWithAgent or WorkbenchSurface.PhoneWithoutAgent;

    /// <summary>In dev mode, the Workbench lets an agent connect and lets things change; a copy without one shows a notice and is read-only.</summary>
    protected bool HasAgent => Surface is WorkbenchSurface.DesktopWithAgent or WorkbenchSurface.PhoneWithAgent;

    /// <summary>The Workbench these tests run against.</summary>
    protected virtual Task<WorkbenchTestServer> ServerToTest => HasAgent ? WorkbenchTestsInitializer.SharedServer : WorkbenchTestsInitializer.ReadOnlyServer;

    [TestInitialize]
    public async Task WorkbenchPageSetup()
    {
        Server = await ServerToTest;

        Context.SetDefaultTimeout((float)defaultTimeout.TotalMilliseconds);
        Assertions.SetDefaultExpectTimeout((float)defaultTimeout.TotalMilliseconds);

        await Context.RouteAsync(url => new Uri(url).IsLoopback is false, route => route.AbortAsync());

        if (IsPhone)
        {
            // A Pixel 7's eight cores and 8 GB rather than the machine's: on a CI runner's four cores, Glass takes it for a
            // low-end Android and draws its glass without blur (glass.ts).
            await Context.AddInitScriptAsync("for (const [name, value] of [['hardwareConcurrency', 8], ['deviceMemory', 8]]) Object.defineProperty(Navigator.prototype, name, { get: () => value });");
        }

        Context.RequestFailed += (_, request) =>
        {
            if (new Uri(request.Url).IsLoopback)
                failedRequests.Enqueue($"{request.Method} {request.Url} {request.Failure}");
        };
        Context.Response += (_, response) =>
        {
            if (response.Status >= 400)
                failedRequests.Enqueue($"{response.Request.Method} {response.Url} {response.Status}");
        };
    }

    /// <summary>
    /// Keeps a screenshot of the page a test failed on, its views included, in TestResults/Screenshots, which CI uploads with the
    /// trx report: an assertion that waited out its timeout says only what it didn't find, not what the page showed instead. Next
    /// to it go the Workbench's requests that failed or were answered with an error, which a page that drew wrong often owes to.
    /// </summary>
    [TestCleanup]
    public async Task KeepAScreenshotOfAFailure()
    {
        if (TestContext.CurrentTestOutcome is not UnitTestOutcome.Failed)
            return;

        // The display name, which tells the surfaces of one test apart, without what a file name can't hold.
        char[] notAllowed = ['(', ')', '"', '<', '>', '|', '*', '?', ',', '\r', '\n', .. Path.GetInvalidFileNameChars()];
        var name = new string((TestContext.TestDisplayName ?? TestContext.TestName!).Select(ch => notAllowed.Contains(ch) ? '_' : ch).ToArray());
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "TestResults", "Screenshots", $"{TestContext.FullyQualifiedTestClassName}.{name}.png"));

        if (failedRequests.IsEmpty is false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllLinesAsync(Path.ChangeExtension(path, ".requests.txt"), failedRequests);
            TestContext.WriteLine($"Requests that failed:{Environment.NewLine}{string.Join(Environment.NewLine, failedRequests)}");
        }

        try
        {
            await Page.ScreenshotAsync(new() { Path = path, FullPage = true });
        }
        catch (PlaywrightException)
        {
            // A page that is gone has nothing to show, and the test has failed already for its own reason.
        }
    }

    public override BrowserNewContextOptions ContextOptions()
    {
        var options = base.ContextOptions();

        options.Locale = "en-US";

        if (IsPhone)
        {
            var phone = Playwright.Devices["Pixel 7"];

            options.ViewportSize = phone.ViewportSize;
            options.DeviceScaleFactor = phone.DeviceScaleFactor;
            options.UserAgent = phone.UserAgent;
            options.IsMobile = phone.IsMobile;
            options.HasTouch = phone.HasTouch;
        }
        else
        {
            options.ViewportSize = new() { Width = 1600, Height = 1000 };
        }

        return options;
    }

    /// <summary>Headless runs use chromium-headless-shell, which is all these tests need and starts faster.</summary>
    public override async Task<BrowserTypeLaunchOptions?> LaunchOptionsAsync()
    {
        var options = new BrowserTypeLaunchOptions(PlaywrightSettingsProvider.LaunchOptions);

        var isHeadedRun = options.Headless is false
            || Environment.GetEnvironmentVariable("HEADED") is "1"
            || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PWDEBUG")) is false;

        if (isHeadedRun is false && PlaywrightSettingsProvider.BrowserName is Microsoft.Playwright.BrowserType.Chromium)
        {
            options.Channel = "chromium-headless-shell";
        }

        return options;
    }

    /// <summary>Opens a page in the shell and waits until every view on the canvas has settled.</summary>
    protected async Task OpenWorkbench(string pageKey, string query = "")
    {
        await Page.GotoAsync(new Uri(Server.Address, $"pages/{pageKey}{query}").ToString());

        await WaitForViews();
    }

    /// <summary>Waits until the canvas shows its views and none of them is still loading.</summary>
    protected async Task WaitForViews()
    {
        await Expect(Page.Locator(".pane-stage.ready").First).ToBeVisibleAsync();
        await Expect(Page.Locator(".pane-stage:not(.ready)")).ToHaveCountAsync(0);
    }

    /// <summary>Waits until the view has reloaded with this in its address and come alive, as a read or a press before then reaches the document it leaves.</summary>
    protected Task WaitForTheViewToReloadWith(string query) => WaitForTheViewToReload(url => url.Contains(query, StringComparison.Ordinal));

    /// <summary>The same for what the reload takes out of the view's address.</summary>
    protected Task WaitForTheViewToReloadWithout(string query) => WaitForTheViewToReload(url => url.Contains(query, StringComparison.Ordinal) is false);

    protected async Task WaitForTheViewToReload(Func<string, bool> isTheNewAddress)
    {
        await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(Page.Frames.Any(frame => frame.Url.Contains("/preview/", StringComparison.Ordinal) && isTheNewAddress(frame.Url))), isThere => isThere);
        await WaitForViews();
    }

    /// <summary>Opens a page alone, the way each view loads it, and waits until it reports it has settled.</summary>
    protected async Task OpenPreview(string pageKey, string query = "")
    {
        await Page.GotoAsync(new Uri(Server.Address, $"preview/{pageKey}{query}").ToString());

        await Page.WaitForFunctionAsync("() => window.__workbenchReady === true");
    }

    /// <summary>The iframe of the view with this id on the shell.</summary>
    protected IFrameLocator View(string paneId = "1") => Page.FrameLocator($"iframe[data-pane-id='{paneId}']");

    /// <summary>A button of the shell by its exact name.</summary>
    protected ILocator Button(string name) => Page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    /// <summary>Uses a control the way this surface does: a finger on a phone, the mouse on a desktop, once it has come to rest.</summary>
    protected async Task Press(ILocator target)
    {
        await WaitUntilAtRest(target);
        await (IsPhone ? target.TapAsync() : target.ClickAsync());
    }

    /// <summary>
    /// Waits until the element shows and no animation or transition moves it or what it sits in, like a list or a panel that slides
    /// in. Playwright presses an element once its box has stayed put for two frames, which a slide that has yet to start passes on a
    /// busy machine, and it doesn't check where a press lands in a transformed iframe, which a view on a desktop's canvas is. Pressed
    /// where its slide starts, outside the view, the press reaches the shell and nothing in the view happens.
    /// </summary>
    protected static async Task WaitUntilAtRest(ILocator element)
    {
        // A panel's slide starts as it shows, so one that hasn't opened yet has no slide to wait for.
        await element.WaitForAsync(new() { State = WaitForSelectorState.Visible });

        await element.EvaluateAsync("""
            async element => {
                const moving = [];
                for (let current = element; current; current = current.parentElement) {
                    moving.push(...current.getAnimations().filter(animation => animation.playState === 'running' && animation.effect?.getComputedTiming().endTime !== Infinity));
                }
                // A slide takes a fraction of a second, so an animation that runs on doesn't hold the press for ever.
                await Promise.race([Promise.all(moving.map(animation => animation.finished.catch(() => { }))), new Promise(resolve => setTimeout(resolve, 5000))]);
            }
            """);
    }

    /// <summary>
    /// Where the shell keeps the selected view's settings, its comments and its checks: a desktop's side column, or a phone's Tools
    /// panel, in which they follow each other instead of being tabs.
    /// </summary>
    protected ILocator Tools => Page.Locator(IsPhone ? ".bit-pnl.tools-panel:not([data-bit-callout-link])" : "#wb-inspector");

    /// <summary>Brings the tools into sight, which a desktop has in sight already.</summary>
    protected async Task OpenTools()
    {
        if (IsPhone)
        {
            await Page.Locator(".tools-button").TapAsync();
            await Expect(Page.Locator(".tools-header")).ToBeVisibleAsync();
            await Expect(Tools).Not.ToHaveAttributeAsync("inert", string.Empty);
        }
    }

    /// <summary>Gets the tools out of the way of the view, which a desktop doesn't need.</summary>
    protected async Task CloseTools()
    {
        if (IsPhone)
        {
            await Page.Locator(".tools-header").GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.Close, Exact = true }).TapAsync();
            await Expect(Tools).ToHaveAttributeAsync("inert", string.Empty);
        }
    }

    /// <summary>Opens a tab of a desktop's side column, which a phone shows all at once.</summary>
    protected async Task OpenTab(string column)
    {
        if (IsPhone)
        {
            await OpenTools();
        }
        else
        {
            await Page.Locator($"#wb-tab-{column}").ClickAsync();
            await Expect(Page.Locator($"#wb-tab-{column}")).ToHaveAttributeAsync("aria-selected", "true");
        }
    }

    /// <summary>Waits until a page the server drew first has come alive, as a press before that goes nowhere.</summary>
    protected Task WaitUntilInteractive() => Page.WaitForFunctionAsync("() => [...document.querySelectorAll('button')].some(button => [...button.attributes].some(attribute => attribute.name.startsWith('_bl_')))");

    /// <summary>Waits until the browser has saved a store's state with this in it, which comes a moment after the change, as a reload before that loses it.</summary>
    protected Task WaitUntilSaved(string text) => WorkbenchTestReviewer.WaitFor(() => Page.EvaluateAsync<string>("""
        () => new Promise(resolve => {
            const open = indexedDB.open('bit-workbench');
            open.onerror = () => resolve('');
            // Looking before the app has made the database doesn't make an empty one in its place.
            open.onupgradeneeded = () => open.transaction.abort();
            open.onsuccess = () => {
                const database = open.result;
                const done = value => {
                    database.close();
                    resolve(value);
                };
                if (database.objectStoreNames.contains('state') === false) return done('');
                const all = database.transaction('state').objectStore('state').getAll();
                all.onerror = () => done('');
                all.onsuccess = () => done(JSON.stringify(all.result));
            };
        })
        """), saved => saved.Contains(text, StringComparison.OrdinalIgnoreCase));

    /// <summary>The same text in another language.</summary>
    protected static string InCulture(string culture, string key) => InCulture<WorkbenchStrings>(culture, key);

    protected static string InCulture<TStrings>(string culture, string key) => new System.Resources.ResourceManager(typeof(TStrings)).GetString(key, CultureInfo.GetCultureInfo(culture))!;
}
