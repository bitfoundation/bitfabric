namespace Boilerplate.WorkbenchTests.Features.Showcases;

/// <summary>A landing page in a view: no app shell around it, its consent banner, its waitlist and its phone demo.</summary>
[TestClass, TestCategory("UITest")]
public class LandingPageUITests : ShowcaseUITest
{
    private const string PageKey = "landing-minimal";
    private const string Email = "ada@example.com";

    private ILocator Heading => View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.NotchHeroTitle, Level = 1, Exact = true });

    private ILocator Submit => ViewButton(WorkbenchStrings.NotchJoinSubmit);

    private ILocator Consent => View().Locator(".lp-consent");

    private ILocator Joined => View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.LandingWaitlistDoneTitle, Exact = true });

    [TestMethod]
    public async Task TheLandingPage_Should_OpenWithoutTheAppShellOrTheConsentBannerOnceDecided()
    {
        await OpenWorkbench(PageKey);

        await Expect(Heading).ToBeVisibleAsync();
        await Expect(View().Locator(".main-container, .nav-bar")).ToHaveCountAsync(0);
        await Expect(Consent).ToHaveCountAsync(0);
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

        await Press(View().Locator(".lp-nav").GetByRole(AriaRole.Link, new() { Name = WorkbenchStrings.NotchNavJoin, Exact = true }));

        await Expect(View().GetByLabel(AppStrings.Email)).ToBeInViewportAsync();
    }

    [TestMethod]
    public async Task JoiningTheWaitlist_Should_AskForAValidEmailAndThenConfirm()
    {
        await OpenWorkbench(PageKey);

        await Press(Submit);
        await Expect(View().GetByText(WorkbenchStrings.LandingWaitlistInvalidEmail, new() { Exact = true })).ToBeVisibleAsync();

        await View().GetByLabel(AppStrings.Email).FillAsync(Email);
        await Press(Submit);

        await Expect(Joined).ToBeVisibleAsync();
        await Expect(View().GetByText(Email)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AFailedJoin_Should_SaySoAndWorkOnTheNextTry()
    {
        await OpenWorkbench(PageKey, "?data=error");

        await View().GetByLabel(AppStrings.Email).FillAsync(Email);
        await Press(Submit);

        await Expect(View().GetByText(AppStrings.SomethingWentWrong, new() { Exact = true }).Filter(new() { Visible = true })).ToBeVisibleAsync();

        await Press(Submit);

        await Expect(Joined).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheDemosLine_Should_StayAfterAReload()
    {
        const string line = "Rain all day, and a good book.";

        await OpenWorkbench(PageKey);

        await View().GetByLabel(WorkbenchStrings.NotchDemoFieldLabel).FillAsync(line);
        await Press(ViewButton(WorkbenchStrings.NotchDemoSave));
        await Expect(View().GetByText(WorkbenchStrings.NotchDemoSaved, new() { Exact = true })).ToBeVisibleAsync();

        await ReloadTheView();

        await Expect(View().GetByText(line, new() { Exact = true })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ThePrivacySettings_Should_OpenTheChoicesAndSaveThem()
    {
        await OpenWorkbench(PageKey);

        await Press(ViewButton(AppStrings.PrivacySettings));

        await Expect(Consent.GetByText(WorkbenchStrings.LandingConsentAnalytics, new() { Exact = true })).ToBeVisibleAsync();

        await Press(Consent.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.LandingConsentSave, Exact = true }));

        await Expect(Consent).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AFirstVisit_Should_AskUntilTheVisitorDecides()
    {
        await OpenWorkbench(PageKey, "?sw-consent=first-visit");

        await Press(Consent.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.LandingConsentAccept, Exact = true }));

        await Expect(Consent).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ALinkToAPageThatIsntHere_Should_SaySoAndStayOnThePage()
    {
        await OpenWorkbench(PageKey);

        await Press(View().Locator(".lp-footer").GetByRole(AriaRole.Link, new() { Name = AppStrings.Terms, Exact = true }));

        await Expect(View().GetByText(WorkbenchStrings.LandingMissingPage, new() { Exact = true }).First).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"/pages/{PageKey}"));
        await Expect(Heading).ToBeAttachedAsync();
    }

    [TestMethod]
    public async Task TheLanguageButton_Should_ChangeTheViewsLanguage()
    {
        await OpenWorkbench(PageKey, "?device=desktop-1536");

        await Press(View().Locator(".lp-nav").GetByRole(AriaRole.Button, new() { Name = "English US", Exact = true }));
        await Press(View().GetByRole(AriaRole.Menuitem, new() { Name = "فارسی", Exact = true }));

        await Expect(Page).ToHaveURLAsync(new Regex("culture=fa-IR"));
        await WaitForViews();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = InCulture("fa-IR", nameof(WorkbenchStrings.NotchHeroTitle)), Level = 1, Exact = true })).ToBeVisibleAsync();
    }
}
