namespace Bit.Fabric.E2ETests.Features.Preferences;

/// <summary>
/// The language and the theme picked from the account menu are kept by the app - a cookie and localStorage on the web,
/// the app's own storage on Windows and Android - and are still there when it comes back. Persian, so the switch shows
/// in the page's direction too.
/// </summary>
public abstract partial class LanguageAndThemeTestsBase : AppTestBase
{
    private static readonly CultureInfo picked = CultureInfoManager.GetCultureInfo("fa-IR")!;

    /// <summary>The app back again with what it kept: a reload on the web, a restart of a native app.</summary>
    protected abstract Task<IPage> Reopen(IPage page);

    /// <summary>Picked on the About page, whose header has the account menu that the sign-in page the app starts on lacks (See StartPage).</summary>
    [TestMethod]
    public virtual async Task TheLanguageAndThemePicked_Should_StayWhenTheAppComesBack()
    {
        var page = await OpenApp();
        await WaitUntilInteractive(page);
        await GoToWhenInteractive(page, PageUrls.About);

        var dark = await IsDark(page);
        await ClickAppMenuItem(page, dark ? AppStrings.Light : AppStrings.Dark, AriaRole.Radio);
        await ExpectTheme(page, dark: !dark);

        await ClickAppMenuItem(page, AppStrings.Language);
        await page.GetByText(CultureInfoManager.SupportedCultures.Single(supported => supported.Culture.Name == picked.Name).DisplayName, new() { Exact = true }).ClickAsync();
        await ExpectCulture(page, picked);

        // Android's WebView writes localStorage to disk lazily, and a user closing the app gives it the time.
        await Task.Delay(TimeSpan.FromSeconds(5));

        page = await Reopen(page);
        await WaitUntilInteractive(page);

        await ExpectCulture(page, picked);
        await ExpectTheme(page, dark: !dark);
    }

    private static async Task ExpectCulture(IPage page, CultureInfo culture)
    {
        var html = page.Locator("html");

        await Assertions.Expect(html).ToHaveAttributeAsync("lang", culture.Name);
        await Assertions.Expect(html).ToHaveAttributeAsync("dir", new Regex(culture.TextInfo.IsRightToLeft ? "^rtl$" : "^ltr$", RegexOptions.IgnoreCase));
    }

    private static async Task ExpectTheme(IPage page, bool dark)
        => await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("bit-theme", ThemeName(dark));

    private static async Task<bool> IsDark(IPage page)
        => ThemeName(dark: true).IsMatch(await page.Locator("html").GetAttributeAsync("bit-theme") ?? "");

    private static Regex ThemeName(bool dark) => dark ? DarkThemeName() : LightThemeName();

    [GeneratedRegex("dark$", RegexOptions.IgnoreCase)]
    private static partial Regex DarkThemeName();

    [GeneratedRegex("light$", RegexOptions.IgnoreCase)]
    private static partial Regex LightThemeName();
}
