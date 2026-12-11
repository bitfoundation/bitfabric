namespace Boilerplate.WorkbenchTests.Features.Home;

/// <summary>The home page: who the Workbench is for, the way into the pages, the boards and Progress, and its own language and theme.</summary>
[TestClass, TestCategory("UITest")]
public class HomePageUITests : WorkbenchPageTest
{
    private async Task OpenHome()
    {
        await Page.GotoAsync(Server.Address.ToString());
        await WaitUntilInteractive();
    }

    private ILocator Header => Page.Locator("header.shell-header");

    /// <summary>A page's title, after the count of what the agents' tasks wait for, which tests sharing the Workbench may have left.</summary>
    private static Regex WithWaiting(string title) => new($@"^(\(\d+\) )?{Regex.Escape(title)}$");

    private ILocator Headline => Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.HomeAgentHeadline, Level = 1 });

    [TestMethod, EverySurface]
    public async Task TheHomePage_Should_SayWhatTheWorkbenchIs(WorkbenchSurface surface)
    {
        await OpenHome();

        await Expect(Page).ToHaveTitleAsync(WithWaiting(WorkbenchStrings.HomeAgentPageTitle));
        await Expect(Headline).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.HomeForWhoTitle, Level = 2 })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.HomeHowTitle, Level = 2 })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.HomeCardCustomizeTitle, Level = 3 })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.HomeCardManyAppsTitle, Level = 3 })).ToBeVisibleAsync();
    }

    [TestMethod, EverySurface]
    public async Task TheBigCard_Should_PutTheAgentFirstThenTheFeedbackProgressAndBoardsForYou(WorkbenchSurface surface)
    {
        await OpenHome();

        var parts = Page.Locator("section#why .big-card .big-part");

        await Expect(parts).ToHaveCountAsync(4);
        await Expect(parts.Nth(0)).ToHaveClassAsync(new Regex(@"\bagent\b"));
        await Expect(parts.Nth(0).Locator(".agent-head h3")).ToHaveTextAsync(WorkbenchStrings.HomeBigAgentTitle);
        await Expect(parts.Nth(0).Locator(".agent-body")).ToContainTextAsync(WorkbenchStrings.HomeBigAgentText);
        await Expect(parts.Locator("h3")).ToHaveTextAsync([WorkbenchStrings.HomeBigAgentTitle, WorkbenchStrings.HomeBigFeedbackTitle, WorkbenchStrings.HomeBigProgressTitle, WorkbenchStrings.HomeBigBoardsTitle]);
        await Expect(Page.Locator("section#why .small-card")).Not.ToHaveCountAsync(0);

        // The boards come right after the big card; the home page has no flows section, card or link.
        await Expect(Page.Locator("section#boards")).ToBeVisibleAsync();
        await Expect(Page.Locator("section#progress")).ToBeAttachedAsync();
        await Expect(Page.Locator("section#flows")).ToHaveCountAsync(0);
        await Expect(Page.Locator("a[href^='/flows']")).ToHaveCountAsync(0);
        await Expect(Page.Locator($"footer.home-footer a[href='{WorkbenchUrls.Boards}'] + a")).ToHaveAttributeAsync("href", WorkbenchUrls.Progress);
    }

    [TestMethod, EverySurface]
    public async Task TheHomePage_Should_ShowItsContentBeforeItBecomesInteractive(WorkbenchSurface surface)
    {
        await Context.RouteAsync(url => url.Contains("blazor.web", StringComparison.Ordinal), route => route.AbortAsync());

        await Page.GotoAsync(Server.Address.ToString());

        await Page.WaitForFunctionAsync("() => window.Blazor === undefined && document.readyState === 'complete'");
        await Expect(Headline).ToHaveCSSAsync("opacity", "1");
        await Expect(Page.Locator(".hero-actions")).ToHaveCSSAsync("opacity", "1");

        if (IsPhone is false)
        {
            await Expect(Page.Locator(".laptop-holder")).ToHaveCSSAsync("opacity", "1");
        }

        // A card further down slides in as it scrolls into view, which doesn't wait for the page to become interactive either.
        await Page.Locator(".big-card").ScrollIntoViewIfNeededAsync();
        await Expect(Page.Locator(".big-card")).ToHaveCSSAsync("opacity", "1");
    }

    [TestMethod, EverySurface]
    public async Task TheThumbnails_Should_LeaveThePageAndTheBrowsersConnectionsAlone(WorkbenchSurface surface)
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

    [TestMethod, OnDesktops]
    public async Task ACardInSightWhenThePageBecomesInteractive_Should_NotBlink(WorkbenchSurface surface)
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

    [TestMethod, EverySurface]
    public async Task TheHomePage_Should_ListEveryPage(WorkbenchSurface surface)
    {
        await OpenHome();

        var cards = Page.Locator("a.page-card");

        await Expect(cards).ToHaveCountAsync(WorkbenchPageCatalog.Pages.Count);

        await Press(cards.Filter(new() { HasText = WorkbenchStrings.BuildingsTitle }));

        await Expect(Page).ToHaveURLAsync(new Regex("/pages/buildings"));
        await WaitForViews();
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.BuildingsHeading })).ToBeVisibleAsync();
    }

    [TestMethod, EverySurface]
    public async Task ThePages_Should_ShowUnderTheirCategoriesAsInThePagesPane(WorkbenchSurface surface)
    {
        await OpenHome();

        var categories = WorkbenchPageCatalog.Pages.GroupBy(p => p.CategoryKey).ToArray();
        var groups = Page.Locator("section#pages .catalog-group");

        await Expect(groups).ToHaveCountAsync(categories.Length);

        for (var i = 0; i < categories.Length; i++)
        {
            var group = groups.Nth(i);

            await Expect(group.GetByRole(AriaRole.Heading, new() { Level = 3 })).ToHaveTextAsync(WorkbenchStrings.ResourceManager.GetString(categories[i].Key)!);
            await Expect(group.Locator("a.page-card .page-title")).ToHaveTextAsync([.. categories[i].Select(p => WorkbenchStrings.ResourceManager.GetString(p.TitleKey)!)]);
        }
    }

    [TestMethod, EverySurface]
    public async Task StartHere_Should_OpenThePageWithTheTour(WorkbenchSurface surface)
    {
        await OpenHome();

        await Press(Page.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.HomeStartHere, Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex("/pages/assistant"));
        await Expect(Page.Locator(".bit-bonboarding-popover").GetByText(WorkbenchStrings.HomeWhyAgentsTitle, new() { Exact = true })).ToBeVisibleAsync();
    }

    [TestMethod, EverySurface]
    public async Task TheCallToAction_Should_OpenTheFirstPage(WorkbenchSurface surface)
    {
        await OpenHome();

        await Press(Page.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.HomeCtaOpen, Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex($"/pages/{WorkbenchPageCatalog.Pages[0].Key}"));
        await WaitForViews();
    }

    [TestMethod, OnDesktops]
    public async Task TheHeadersSwitcher_Should_LeadToTheBoardsAndThePages(WorkbenchSurface surface)
    {
        await OpenHome();

        var switcher = Header.Locator(".section-menu button").First;
        var menu = Page.GetByRole(AriaRole.Menu);

        // Why is a part of the home page, not a section, so it waits under the hero.
        await Press(Page.Locator(".hero-actions").GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.HomeWhyButton, Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex("#why$"));
        await Expect(Page.Locator("section#why .section-head")).ToBeInViewportAsync();

        await Press(switcher);
        await Press(menu.Locator($"[role='menuitemradio'][href='{WorkbenchUrls.Boards}']"));

        await Expect(Page).ToHaveURLAsync(new Regex($"{WorkbenchUrls.Boards}$"));
        await WaitUntilInteractive();

        // The Pages section starts on the first page.
        await Press(switcher);
        await Press(menu.Locator($"[role='menuitemradio'][href='{WorkbenchUrls.Pages}']"));

        await Expect(Page).ToHaveURLAsync(new Regex($"/pages/{WorkbenchPageCatalog.Pages[0].Key}"));
        await WaitForViews();
    }

    [TestMethod, OnPhones]
    public async Task APhonesHeader_Should_FitTheScreenWithItsControlsInSight(WorkbenchSurface surface)
    {
        await OpenHome();

        var width = await Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");

        Assert.IsLessThanOrEqualTo(Page.ViewportSize!.Width, width);

        await Expect(Header.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.WorkbenchLanguage, Exact = true })).ToBeInViewportAsync();
        await Expect(Header.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ToggleWorkbenchTheme, Exact = true })).ToBeInViewportAsync();
    }

    [TestMethod, EverySurface]
    public async Task TheThemeSwitch_Should_ChangeThePageAndStayAfterAReload(WorkbenchSurface surface)
    {
        await OpenHome();

        var root = Page.Locator("html");

        await Press(Header.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ToggleWorkbenchTheme, Exact = true }));

        await Expect(root).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(Page.Locator("body")).ToHaveCSSAsync("background-color", new Regex(@"rgb\((\d|[1-5]\d), "));

        await OpenHome();

        await Expect(root).ToHaveAttributeAsync("bit-theme", new Regex("dark"));

        await Press(Header.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ToggleWorkbenchTheme, Exact = true }));

        await Expect(root).Not.ToHaveAttributeAsync("bit-theme", new Regex("dark"));
    }

    [TestMethod, EverySurface]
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

    [TestMethod, EverySurface]
    public async Task TheThumbnails_Should_LoadInBothThemes(WorkbenchSurface surface)
    {
        await OpenHome();

        var thumbnail = Page.Locator("a.page-card").Filter(new() { HasText = WorkbenchStrings.BuildingsTitle }).Locator("img.light-only");

        await thumbnail.ScrollIntoViewIfNeededAsync();

        await WorkbenchTestReviewer.WaitFor(() => thumbnail.EvaluateAsync<int>("image => image.naturalWidth"), width => width > 0, TimeSpan.FromSeconds(90));
    }

    [TestMethod, EverySurface]
    public async Task AThumbnailOnItsWay_Should_ShimmerUntilItArrives(WorkbenchSurface surface)
    {
        var release = new TaskCompletionSource();

        await Context.RouteAsync(url => url.Contains("/api/thumbnails/", StringComparison.Ordinal), async route =>
        {
            await release.Task;
            await route.ContinueAsync();
        });

        await OpenHome();

        var thumbnail = Page.Locator("a.page-card img.light-only").First;
        var wave = new Regex("thumbnail-wave");

        await thumbnail.ScrollIntoViewIfNeededAsync();
        await Expect(thumbnail).ToHaveCSSAsync("animation-name", wave);

        release.SetResult();

        await Expect(thumbnail).ToHaveAttributeAsync("data-thumbnail-state", "loaded", new() { Timeout = 120_000 });
        await Expect(thumbnail).Not.ToHaveCSSAsync("animation-name", wave);
    }

    [TestMethod, EverySurface]
    public async Task TheFooter_Should_ListThePagesAndWhereToLearnMore(WorkbenchSurface surface)
    {
        await OpenHome();

        var footer = Page.Locator("footer.home-footer");

        await Expect(footer.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.ShiftsTitle, Exact = true })).ToHaveAttributeAsync("href", WorkbenchUrls.Page("shifts"));
        await Expect(footer.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.HomeFooterDocs })).ToHaveAttributeAsync("target", "_blank");
        await Expect(footer.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.HomeFooterSource })).ToHaveAttributeAsync("href", new Regex("github.com"));
    }

    [TestMethod, EverySurface]
    public async Task TheFootersPageLinks_Should_OpenThatPage(WorkbenchSurface surface)
    {
        await OpenHome();

        await Press(Page.Locator("footer.home-footer").GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.ShiftsTitle, Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex("/pages/shifts$"));
        await WaitForViews();
        await Expect(Page).ToHaveTitleAsync(WithWaiting($"{WorkbenchStrings.ShiftsTitle} · {WorkbenchStrings.WorkbenchTitle}"));
    }

    [TestMethod, EverySurface]
    public async Task TheFootersLogo_Should_LeadToTheTopOfTheHomePage(WorkbenchSurface surface)
    {
        await OpenHome();

        var footer = Page.Locator("footer.home-footer");

        await footer.ScrollIntoViewIfNeededAsync();
        await Expect(Headline).Not.ToBeInViewportAsync();

        await Press(footer.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.WorkbenchTitle, Exact = true }));

        await Expect(Headline).ToBeInViewportAsync();
    }

    [TestMethod, EverySurface]
    public async Task TheHeadersLogo_Should_LeadToTheTopOfTheHomePage(WorkbenchSurface surface)
    {
        await OpenHome();

        await Page.Locator("footer.home-footer").ScrollIntoViewIfNeededAsync();
        await Expect(Headline).Not.ToBeInViewportAsync();

        await Press(Header.GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.WorkbenchTitle, Exact = true }));

        await Expect(Headline).ToBeInViewportAsync();
    }

    [TestMethod, EverySurface]
    public async Task ThePromptsCopyButton_Should_PutThePromptOnTheClipboard(WorkbenchSurface surface)
    {
        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);

        await OpenHome();

        await Press(Button(WorkbenchStrings.HomeCtaCopy));

        await Expect(Button(WorkbenchStrings.HomeCtaCopied)).ToBeVisibleAsync();

        await WorkbenchTestReviewer.WaitFor(() => Page.EvaluateAsync<string>("() => navigator.clipboard.readText()"), text => text == WorkbenchStrings.HomeCtaPrompt);

        await Expect(Button(WorkbenchStrings.HomeCtaCopy)).ToBeVisibleAsync();
    }

    [TestMethod, EverySurface]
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
