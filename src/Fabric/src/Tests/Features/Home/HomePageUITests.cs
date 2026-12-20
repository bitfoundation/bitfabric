using Bit.Fabric.LandingPage.Client.Infrastructure;
namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// bitfabric.co's way in, as a visitor goes through it: the home page and a feature's film, then "Get started" to the new
/// project page, its answers and the one line they make, kept in the page's address so a reload or a shared link opens it
/// the same way (bitfabric-internal/specs/home-page.md, bitfabric-internal/specs/getting-started.md).
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class HomePageUITests : AppPageTest
{
    [TestMethod]
    public async Task AVisitor_Should_WatchAFeaturesFilm_ThenGetTheLineThatCreatesTheirProject()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.Address.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = LandingStrings.AppHomeBuildWithAIOwnEverything })).ToBeVisibleAsync();

        // A feature's info button plays its film, which comes from the films' own library
        await Page.Locator(".ah-card-info").First.ClickAsync();
        var film = Page.Locator(".ah-film");
        await Expect(film).ToBeVisibleAsync();
        await film.GetByRole(AriaRole.Button, new() { Name = LandingStrings.Close }).ClickAsync();
        await Expect(film).ToBeHiddenAsync();

        // The running cost follows what's on the bill
        var total = Page.Locator(".ahc-total-number");
        await Expect(total).ToHaveTextAsync("€12");
        await Page.GetByRole(AriaRole.Switch, new() { Name = "OpenAI" }).ClickAsync();
        await Expect(total).ToHaveTextAsync("€9");

        // The server can't come off the bill
        var linuxVm = Page.GetByRole(AriaRole.Switch, new() { Name = "Linux VM" });
        await linuxVm.ClickAsync();
        await Expect(linuxVm).ToBeCheckedAsync();
        await Expect(total).ToHaveTextAsync("€9");

        // A band's title copies the address that leads to it
        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await Page.Locator("#ah-cost-title a").ClickAsync();
        await Expect(Page.Locator("#ah-cost-title").GetByText(LandingStrings.AppHomeLinkCopied)).ToBeVisibleAsync();
        Assert.EndsWith("#cost", await Page.EvaluateAsync<string>("() => navigator.clipboard.readText()"));

        // Everything else every project comes with is on /features, where each of the three pictures replaces its plain list
        // once the page is interactive and its band nears the screen; the lists stay for screen readers
        // (bitfabric-internal/specs/home-page.md, 2026-11-18)
        await Page.GetByRole(AriaRole.Link, new() { Name = LandingStrings.AppHomeSeeEverythingAProjectStartsWith }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{LandingRoutes.Features}$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = LandingStrings.FeaturesTitle })).ToBeVisibleAsync();
        await Expect(Page.Locator("#ah-values")).ToHaveCountAsync(0);
        await ScrollToEachPicture();
        await Expect(Page.Locator(".ahp")).ToHaveCountAsync(3);
        await Expect(Page.Locator(".ah-steps.is-behind")).ToHaveCountAsync(3);

        await Page.Locator(".ah-actions").GetByRole(AriaRole.Link, new() { Name = LandingStrings.AppHomeGetStarted }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{LandingRoutes.NewProject}$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = LandingStrings.NewProjectSetUpTitle, Exact = true }).Last).ToBeVisibleAsync();

        // A name with a space can't name a C# project: the page says so, offers a valid one and goes no further without it
        await Page.Locator(".np-split-main input").First.FillAsync("Coffee Shop");
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.GetByText(LandingStrings.NewProjectNameNotValid)).ToBeVisibleAsync();
        await Page.Locator(".np-stepper-step").Last.ClickAsync();
        await Expect(LineToCopy).ToBeHiddenAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = string.Format(LandingStrings.NewProjectNameUseSuggestion, "CoffeeShop") }).ClickAsync();
        await Expect(Page.GetByText(LandingStrings.NewProjectNameNotValid)).ToBeHiddenAsync();
        await Page.Locator(".np-stepper-step").Last.ClickAsync();

        await Expect(LineToCopy).ToContainTextAsync("new CoffeeShop");
        await Expect(Page).ToHaveURLAsync(new Regex(@"[?&]name=CoffeeShop.*[?&]step=4"));

        // The address alone brings the answers back
        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        await Expect(LineToCopy).ToContainTextAsync("new CoffeeShop");

        // On Windows the line starts PowerShell by name, with the installer and bit new inside its quotes, so it runs as it
        // is in Command Prompt too, where the visitor may paste it rather than in PowerShell
        // Mac first, then Windows: the page starts on the computer the browser runs on, so whatever computer runs the test,
        // at least one of them is a real click
        await Page.Locator(".np-stepper-step").Nth(3).ClickAsync();
        await PickComputer(LandingStrings.NewProjectMac);
        await Page.Locator(".np-stepper-step").Last.ClickAsync();
        await Expect(LineToCopy).ToHaveTextAsync(new Regex(@"^curl -fsSL --max-time 30 https://bitfabric\.co/install\.sh \| bash -s -- new CoffeeShop .*--yes$"));

        await Page.Locator(".np-stepper-step").Nth(3).ClickAsync();
        await PickComputer(LandingStrings.NewProjectWindows);
        await Page.Locator(".np-stepper-step").Last.ClickAsync();
        await Expect(LineToCopy).ToHaveTextAsync(new Regex(@"^powershell -c ""irm https://bitfabric\.co/install\.ps1 -TimeoutSec 30 \| iex; bit new CoffeeShop [^""]*--yes""$"));
    }

    /// <summary>
    /// Picks a computer on the devices step the way a visitor does, by its label: the choice's label lies over its radio, so
    /// clicking the radio itself is refused as "intercepts pointer events".
    /// </summary>
    private async Task PickComputer(string name)
    {
        var radio = Page.GetByRole(AriaRole.Radio, new() { Name = name, Exact = true });
        await Page.Locator($"label[for='{await radio.GetAttributeAsync("id")}']").ClickAsync();
        await Expect(radio).ToBeCheckedAsync();
    }

    /// <summary>
    /// Brings each of /features' three pictures in the way a visitor reading down the page does: a picture comes only once
    /// its band nears the screen (See AppHomePictureSlot), so each band is scrolled to and its picture waited for.
    /// </summary>
    private async Task ScrollToEachPicture()
    {
        var slots = Page.Locator(".ah-picture");
        await Expect(slots).ToHaveCountAsync(3);

        for (var i = 0; i < 3; i++)
        {
            var slot = slots.Nth(i);
            await slot.ScrollIntoViewIfNeededAsync();
            await Expect(slot.Locator(".ahp")).ToHaveCountAsync(1);
        }
    }

    /// <summary>
    /// The line the visitor copies. Its words depend on the computer the wizard takes from the browser: Windows runs the
    /// installer then "bit new CoffeeShop", Linux and macOS hand "new CoffeeShop" to the installer's script, so only that is
    /// the same wherever the test runs (CI runs on Linux).
    /// </summary>
    private ILocator LineToCopy => Page.Locator(".np-howto code.np-line-text").First;

    /// <summary>
    /// A link to one of the page's bands leaves a visitor on that band (bitfabric-internal/specs/home-page.md, 2026-11-09).
    /// </summary>
    [TestMethod]
    public async Task AVisitor_Should_StayOnTheBandTheirLinkOpened()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.Address, "#cost").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        // A jump away would come a moment after the page is interactive, so this looks once there has been time for it
        await Page.WaitForTimeoutAsync(1500);
        await Expect(Page.Locator("#ah-cost")).ToBeInViewportAsync();
    }

    /// <summary>
    /// On a phone the three pictures are taller than the screen, so a visitor reading down the page has their finger on one
    /// most of the time: a swipe that starts on a picture scrolls the page as one that starts on the text does
    /// (bitfabric-internal/specs/home-page.md, 2026-11-11). Only chromium takes a finger's swipe from a test, through its
    /// DevTools protocol.
    /// </summary>
    [TestMethod]
    public async Task OnAPhone_AVisitor_Should_ScrollThePage_WithTheirFingerOnAPicture()
    {
        if (Microsoft.Playwright.TestAdapter.PlaywrightSettingsProvider.BrowserName is not Microsoft.Playwright.BrowserType.Chromium)
            Assert.Inconclusive("Only chromium takes a finger's swipe from a test.");

        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(390, 844);
        var devTools = await Context.NewCDPSessionAsync(Page);
        await devTools.SendAsync("Emulation.setTouchEmulationEnabled", new() { ["enabled"] = true, ["maxTouchPoints"] = 5 });

        // The pictures are on /features (bitfabric-internal/specs/home-page.md, 2026-11-18)
        await Page.GotoAsync(new Uri(server.Address, LandingRoutes.Features.TrimStart('/')).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await ScrollToEachPicture();
        var pictures = Page.Locator(".ahp");
        await Expect(pictures).ToHaveCountAsync(3);

        for (var i = 0; i < 3; i++)
        {
            var picture = pictures.Nth(i);
            await picture.EvaluateAsync("p => p.scrollIntoView({ block: 'center', behavior: 'instant' })");

            // The middle of the screen, which the picture covers
            const int x = 195, y = 422;
            Assert.IsTrue(await picture.EvaluateAsync<bool>($"p => p.contains(document.elementFromPoint({x}, {y}))"), $"Picture {i + 1} is under the finger.");

            var before = await ScrollTop();

            await devTools.SendAsync("Input.dispatchTouchEvent", new() { ["type"] = "touchStart", ["touchPoints"] = new[] { new { x, y } } });
            for (var step = 1; step <= 10; step++)
            {
                await devTools.SendAsync("Input.dispatchTouchEvent", new() { ["type"] = "touchMove", ["touchPoints"] = new[] { new { x, y = y - step * 20 } } });
                await Page.WaitForTimeoutAsync(16);
            }
            await devTools.SendAsync("Input.dispatchTouchEvent", new() { ["type"] = "touchEnd", ["touchPoints"] = Array.Empty<object>() });
            await Page.WaitForTimeoutAsync(800);

            // A 200 pixel swipe, less what the browser takes to tell a swipe from a tap
            Assert.IsGreaterThan(100, await ScrollTop() - before, $"A swipe on picture {i + 1} scrolls the page.");
        }

        // The app's shell scrolls its main part, not the document
        Task<double> ScrollTop() => Page.EvaluateAsync<double>("() => document.querySelector('.bit-ash-main').scrollTop");
    }
}
