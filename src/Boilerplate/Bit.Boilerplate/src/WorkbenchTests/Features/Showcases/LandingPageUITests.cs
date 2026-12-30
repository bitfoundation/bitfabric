using Boilerplate.Workbench.Components.Pages.LandingPages;

namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>A landing page in a view: no app shell around it, its consent banner, its waitlist and its phone demo.</summary>
[TestClass, TestCategory("UITest")]
public class LandingPageUITests : ShowcaseUITest
{
    private const string PageKey = "landing";
    private const string Email = "ada@example.com";

    private ILocator Heading => View().GetByRole(AriaRole.Heading, new() { Name = MinimalStrings.HeroTitle, Level = 1, Exact = true });

    private ILocator Submit => ViewButton(MinimalStrings.JoinSubmit);

    private ILocator Consent => View().Locator(".lp-consent");

    private ILocator Joined => View().GetByRole(AriaRole.Heading, new() { Name = LandingStrings.WaitlistDoneTitle, Exact = true });

    [TestMethod]
    public async Task TheLandingPage_Should_OpenWithoutTheAppShellOrTheConsentBannerOnceDecided()
    {
        await OpenWorkbench(PageKey);

        await Expect(Heading).ToBeVisibleAsync();
        await Expect(View().Locator(".main-container, .app-bottom-bar")).ToHaveCountAsync(0);
        await Expect(Consent).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task EverySample_Should_OpenAsItself()
    {
        foreach (var site in LandingSampleHost.Samples)
        {
            await OpenWorkbench(PageKey, $"?sw-sample={site.Key}");

            await Expect(View().Locator($".lp-site.lp-{site.Key}")).ToBeVisibleAsync();
            await Expect(View().Locator("h1")).ToBeVisibleAsync();
        }
    }

    [TestMethod]
    public async Task TheEmailsPages_Should_ConfirmAndLeaveOnTheNextTryAfterAFailure()
    {
        foreach (var (page, button, done) in new[]
        {
            (LandingSampleHost.ConfirmPage, LandingStrings.WaitlistConfirmButton, LandingStrings.WaitlistConfirmedTitle),
            (LandingSampleHost.UnsubscribePage, LandingStrings.WaitlistUnsubscribeButton, LandingStrings.WaitlistUnsubscribedTitle)
        })
        {
            await OpenWorkbench(PageKey, $"?sw-page={page}&data=error");

            await Press(ViewButton(button));
            await Expect(View().GetByRole(AriaRole.Alert).GetByText(LandingStrings.WaitlistFailed)).ToBeVisibleAsync();

            await Press(ViewButton(button));
            await Expect(View().GetByRole(AriaRole.Heading, new() { Name = done, Exact = true })).ToBeVisibleAsync();
        }
    }

    [TestMethod]
    public async Task TheWaitlistsEmails_Should_ShowInTheViewsLanguage()
    {
        await OpenWorkbench(PageKey, $"?sw-page={LandingSampleHost.ConfirmationEmail}&culture=fa-IR");
        var email = View().FrameLocator("iframe");
        await Expect(email.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(email.GetByRole(AriaRole.Heading, new() { Name = InCulture<LandingStrings>("fa-IR", nameof(LandingStrings.WaitlistEmailTitle)) })).ToBeVisibleAsync();

        await OpenWorkbench(PageKey, $"?sw-page={LandingSampleHost.AlreadyJoinedEmail}");
        await Expect(email.GetByRole(AriaRole.Heading, new() { Name = LandingStrings.WaitlistConfirmedTitle })).ToBeVisibleAsync();
        await Expect(email.GetByRole(AriaRole.Link, new() { Name = LandingStrings.WaitlistEmailButton })).ToHaveCountAsync(0);

        await OpenWorkbench(PageKey, $"?sw-page={LandingSampleHost.LaunchEmail}");
        await Expect(email.GetByRole(AriaRole.Link, new() { Name = LandingStrings.EmailUnsubscribe })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheLandingPage_Should_WearItsSitesDarkThemeBelowTheDevicesStatusBar()
    {
        await OpenWorkbench(PageKey, "?theme=dark&culture=fa-IR");

        var submit = View().GetByRole(AriaRole.Button, new() { Name = InCulture<MinimalStrings>("fa-IR", nameof(MinimalStrings.JoinSubmit)), Exact = true });

        // The app's design system makes a button's text white, and this one is light.
        await Expect(submit).Not.ToHaveCSSAsync("color", "rgb(255, 255, 255)");
        await Expect(View().Locator(".lp-lang-suggestion")).ToBeHiddenAsync();

        var statusBar = await View().Locator(".status-bar").BoundingBoxAsync();
        var brand = await View().Locator(".lp-nav-brand").BoundingBoxAsync();

        Assert.IsGreaterThanOrEqualTo(statusBar!.Y + statusBar.Height, brand!.Y);
    }

    [TestMethod]
    public async Task TheLandingPage_Should_ScrollToItsFooterAndBackToAJoinLink()
    {
        await OpenWorkbench(PageKey);

        var footer = View().Locator(".lp-footer");

        await Expect(footer).Not.ToBeInViewportAsync();

        await Page.Locator("iframe[data-pane-id='1']").HoverAsync();
        await Page.Mouse.WheelAsync(0, 8000);

        await Expect(footer).ToBeInViewportAsync();
        await Expect(View().Locator(".lp-nav")).ToBeInViewportAsync();

        await Press(View().Locator(".lp-nav").GetByRole(AriaRole.Link, new() { Name = MinimalStrings.NavJoin, Exact = true }));

        await Expect(View().GetByLabel(LandingStrings.WaitlistEmailLabel)).ToBeInViewportAsync();
    }

    [TestMethod]
    public async Task JoiningTheWaitlist_Should_AskForAValidEmailThenConfirmAndOfferToShare()
    {
        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);

        await OpenWorkbench(PageKey);

        await Press(Submit);
        await Expect(View().GetByText(LandingStrings.WaitlistInvalidEmail, new() { Exact = true })).ToBeVisibleAsync();

        await View().GetByLabel(LandingStrings.WaitlistEmailLabel).FillAsync(Email);
        await Press(Submit);

        await Expect(Joined).ToBeVisibleAsync();
        await Expect(View().GetByText(Email)).ToBeVisibleAsync();

        await Press(ViewButton(LandingStrings.ShareCopyLink));
        await Expect(ViewButton(LandingStrings.ShareLinkCopied)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AFailedJoin_Should_SaySoAndWorkOnTheNextTry()
    {
        await OpenWorkbench(PageKey, "?data=error");

        await View().GetByLabel(LandingStrings.WaitlistEmailLabel).FillAsync(Email);
        await Press(Submit);

        await Expect(View().GetByText(LandingStrings.WaitlistFailed, new() { Exact = true }).Filter(new() { Visible = true })).ToBeVisibleAsync();

        await Press(Submit);

        await Expect(Joined).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AQuestionInTheChat_Should_GetTheSampleAnswer()
    {
        await OpenWorkbench(PageKey);

        await Press(ViewButton(LandingStrings.ChatOpen));
        await View().GetByPlaceholder(LandingStrings.ChatPlaceholder).FillAsync("Does it work offline?");
        await View().GetByPlaceholder(LandingStrings.ChatPlaceholder).PressAsync("Enter");

        await Expect(View().GetByText(WorkbenchStrings.LandingChatSampleAnswer)).ToBeVisibleAsync();
        await Expect(View().Locator(".lp-chat-bubble")).ToBeHiddenAsync();

        await Press(ViewButton(LandingStrings.ChatClose));
        await Expect(View().Locator(".lp-chat-bubble")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ThePrivacySettings_Should_OpenTheChoicesAndSaveThem()
    {
        await OpenWorkbench(PageKey);

        await Press(ViewButton(LandingStrings.PrivacySettings));

        await Expect(Consent.GetByText(LandingStrings.ConsentAnalytics, new() { Exact = true })).ToBeVisibleAsync();

        await Press(Consent.GetByRole(AriaRole.Button, new() { Name = LandingStrings.ConsentSave, Exact = true }));

        await Expect(Consent).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AFirstVisit_Should_AskUntilTheVisitorDecides()
    {
        await OpenWorkbench(PageKey, "?sw-consent=first-visit");

        await Press(Consent.GetByRole(AriaRole.Button, new() { Name = LandingStrings.ConsentAccept, Exact = true }));

        await Expect(Consent).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ALinkToAPageThatIsntHere_Should_SaySoAndStayOnThePage()
    {
        await OpenWorkbench(PageKey);

        await Press(View().Locator(".lp-footer").GetByRole(AriaRole.Link, new() { Name = LandingStrings.Terms, Exact = true }));

        await Expect(View().GetByText(WorkbenchStrings.LandingMissingPage, new() { Exact = true }).First).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"/pages/{PageKey}"));
        await Expect(Heading).ToBeAttachedAsync();
    }

    [TestMethod]
    public async Task TheLanguageButton_Should_ChangeTheViewsLanguageAndGoBackToTheDefault()
    {
        await OpenWorkbench(PageKey, "?device=desktop-1536");

        await Press(View().Locator(".lp-nav").GetByRole(AriaRole.Button, new() { Name = "English", Exact = true }));
        await Press(View().GetByRole(AriaRole.Menuitem, new() { Name = "فارسی", Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex("culture=fa-IR"));
        await WaitForViews();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = InCulture<MinimalStrings>("fa-IR", nameof(MinimalStrings.HeroTitle)), Level = 1, Exact = true })).ToBeVisibleAsync();

        await Press(View().Locator(".lp-nav").GetByRole(AriaRole.Button, new() { Name = "فارسی", Exact = true }));
        await Press(View().GetByRole(AriaRole.Menuitem, new() { Name = "English", Exact = true }));

        await Expect(Page).Not.ToHaveURLAsync(new Regex("culture="));
        await WaitForViews();
        await Expect(Heading).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheThemeButton_Should_ChangeTheViewsTheme()
    {
        await OpenWorkbench(PageKey, "?device=desktop-1536&theme=light");

        await Press(View().Locator(".lp-nav").GetByRole(AriaRole.Button, new() { Name = LandingStrings.SwitchToDark, Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex("theme=dark"));
        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark$"));
    }
}
