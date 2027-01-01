namespace Bit.Fabric.WorkbenchTests.Features.Chrome;

/// <summary>The app's account menu in a view: the accounts, signing in and out, the tenant, time zone and notifications, which change the view instead of calling a server.</summary>
[TestClass, TestCategory("UITest")]
public class AccountUITests : AppViewPageTest
{
    private static string DefaultLanguage => CultureInfoManager.SupportedCultures.First(sc => sc.Culture.Name == CultureInfoManager.DefaultCulture.Name).DisplayName;

    private ILocator TimeZoneField => AccountMenu.GetByRole(AriaRole.Combobox, new() { Name = AppStrings.TimeZone, Exact = true });

    private ILocator TimeZoneSearch => View().GetByRole(AriaRole.Combobox, new() { Name = AppStrings.FindTimeZone, Exact = true });

    /// <summary>The team the view is in, over the list of those it can switch to.</summary>
    private ILocator CurrentTenant(string name) => AccountMenu.Locator(".menu-row", new() { HasText = name }).Filter(new() { Has = View().GetByTitle(AppStrings.CurrentTenant) });

    private ILocator ThemeChoice(string name) => AccountMenu.GetByRole(AriaRole.Radio, new() { Name = name, Exact = true });

    private ILocator FullName => View().GetByRole(AriaRole.Textbox, new() { Name = AppStrings.FullName, Exact = true });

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
        await OpenWorkbench("theme");

        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.Edit));

        await ExpectTheAccountMenuClosed();
        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.SettingsTitle);
        await Expect(FullName).ToHaveValueAsync(WorkbenchStrings.DemoUserYas);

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
    public async Task ASignedOutMenu_Should_OfferSigningInAndOpenTheAppsSignInDialog()
    {
        await OpenWorkbench("theme", "?auth=signedout");

        await OpenAccountMenu();

        foreach (var name in new[] { AppStrings.SignIn, AppStrings.Language })
        {
            await Expect(MenuItem(name)).ToBeVisibleAsync();
        }

        foreach (var name in new[] { AppStrings.SignOut, AppStrings.AddAnotherAccount, AppStrings.ProfileTitle, AppStrings.Tenant })
        {
            await Expect(MenuItem(name)).ToHaveCountAsync(0);
        }

        await Press(MenuItem(AppStrings.SignIn));

        await ExpectTheAccountMenuClosed();
        await Expect(SignInDialog).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task SignOut_Should_BeReachedInAWindowShorterThanTheMenu()
    {
        var signOut = Page.Locator(".app-menu-card").GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true });

        await Page.SetViewportSizeAsync(1280, 500);
        await OpenPreview("theme");
        await Press(Page.Locator("header .persona").First);
        await signOut.ScrollIntoViewIfNeededAsync();

        await Expect(signOut).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [TestMethod]
    public async Task SignInInAPreviewAlone_Should_OpenTheAppsSignInDialog()
    {
        await OpenPreview("theme", "?auth=signedout");

        await Press(Page.Locator("header .persona").First);
        await Press(Page.Locator(".app-menu-card").GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true }));

        await Expect(Page.GetByRole(AriaRole.Dialog).GetByPlaceholder(AppStrings.EmailPlaceholder)).ToBeVisibleAsync();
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

    [TestMethod]
    public async Task ATenant_Should_BePickedFromItsListShowUnderTheUsersNameAndStayAfterAReload()
    {
        await OpenWorkbench("theme", "?device=desktop-1536");

        var current = Header.Locator(".current-tenant");

        await Expect(current).ToBeVisibleAsync();
        await Expect(current).ToHaveTextAsync(WorkbenchStrings.DemoTenantStore);

        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.Tenant));

        var tenants = AccountMenu.GetByRole(AriaRole.List, new() { Name = AppStrings.YourTenants, Exact = true });

        await Expect(CurrentTenant(WorkbenchStrings.DemoTenantStore)).ToBeVisibleAsync();
        await Expect(tenants.GetByRole(AriaRole.Button)).ToHaveCountAsync(WorkbenchDemoUsers.TenantKeys.Count - 1);
        await Expect(MenuItem(AppStrings.SignOut)).ToHaveCountAsync(0);

        await Press(MenuItem(AppStrings.SwitchTenant));

        await Expect(tenants).ToHaveCountAsync(0);
        await Expect(MenuItem(AppStrings.SignOut)).ToBeVisibleAsync();

        await Press(MenuItem(AppStrings.Tenant));
        await Press(tenants.GetByText(WorkbenchStrings.DemoTenantHeadOffice, new() { Exact = true }));

        await ExpectTheAppStartedOver();
        await Expect(current).ToHaveTextAsync(WorkbenchStrings.DemoTenantHeadOffice);

        await ReloadTheViewOnceSaved("\"tenant\":");

        await Expect(current).ToHaveTextAsync(WorkbenchStrings.DemoTenantHeadOffice);

        await OpenAccountMenu();
        await Press(MenuItem(AppStrings.Tenant));

        await Expect(CurrentTenant(WorkbenchStrings.DemoTenantHeadOffice)).ToBeVisibleAsync();

        await Press(MenuItem(AppStrings.ManageMyTenants));

        await ExpectTheViewOn("my-tenants");
    }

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

    [TestMethod]
    public async Task TheNotificationsSwitch_Should_TurnThemOnAndStayOnAfterAReload()
    {
        await OpenWorkbench("theme");

        await OpenAccountMenu();

        var notifications = AccountMenu.GetByRole(AriaRole.Switch, new() { Name = AppStrings.Notifications, Exact = true });

        await Expect(notifications).Not.ToBeCheckedAsync();

        await Press(notifications);

        await Expect(notifications).ToBeCheckedAsync();

        await Press(AccountMenu.GetByText(AppStrings.Notifications, new() { Exact = true }));

        await Expect(notifications).Not.ToBeCheckedAsync();

        await Press(notifications);

        await Expect(notifications).ToBeCheckedAsync();

        await ReloadTheViewOnceSaved("\"NotificationsEnabled\":\"true\"");
        await OpenAccountMenu();

        await Expect(notifications).ToBeCheckedAsync();
    }

    [TestMethod]
    public async Task TheThemeRow_Should_GoBothWays()
    {
        await OpenWorkbench("theme");

        await OpenAccountMenu();

        await Press(ThemeChoice(AppStrings.Dark));

        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(ThemeChoice(AppStrings.Dark)).ToBeCheckedAsync();

        await Press(ThemeChoice(AppStrings.Light));

        await Expect(View().Locator("html")).Not.ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(ThemeChoice(AppStrings.Light)).ToBeCheckedAsync();
        await Expect(Page).Not.ToHaveURLAsync(new Regex("theme=dark"));
    }
}
