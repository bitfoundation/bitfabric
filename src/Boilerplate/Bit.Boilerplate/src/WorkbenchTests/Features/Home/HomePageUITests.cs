using Boilerplate.WorkbenchTests.Features.Showcases;

namespace Boilerplate.WorkbenchTests.Features.Home;

/// <summary>The home page: how it shows before it becomes interactive, the way into the pages, and its own language.</summary>
[TestClass, TestCategory("UITest")]
public class HomePageUITests : WorkbenchPageTest
{
    private async Task OpenHome()
    {
        await Page.GotoAsync(Server.Address.ToString());
        await WaitUntilInteractive();
    }

    private ILocator Header => Page.Locator("header.shell-header");

    private ILocator Headline => Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.HomeAgentHeadline, Level = 1 });

    [TestMethod]
    public async Task TheHomePage_Should_ShowItsContentBeforeItBecomesInteractive()
    {
        await Context.RouteAsync(url => url.Contains("blazor.web", StringComparison.Ordinal), route => route.AbortAsync());

        await Page.GotoAsync(Server.Address.ToString());

        await Page.WaitForFunctionAsync("() => window.Blazor === undefined && document.readyState === 'complete'");
        await Expect(Headline).ToHaveCSSAsync("opacity", "1");
        await Expect(Page.Locator(".hero-actions")).ToHaveCSSAsync("opacity", "1");
        await Expect(Page.Locator(".laptop-holder")).ToHaveCSSAsync("opacity", "1");

        // A card further down slides in as it scrolls into view, which doesn't wait for the page to become interactive either.
        await Page.Locator(".big-card").ScrollIntoViewIfNeededAsync();
        await Expect(Page.Locator(".big-card")).ToHaveCSSAsync("opacity", "1");
    }

    [TestMethod]
    public async Task TheThumbnails_Should_LeaveThePageAndTheBrowsersConnectionsAlone()
    {
        var inFlight = 0;
        var mostInFlight = 0;
        var isNegotiating = false;
        var askedBeforeInteractive = false;
        var askedForTheHiddenTheme = false;

        static bool IsThumbnail(IRequest request) => request.Url.Contains("/api/thumbnails/", StringComparison.Ordinal);

        Page.Request += (_, request) =>
        {
            isNegotiating |= request.Url.Contains("/_blazor/negotiate", StringComparison.Ordinal);

            if (IsThumbnail(request))
            {
                askedBeforeInteractive |= isNegotiating is false;
                askedForTheHiddenTheme |= request.Url.Contains("theme=Dark", StringComparison.Ordinal);
                mostInFlight = Math.Max(mostInFlight, Interlocked.Increment(ref inFlight));
            }
        };
        Page.RequestFinished += (_, request) =>
        {
            if (IsThumbnail(request)) Interlocked.Decrement(ref inFlight);
        };
        Page.RequestFailed += (_, request) =>
        {
            if (IsThumbnail(request)) Interlocked.Decrement(ref inFlight);
        };

        await Context.RouteAsync(url => url.Contains("/api/thumbnails/", StringComparison.Ordinal), async route =>
        {
            await Task.Delay(300);
            await route.ContinueAsync();
        });

        await OpenHome();

        var thumbnail = Page.Locator("a.page-card img.light-only").Last;

        await thumbnail.ScrollIntoViewIfNeededAsync();
        await WorkbenchTestReviewer.WaitFor(() => thumbnail.EvaluateAsync<int>("image => image.naturalWidth"), width => width > 0, TimeSpan.FromSeconds(120));

        Assert.IsFalse(askedBeforeInteractive, "A thumbnail was asked for before the page started to become interactive.");
        Assert.IsFalse(askedForTheHiddenTheme, "A thumbnail of the theme that isn't showing was asked for.");
        Assert.IsLessThanOrEqualTo(2, mostInFlight);
    }

    [TestMethod]
    public async Task ACardInSightWhenThePageBecomesInteractive_Should_NotBlink()
    {
        await Page.SetViewportSizeAsync(1600, 2400);
        await Page.AddInitScriptAsync("""
            window.__lowestOpacity = 1;
            window.__wasShown = false;
            const watch = () => {
                const card = document.querySelector('.big-card');
                if (card) {
                    const opacity = Number(getComputedStyle(card).opacity);
                    window.__wasShown ||= opacity > 0.99;
                    if (window.__wasShown) window.__lowestOpacity = Math.min(window.__lowestOpacity, opacity);
                }
                requestAnimationFrame(watch);
            };
            requestAnimationFrame(watch);
            """);

        await OpenHome();
        await Page.WaitForTimeoutAsync(500);

        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.__wasShown"), "The card in sight shows.");
        Assert.IsGreaterThanOrEqualTo(0.99, await Page.EvaluateAsync<double>("() => window.__lowestOpacity"));
    }

    [TestMethod]
    public async Task TheHomePage_Should_ListEveryPageAndOpenItsLinks()
    {
        await OpenHome();

        var cards = Page.Locator("a.page-card");

        await Expect(cards).ToHaveCountAsync(WorkbenchPageCatalog.Pages.Count);

        await Press(cards.Filter(new() { HasText = WorkbenchStrings.BuildingsTitle }));

        await Expect(Page).ToHaveURLAsync(new Regex("/pages/buildings"));
        await WaitForViews();
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.BuildingsHeading })).ToBeVisibleAsync();

        await OpenHome();
        await Press(Page.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.HomeCtaOpen, Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex($"/pages/{WorkbenchPageCatalog.Pages[0].Key}"));
        await WaitForViews();

        await OpenHome();
        await Press(Page.Locator("footer.home-footer").GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.ShiftsTitle, Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex("/pages/shifts$"));
        await WaitForViews();
    }

    [TestMethod, OnADesktopAndAPhone]
    [TestCategory("Localization")]
    public async Task ALanguage_Should_TranslateThePageAndStayAfterAReload(WorkbenchSurface surface)
    {
        await OpenHome();

        await Press(Header.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.WorkbenchLanguage, Exact = true }));
        await Press(Page.GetByRole(AriaRole.Menuitemradio, new() { Name = "فارسی", Exact = true }));

        var headline = InCulture("fa-IR", nameof(WorkbenchStrings.HomeAgentHeadline));

        await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = headline, Level = 1 })).ToBeVisibleAsync();

        await OpenHome();

        await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = headline, Level = 1 })).ToBeVisibleAsync();

        // The shell speaks that language too, and the view stays in the one its scenario names.
        await OpenWorkbench("theme");

        await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("dir", "rtl");
    }

    [TestMethod]
    public async Task TheLogos_Should_LeadToTheTopOfTheHomePage()
    {
        await OpenHome();

        var footer = Page.Locator("footer.home-footer");

        foreach (var logo in new[] { footer.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.WorkbenchTitle, Exact = true }), Header.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.WorkbenchTitle, Exact = true }) })
        {
            await footer.ScrollIntoViewIfNeededAsync();
            await Expect(Headline).Not.ToBeInViewportAsync();

            await Press(logo);

            await Expect(Headline).ToBeInViewportAsync();
        }
    }

    [TestMethod]
    public async Task ThePromptsCopyButton_Should_PutThePromptOnTheClipboard()
    {
        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);

        await OpenHome();

        await Press(Button(WorkbenchStrings.HomeCtaCopy));

        await Expect(Button(WorkbenchStrings.HomeCtaCopied)).ToBeVisibleAsync();

        await WorkbenchTestReviewer.WaitFor(() => Page.EvaluateAsync<string>("() => navigator.clipboard.readText()"), text => text == WorkbenchStrings.HomeCtaPrompt);

        await Expect(Button(WorkbenchStrings.HomeCtaCopy)).ToBeVisibleAsync();
    }

    [TestMethod, OnDesktops]
    public async Task TheSoundSwitch_Should_ShowOnlyWithAnAgent(WorkbenchSurface surface)
    {
        await OpenHome();

        var sound = Header.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.MuteReplySound, Exact = true });

        if (HasAgent is false)
        {
            await Expect(sound).ToHaveCountAsync(0);
            return;
        }

        await Expect(sound).ToHaveAttributeAsync("aria-pressed", "false");

        await Press(sound);

        await Expect(sound).ToHaveAttributeAsync("aria-pressed", "true");
        await WaitUntilSaved("IsReplySoundMuted");

        await OpenHome();

        await Expect(sound).ToHaveAttributeAsync("aria-pressed", "true");
    }
}
