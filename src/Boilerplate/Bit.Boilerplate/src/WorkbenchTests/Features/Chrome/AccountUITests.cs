//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;

//#endif
namespace Boilerplate.WorkbenchTests.Features.Chrome;

/// <summary>The app's account menu in a view: the accounts, signing in and out, the tenant, time zone, notifications and accent, which change the view instead of calling a server.</summary>
[TestClass, TestCategory("UITest")]
public class AccountUITests : AppViewPageTest
{
    private static string DefaultLanguage => CultureInfoManager.SupportedCultures.First(sc => sc.Culture.Name == CultureInfoManager.DefaultCulture.Name).DisplayName;

    private ILocator TimeZoneField => AccountMenu.GetByRole(AriaRole.Combobox, new() { Name = AppStrings.TimeZone, Exact = true });

    private ILocator TimeZoneSearch => View().GetByRole(AriaRole.Combobox, new() { Name = AppStrings.FindTimeZone, Exact = true });

    private ILocator FullName => View().GetByRole(AriaRole.Textbox, new() { Name = AppStrings.FullName, Exact = true });

    private Task<string> PrimaryColor() => View().Locator("body").EvaluateAsync<string>("e => getComputedStyle(e).getPropertyValue('--bit-clr-pri').trim()");

    [TestMethod]
    public async Task AnotherAccount_Should_SignTheViewInAsThemShowTheirProfileAndReachTheTools()
    {
        await OpenWorkbench("settings");

        await Expect(AccountButton(WorkbenchStrings.DemoUserYas)).ToBeVisibleAsync();
        await Expect(FullName).ToHaveValueAsync(WorkbenchStrings.DemoUserYas);

        await OpenAccountMenu();

        await Expect(AccountMenu.GetByText(WorkbenchDemoUsers.All[0].Email)).ToBeVisibleAsync();
        await Expect(MenuItem(WorkbenchStrings.DemoUserZahra)).ToBeVisibleAsync();
        await Expect(MenuItem(WorkbenchStrings.DemoUserYas)).ToHaveCountAsync(0);

        await Press(MenuItem(WorkbenchStrings.DemoUserSaleh));

        await WaitForTheViewToReloadWith("user=1");
        await Expect(AccountButton(WorkbenchStrings.DemoUserSaleh)).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"\?user=1$"));
        await Expect(FullName).ToHaveValueAsync(WorkbenchStrings.DemoUserSaleh);

        await OpenAccountMenu();

        await Expect(AccountMenu.GetByText(WorkbenchDemoUsers.All[1].Email)).ToBeVisibleAsync();
        await Expect(MenuItem(WorkbenchStrings.DemoUserYas)).ToBeVisibleAsync();
        await Expect(MenuItem(WorkbenchStrings.DemoUserZahra)).ToBeVisibleAsync();
        await Expect(MenuItem(WorkbenchStrings.DemoUserSaleh)).ToHaveCountAsync(0);

        await ReloadTheView();

        await Expect(AccountButton(WorkbenchStrings.DemoUserSaleh)).ToBeVisibleAsync();

        await OpenTools();

        await Expect(UserPicker).ToContainTextAsync(WorkbenchStrings.DemoUserSaleh);
    }

    [TestMethod]
    public async Task TheUsersPictureAndTheProfileButton_Should_OpenTheProfileSectionOfTheSettingsPage()
    {
        var profile = View().GetByRole(AriaRole.Region, new() { Name = AppStrings.ProfileTitle, Exact = true });

        await OpenWorkbench("settings");
        await Press(View().GetByRole(AriaRole.Heading, new() { Name = AppStrings.PrivacyTitle, Exact = true }).GetByRole(AriaRole.Button));

        await Expect(profile).Not.ToBeVisibleAsync();

        await OpenAccountMenu();
        await Press(AccountMenu.Locator(".persona").GetByRole(AriaRole.Button));

        await ExpectTheAccountMenuClosed();
        await Expect(profile).ToBeVisibleAsync();

        await OpenWorkbench("theme");

        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.ProfileTitle));

        await ExpectTheAccountMenuClosed();
        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.SettingsTitle);
        await Expect(FullName).ToHaveValueAsync(WorkbenchStrings.DemoUserYas);
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/settings"));
    }

    [TestMethod]
    public async Task SignOut_Should_AskAndThenSignTheViewOut()
    {
        await OpenWorkbench("theme", "?auth=signedin");

        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.SignOut));

        var dialog = View().GetByRole(AriaRole.Alertdialog);

        await ExpectTheAccountMenuClosed();
        await Expect(dialog.GetByText(AppStrings.SignOutPrompt)).ToBeVisibleAsync();

        await Press(dialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.Cancel, Exact = true }));

        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(AccountButton(WorkbenchStrings.DemoUserYas)).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"\?auth=signedin$"));

        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.SignOut));
        await Press(dialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }));

        await Expect(AccountButton(AppStrings.AccountMenuTitle)).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"\?auth=signedout$"));

        await OpenTools();

        await Expect(SignInTools.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.SignedOut, Exact = true })).ToHaveAttributeAsync("aria-pressed", "true");
    }

    [TestMethod]
    public async Task SignOutWithSeveralAccounts_Should_MoveToTheNextOneOrSignAllOfThemOut()
    {
        await OpenWorkbench("theme");

        var dialog = View().GetByRole(AriaRole.Alertdialog);

        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.SignOut));
        await Press(dialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }));

        await WaitForTheViewToReloadWith("user=");
        await Expect(AccountButton(WorkbenchStrings.DemoUserYas)).ToHaveCountAsync(0);
        await Expect(AccountButton(AppStrings.AccountMenuTitle)).ToHaveCountAsync(0);

        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.SignOut));
        await Press(dialog.GetByText(AppStrings.SignOutOfAllAccounts, new() { Exact = true }));
        await Press(dialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }));

        await Expect(AccountButton(AppStrings.AccountMenuTitle)).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"\?auth=signedout$"));
    }

    [TestMethod]
    public async Task ASignedOutMenu_Should_OfferSigningInAndOpenTheAppsSignInDialogAndPages()
    {
        await OpenWorkbench("theme", "?auth=signedout");

        await OpenAccountMenu();

        foreach (var name in new[] { AppStrings.SignIn, AppStrings.OpenSignInPage, AppStrings.SignUp, AppStrings.Language })
        {
            await Expect(MenuItem(name)).ToBeVisibleAsync();
        }

        foreach (var name in new[] { AppStrings.SignOut, AppStrings.AddAnotherAccount, AppStrings.ProfileTitle })
        {
            await Expect(MenuItem(name)).ToHaveCountAsync(0);
        }

        //#if (multitenant == true)
        await Expect(MenuItem(AppStrings.Tenant)).ToHaveCountAsync(0);
        //#endif

        await Press(MenuItem(AppStrings.SignIn));

        await ExpectTheAccountMenuClosed();
        await Expect(SignInDialog).ToBeVisibleAsync();

        foreach (var (name, pageKey) in new[] { (AppStrings.OpenSignInPage, "sign-in"), (AppStrings.SignUp, "sign-up") })
        {
            await OpenWorkbench("theme", "?auth=signedout");

            await OpenAccountMenu();
            await Press(MenuItem(name));

            await ExpectTheViewOn(pageKey);
        }
    }

    [TestMethod]
    public async Task SignOut_Should_BeReachedInAWindowShorterThanTheMenuInEveryDesignSystem()
    {
        var signOut = Page.Locator(".app-menu-card").GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true });

        await Page.SetViewportSizeAsync(1280, 500);

        foreach (var design in AppDesignSystems.All.Select(designSystem => designSystem.Key))
        {
            await OpenPreview("theme", $"?design={design}");
            await Press(Page.Locator("header .persona").First);
            await signOut.ScrollIntoViewIfNeededAsync();

            await Expect(signOut).ToBeInViewportAsync(new() { Ratio = 1 });
        }
    }

    [TestMethod]
    public async Task SignInInAPreviewAlone_Should_OpenTheAppsSignInDialogAndPage()
    {
        var appMenu = Page.Locator(".app-menu-card");

        await OpenPreview("theme", "?auth=signedout");

        await Press(Page.Locator("header .persona").First);
        await Press(appMenu.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true }));

        await Expect(Page.GetByRole(AriaRole.Dialog).GetByPlaceholder(AppStrings.EmailPlaceholder)).ToBeVisibleAsync();

        await OpenPreview("theme", "?auth=signedout");

        await Press(Page.Locator("header .persona").First);
        await Press(ButtonOrLink(appMenu, AppStrings.OpenSignInPage));

        await Expect(Page).ToHaveURLAsync(new Regex("/preview/sign-in([?#]|$)"));
    }

    [TestMethod]
    [TestCategory("Localization")]
    public async Task TheLanguageList_Should_MarkTheCurrentLanguageGoBackAndPickTheDefault()
    {
        await OpenWorkbench("theme", "?culture=fa-IR");

        await Expect(View().Locator("html")).ToHaveAttributeAsync("dir", "rtl");

        await OpenAccountMenu();
        await Press(MenuItem(AppInCulture("fa-IR", nameof(AppStrings.Language))));

        var languages = AccountMenu.GetByRole(AriaRole.Radiogroup, new() { Name = AppInCulture("fa-IR", nameof(AppStrings.SelectLanguage)), Exact = true });
        var signOut = MenuItem(AppInCulture("fa-IR", nameof(AppStrings.SignOut)));

        await Expect(languages.GetByRole(AriaRole.Radio)).ToHaveCountAsync(CultureInfoManager.SupportedCultures.Length);
        await Expect(languages.GetByRole(AriaRole.Radio, new() { Name = CultureInfoManager.SupportedCultures.First(sc => sc.Culture.Name == "fa-IR").DisplayName })).ToBeCheckedAsync();
        await Expect(signOut).ToHaveCountAsync(0);

        await Press(MenuItem(AppInCulture("fa-IR", nameof(AppStrings.SelectLanguage))));

        await Expect(languages).ToHaveCountAsync(0);
        await Expect(signOut).ToBeVisibleAsync();

        await Press(MenuItem(AppInCulture("fa-IR", nameof(AppStrings.Language))));
        await Press(AccountMenu.GetByText(DefaultLanguage, new() { Exact = true }));

        await Expect(Page).Not.ToHaveURLAsync(new Regex("culture="));
        await WaitForViews();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("lang", CultureInfoManager.DefaultCulture.Name);
        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("dir", "rtl");
    }

    //#if (multitenant == true)
    [TestMethod]
    public async Task ATenant_Should_BePickedFromItsListShowInTheMenuAndStayAfterAReload()
    {
        await OpenWorkbench("theme");

        //#if (module != "Sales")
        var footer = SideMenu.Locator(".current-tenant");

        await OpenSideMenu();

        await Expect(footer).ToContainTextAsync(WorkbenchStrings.DemoTenantWillow);

        await CloseSideMenu();
        //#endif

        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.Tenant));

        var tenants = AccountMenu.GetByRole(AriaRole.Radiogroup, new() { Name = AppStrings.SwitchTenant, Exact = true });
        var headOffice = tenants.GetByRole(AriaRole.Radio, new() { Name = WorkbenchStrings.DemoTenantSummit, Exact = true });

        await Expect(tenants.GetByRole(AriaRole.Radio)).ToHaveCountAsync(TenantSamples.All(key => key).Count);
        await Expect(tenants.GetByRole(AriaRole.Radio, new() { Name = WorkbenchStrings.DemoTenantWillow, Exact = true })).ToBeCheckedAsync();
        await Expect(MenuItem(AppStrings.ManageMyTenants)).ToBeVisibleAsync();
        await Expect(MenuItem(AppStrings.SignOut)).ToHaveCountAsync(0);

        await Press(MenuItem(AppStrings.SwitchTenant));

        await Expect(tenants).ToHaveCountAsync(0);
        await Expect(MenuItem(AppStrings.SignOut)).ToBeVisibleAsync();

        await Press(MenuItem(AppStrings.Tenant));
        await Press(tenants.GetByText(WorkbenchStrings.DemoTenantSummit, new() { Exact = true }));

        await ExpectTheAppStartedOver();
        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.Tenant));

        await Expect(headOffice).ToBeCheckedAsync();

        await CloseAccountMenu();
        //#if (module != "Sales")
        await OpenSideMenu();

        await Expect(footer).ToContainTextAsync(WorkbenchStrings.DemoTenantSummit);

        await CloseSideMenu();
        //#endif
        await ReloadTheViewOnceSaved($"\"tenant\":\"{nameof(WorkbenchStrings.DemoTenantSummit)}\"");

        //#if (module != "Sales")
        await Expect(footer).ToContainTextAsync(WorkbenchStrings.DemoTenantSummit);
        //#endif

        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.Tenant));

        await Expect(headOffice).ToBeCheckedAsync();

        await Press(MenuItem(AppStrings.ManageMyTenants));

        await ExpectTheViewOn("my-tenants");
    }

    [TestMethod]
    public async Task TheListOfTenants_Should_MarkAnInvitationAndATenantThatDisabledTheUser()
    {
        await OpenWorkbench("theme", "?user=2");

        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.Tenant));

        var tenants = AccountMenu.GetByRole(AriaRole.Radiogroup, new() { Name = AppStrings.SwitchTenant, Exact = true });

        await Expect(tenants.GetByRole(AriaRole.Radio, new() { NameRegex = new Regex($"^Hoorn shop.*{Regex.Escape(AppStrings.TenantAccessDisabled)}") })).ToBeDisabledAsync();
        await Expect(tenants.GetByRole(AriaRole.Radio, new() { NameRegex = new Regex($"^Leiden shop.*{Regex.Escape(AppStrings.PendingInvitation)}") })).ToBeEnabledAsync();

        // Entering it accepts the invitation.
        await Press(tenants.GetByText("Leiden shop", new() { Exact = true }));
        await ExpectTheAppStartedOver();
        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.Tenant));

        await Expect(tenants.GetByRole(AriaRole.Radio, new() { Name = "Leiden shop", Exact = true })).ToBeCheckedAsync();
        await Expect(tenants.GetByText(AppStrings.PendingInvitation)).ToHaveCountAsync(0);
    }
    //#endif

    private async Task OpenTheTimeZoneList()
    {
        await Press(TimeZoneField);
        await Expect(View().GetByRole(AriaRole.Option).First).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ATimeZone_Should_BeFoundByNameAndStayAfterAReload()
    {
        await OpenWorkbench("theme");

        await OpenAccountMenu();

        await OpenTheTimeZoneList();
        await TimeZoneSearch.FillAsync("Tokyo");
        await Press(View().GetByRole(AriaRole.Option, new() { NameRegex = new Regex("Tokyo") }));

        await ExpectTheAppStartedOver();
        await OpenAccountMenu();

        await Expect(TimeZoneField).ToContainTextAsync("Tokyo");

        await ReloadTheViewOnceSaved("Tokyo");
        await OpenAccountMenu();

        await Expect(TimeZoneField).ToContainTextAsync("Tokyo");
    }

    //#if (signalR == true || notification == true)
    [TestMethod]
    public async Task TheNotificationsSwitch_Should_TurnThemOnAndStayOnAfterAReload()
    {
        await OpenWorkbench("theme");

        await OpenAccountMenu();

        var turnOff = AccountMenu.GetByRole(AriaRole.Switch, new() { Name = AppStrings.TurnNotificationsOff, Exact = true });
        var turnOn = AccountMenu.GetByRole(AriaRole.Switch, new() { Name = AppStrings.TurnNotificationsOn, Exact = true });

        await Expect(turnOn).Not.ToBeCheckedAsync();

        await Press(turnOn);

        await Expect(turnOff).ToBeCheckedAsync();

        await Press(MenuItem(AppStrings.Notifications));

        await Expect(turnOn).Not.ToBeCheckedAsync();

        await Press(MenuItem(AppStrings.Notifications));

        await Expect(turnOff).ToBeCheckedAsync();

        await ReloadTheViewOnceSaved("\"NotificationsEnabled\":\"true\"");
        await OpenAccountMenu();

        await Expect(turnOff).ToBeCheckedAsync();
    }
    //#endif

    [TestMethod]
    public async Task TheThemeSwitch_Should_GoBothWays()
    {
        await OpenWorkbench("theme");

        await OpenAccountMenu();

        await Press(AccountMenu.GetByRole(AriaRole.Switch, new() { Name = AppStrings.SwitchToDarkThemeTitle, Exact = true }));

        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(MenuItem(AppStrings.Dark)).ToBeVisibleAsync();

        await Press(AccountMenu.GetByRole(AriaRole.Switch, new() { Name = AppStrings.SwitchToLightThemeTitle, Exact = true }));

        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(MenuItem(AppStrings.Light)).ToBeVisibleAsync();
        await Expect(Page).Not.ToHaveURLAsync(new Regex("theme=dark"));
    }

    [TestMethod]
    public async Task AnAccent_Should_ChangeTheViewsColorStayAfterAReloadAndGiveWayToTheToolsAccent()
    {
        await OpenWorkbench("theme");

        var original = await PrimaryColor();

        await OpenAccountMenu();

        var swatches = AccountMenu.Locator(".accent-color-switcher").GetByRole(AriaRole.Button);

        await Expect(swatches.First).ToHaveAttributeAsync("aria-pressed", "true");

        await Press(swatches.Nth(1));

        await Expect(swatches.Nth(1)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(swatches.First).ToHaveAttributeAsync("aria-pressed", "false");

        var picked = await WorkbenchTestReviewer.WaitFor(PrimaryColor, primary => primary != original);

        // The first swatch still shows the color it gives back.
        Assert.AreEqual("the app's own", await swatches.First.EvaluateAsync<string>("""
            swatch => {
                const shown = getComputedStyle(swatch).getPropertyValue('--bit-acs-ntr').trim();
                const own = getComputedStyle(document.documentElement).getPropertyValue('--app-brand-color').trim();
                return shown === own ? "the app's own" : `${shown} instead of ${own}`;
            }
            """));

        await ReloadTheViewOnceSaved("\"accent\":\"#");

        await WorkbenchTestReviewer.WaitFor(PrimaryColor, primary => primary == picked);

        var accents = Tools.Locator("div.accents button[role='radio']");

        await OpenTools();
        await Press(accents.Nth(2));
        await CloseTools();

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?accent=[0-9a-f]{6}$"));
        await WaitForViews();
        await WorkbenchTestReviewer.WaitFor(PrimaryColor, primary => primary != original && primary != picked);

        await OpenTools();
        await Press(accents.First);
        await CloseTools();

        await Expect(Page).Not.ToHaveURLAsync(new Regex("accent="));
        await WaitForViews();
        await WorkbenchTestReviewer.WaitFor(PrimaryColor, primary => primary == picked);

        await OpenAccountMenu();

        await Expect(swatches.Nth(1)).ToHaveAttributeAsync("aria-pressed", "true");

        await Press(swatches.First);

        await Expect(swatches.First).ToHaveAttributeAsync("aria-pressed", "true");
        await WorkbenchTestReviewer.WaitFor(PrimaryColor, primary => primary == original);
    }
}
