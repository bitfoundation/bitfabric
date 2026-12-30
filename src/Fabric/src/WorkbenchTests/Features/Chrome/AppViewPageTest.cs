namespace Bit.Fabric.WorkbenchTests.Features.Chrome;

/// <summary>What the tests of the app inside a view share: its top bar, account menu, a narrow view's menu, sign-in dialog and snack bars.</summary>
public abstract class AppViewPageTest : WorkbenchPageTest
{
    protected ILocator Header => View().Locator("header.top-bar");

    /// <summary>The title under the bar, which the app's own pages have and the site's don't.</summary>
    protected ILocator PageTitle => View().Locator(".page-title").GetByRole(AriaRole.Heading, new() { Level = 1 });

    /// <summary>The account menu's button, named after the signed-in user and their team, or after the menu when signed out.</summary>
    protected ILocator AccountButton(string name) => Header.GetByRole(AriaRole.Button, new() { NameRegex = new($"^{Regex.Escape(name)}(, .+)?$") });

    protected ILocator AccountMenu => View().Locator(".app-menu-card");

    /// <summary>An entry of the account menu: a button, or a link when it opens a page.</summary>
    protected ILocator MenuItem(string name) => AccountMenu.GetByRole(AriaRole.Button, new() { Name = name, Exact = true }).Or(AccountMenu.GetByRole(AriaRole.Link, new() { Name = name, Exact = true }));

    /// <summary>Another account of the device in the account menu, which shows its email under its name.</summary>
    protected ILocator OtherAccount(string name) => AccountMenu.Locator(".account-button").Filter(new() { HasText = name });

    /// <summary>The bar's sections in a wide view, which a narrow one keeps in a sheet behind the menu's button.</summary>
    protected ILocator BarSection(string name) => Header.Locator("nav.sections").GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    protected ILocator MenuButton => Header.GetByRole(AriaRole.Button, new() { Name = AppStrings.OpenNavigationMenuTitle, Exact = true });

    protected ILocator Sheet => View().Locator(".sheet");

    /// <summary>A section or a page in the sheet by its name, which the card's own name goes on from with a line on what it gives.</summary>
    protected ILocator SheetCard(string name) => Sheet.GetByRole(AriaRole.Button).Or(Sheet.GetByRole(AriaRole.Link)).Filter(new() { Has = View().GetByText(name, new() { Exact = true }) });

    protected ILocator BottomBar => View().Locator(".app-bottom-bar");

    protected ILocator SignInTools => Tools.Locator("div.sign-in");

    protected ILocator UserPicker => SignInTools.GetByRole(AriaRole.Combobox);

    /// <summary>The app's own sign-in dialog, by the email field of its panel.</summary>
    protected ILocator SignInDialog => View().GetByRole(AriaRole.Dialog).GetByPlaceholder(AppStrings.EmailPlaceholder);

    /// <summary>Waits until the view has moved to this page of the catalog, and the shell's address with it.</summary>
    protected async Task ExpectTheViewOn(string pageKey)
    {
        await Expect(Page).ToHaveURLAsync(new Regex($"/pages/{pageKey}([?#]|$)"));
        await WorkbenchTestReviewer.WaitFor(() => Task.FromResult(Page.Frames.Any(frame => Regex.IsMatch(frame.Url, $"/preview/{pageKey}([?#]|$)"))), isThere => isThere);
        await WaitForViews();
    }

    /// <summary>A message on the view's snack bar.</summary>
    protected ILocator Snack(string text) => View().Locator(".bit-snb-ttl", new() { HasText = text }).First;

    protected async Task OpenAccountMenu()
    {
        await Press(Header.Locator(".persona").First);
        await Expect(AccountMenu).ToBeInViewportAsync();
    }

    /// <summary>Waits until the account menu has closed: once opened, it stays in the page out of sight.</summary>
    protected Task ExpectTheAccountMenuClosed() => Expect(Header.GetByRole(AriaRole.Button, new() { Expanded = true })).ToHaveCountAsync(0);

    /// <summary>Waits until the app started over, as it does in another tenant or time zone: its menu isn't there until it's opened again.</summary>
    protected Task ExpectTheAppStartedOver() => Expect(AccountMenu).ToHaveCountAsync(0);

    /// <summary>Closes the account menu by pressing beside it, on the overlay it draws over the page.</summary>
    protected async Task CloseAccountMenu()
    {
        var overlay = View().Locator(".bit-drm-ovl").Filter(new() { Visible = true });
        var beside = new Position { X = 5, Y = 300 };

        if (IsPhone)
        {
            await overlay.TapAsync(new() { Position = beside });
        }
        else
        {
            await overlay.ClickAsync(new() { Position = beside });
        }

        await ExpectTheAccountMenuClosed();
    }

    /// <summary>Opens a narrow view's menu, a card per section, and a section's pages in it when one is named.</summary>
    protected async Task OpenSheet(string? section = null)
    {
        await Press(MenuButton);
        await Expect(SheetCard(AppStrings.AppMenuProduct)).ToBeInViewportAsync();

        if (section is null)
            return;

        await Press(SheetCard(section));
        await Expect(Sheet.GetByRole(AriaRole.Heading, new() { Name = section, Exact = true })).ToBeInViewportAsync();
    }

    /// <summary>Presses a button of the tools, which a phone keeps in its panel.</summary>
    protected async Task PressInTheTools(string name)
    {
        await OpenTools();
        await Press(Tools.GetByRole(AriaRole.Button, new() { Name = name, Exact = true }));
        await CloseTools();
    }

    /// <summary>Picks a demo user in the tools' user picker.</summary>
    protected async Task PickUser(string name)
    {
        await Press(UserPicker);
        await Press(Page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex($"^{Regex.Escape(name)} ") }));
    }

    protected async Task ReloadTheView()
    {
        await Page.ReloadAsync();
        await WaitForViews();
    }

    /// <summary>Reloads once the view has saved this part of its stores' JSON, as a change reaches the browser's storage a moment after the page shows it.</summary>
    protected async Task ReloadTheViewOnceSaved(string saved)
    {
        await WaitUntilSaved(saved);
        await ReloadTheView();
    }

    /// <summary>Waits until the view has saved this part of its stores' JSON.</summary>
    protected new Task WaitUntilSaved(string saved) => WaitUntilSaved(state => state.Contains(saved, StringComparison.Ordinal));

    /// <summary>Waits until the view's stores' JSON, as saved, passes the check, such as no longer naming what was removed.</summary>
    protected Task WaitUntilSaved(Func<string, bool> check) => WorkbenchTestReviewer.WaitFor(ReadTheViewsSavedState, check);

    private Task<string> ReadTheViewsSavedState() => View().Locator("html").EvaluateAsync<string>("""
        () => new Promise((resolve, reject) => {
            const opening = indexedDB.open('bit-workbench');
            opening.onerror = () => resolve('');
            // Looking before the app has made the database doesn't make an empty one in its place.
            opening.onupgradeneeded = () => opening.transaction.abort();
            opening.onsuccess = () => {
                const reading = opening.result.transaction('state').objectStore('state').getAll();
                reading.onerror = () => reject(reading.error);
                reading.onsuccess = () => {
                    opening.result.close();
                    resolve(reading.result.join());
                };
            };
        })
        """);

    /// <summary>The app's text in another language, as <see cref="WorkbenchPageTest.InCulture"/> does for the Workbench's.</summary>
    protected static string AppInCulture(string culture, string key) => AppStrings.ResourceManager.GetString(key, CultureInfo.GetCultureInfo(culture))!;
}
