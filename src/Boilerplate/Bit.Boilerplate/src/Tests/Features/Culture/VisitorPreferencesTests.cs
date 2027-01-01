//+:cnd:noEmit
using Microsoft.AspNetCore.Localization;

namespace Boilerplate.Tests.Features.Culture;

[TestClass, TestCategory("UITest"), TestCategory("Localization"), Retry(2)]
public class VisitorPreferencesTests : AppPageTest
{
    private const string BrowserTimeZone = "Europe/Amsterdam";

    /// <summary>The browser's language: neither the default nor right to left, so a page in it can only have come from the browser.</summary>
    private static readonly CultureInfo? browserCulture = CultureInfoManager.SupportedCultures.Select(supported => supported.Culture)
        .FirstOrDefault(culture => culture.Name != CultureInfoManager.DefaultCulture.Name && culture.TextInfo.IsRightToLeft is false);

    /// <summary>The one the visitor picks: right to left where the app has one, so the switch shows in the page's direction too.</summary>
    private static readonly CultureInfo? pickedCulture = CultureInfoManager.SupportedCultures.Select(supported => supported.Culture)
        .Where(culture => culture.Name != CultureInfoManager.DefaultCulture.Name && culture.Name != browserCulture?.Name)
        .OrderByDescending(culture => culture.TextInfo.IsRightToLeft).FirstOrDefault();

    /// <summary>A Dutch browser in Amsterdam on a dark system: none of them the app's default.</summary>
    public override BrowserNewContextOptions ContextOptions()
    {
        var options = base.ContextOptions();

        options.Locale = browserCulture?.Name;
        options.TimezoneId = BrowserTimeZone;
        options.ColorScheme = ColorScheme.Dark;

        return options;
    }

    /// <summary>
    /// A visitor gets the app in her language - the one she picked, else her browser's, else the default - from any link,
    /// and nothing but a page is redirected for it; that redirect is never cached, or every later visitor gets the first
    /// one's language. Her browser's language, time zone and dark system are picked up on her first visit; what she picks
    /// in the app menu - a language, a time zone, the theme, an accent color - shows at once and is still there after a
    /// reload, the picked language outranking the browser's even on a link that names none.
    /// </summary>
    [TestMethod]
    public async Task VisitorPreferences()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        if (CultureInfoManager.InvariantGlobalization is false)
        {
            // Without the redirect being followed, and without cookies, so each request states exactly its own preference.
            using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { BaseAddress = server.WebAppAddress };
            var defaultCulture = CultureInfoManager.DefaultCulture.Name;

            await AssertRedirectsTo(httpClient, PageUrls.Terms, $"/{defaultCulture}{PageUrls.Terms}");
            await AssertRedirectsTo(httpClient, "/", $"/{defaultCulture}/");

            if (pickedCulture is not null)
            {
                await AssertRedirectsTo(httpClient, PageUrls.Terms, $"/{pickedCulture.Name}{PageUrls.Terms}", cookieCulture: pickedCulture.Name, acceptLanguage: "sv-SE");

                // A browser that names only the language, or another region of it, still gets its language.
                await AssertRedirectsTo(httpClient, PageUrls.Terms, $"/{pickedCulture.Name}{PageUrls.Terms}", acceptLanguage: pickedCulture.TwoLetterISOLanguageName);
                await AssertRedirectsTo(httpClient, PageUrls.Terms, $"/{pickedCulture.Name}{PageUrls.Terms}", acceptLanguage: $"{pickedCulture.TwoLetterISOLanguageName}-ZZ");

                // A shared link that names its language opens in it for everyone, whatever they prefer.
                using var inPlace = await Send(httpClient, $"/{pickedCulture.Name}{PageUrls.Terms}", cookieCulture: defaultCulture, acceptLanguage: "de-DE");
                Assert.AreEqual(HttpStatusCode.OK, inPlace.StatusCode, "A link that names its language is redirected again.");
            }

            using (var redirect = await Send(httpClient, PageUrls.Terms))
            {
                var isNoStore = redirect.Headers.CacheControl?.NoStore is true;
                Assert.IsTrue(isNoStore, "The redirect to a visitor's language can be cached, and then sends everyone to the first visitor's language.");
            }

            // An api call, a file, the service worker's app shell and the jobs dashboard aren't pages: redirected, they break.
            using (var sitemap = await Send(httpClient, "/sitemap.xml", cookieCulture: pickedCulture?.Name ?? defaultCulture))
            {
                Assert.AreEqual(HttpStatusCode.OK, sitemap.StatusCode, "A file is redirected to a language.");
            }

            using (var appShell = await Send(httpClient, "/?no-prerender=true"))
            {
                Assert.AreEqual(HttpStatusCode.OK, appShell.StatusCode, "The installed app's shell is redirected, which a service worker refuses, so it breaks offline.");
            }
        }

        await Page.GotoAsync(server.WebAppAddress.ToString());
        await Page.WaitForBlazorInteractive();

        var language = browserCulture ?? CultureInfoManager.DefaultCulture;

        if (CultureInfoManager.InvariantGlobalization is false && browserCulture is not null)
        {
            await ExpectCulture(browserCulture);
        }

        // With nothing picked yet, the theme follows the system's.
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark$", RegexOptions.IgnoreCase));

        await AppMenuUtils.ClickItem(Page, Localized(nameof(AppStrings.Dark), language));
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("light$", RegexOptions.IgnoreCase));

        // Not the first swatch: that one is the packaged palette, so picking it looks the same as never picking.
        const string accentSwatch = "Apply the Green accent color";
        var accentBefore = await StoredAccent();
        await AppMenuUtils.ClickItem(Page, accentSwatch);
        await Page.WaitForFunctionAsync("before => localStorage.getItem('bit-accent-color') !== before", accentBefore);
        var pickedAccent = await StoredAccent();

        var tokyo = "Tokyo";
        await AppMenuUtils.ClickItem(Page, callout => callout.GetByRole(AriaRole.Combobox, new() { Name = Localized(nameof(AppStrings.TimeZone), language), Exact = true }));
        await Page.GetByPlaceholder(Localized(nameof(AppStrings.FindTimeZone), language)).FillEnsuringStable(tokyo);
        await Page.GetByRole(AriaRole.Option, new() { Name = tokyo }).First.ClickAsync();
        await Page.WaitForFunctionAsync("zone => localStorage.getItem('time-zone') === zone", "Asia/Tokyo");

        await Page.ReloadAsync();
        await Page.WaitForBlazorInteractive();

        await Expect(Page.Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("light$", RegexOptions.IgnoreCase));
        Assert.AreEqual(pickedAccent, await StoredAccent(), "The picked accent color is lost on a reload.");
        await Expect(Page.Locator("style#bit-accent-css").First).ToBeAttachedAsync();

        await OpenAppMenu();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = accentSwatch })).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Page.Locator(".app-menu-callout").GetByRole(AriaRole.Combobox, new() { Name = Localized(nameof(AppStrings.TimeZone), language), Exact = true }))
            .ToContainTextAsync(tokyo);

        if (CultureInfoManager.InvariantGlobalization || pickedCulture is null)
            return;

        await Page.Keyboard.PressAsync("Escape");
        await AppMenuUtils.ClickItem(Page, Localized(nameof(AppStrings.Language), language));
        await Page.GetByText(CultureInfoManager.SupportedCultures.Single(supported => supported.Culture.Name == pickedCulture.Name).DisplayName, new() { Exact = true }).ClickAsync();
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await ExpectCulture(pickedCulture);
        //#if (module == "Sales")
        await Expect(Page.GetByText(Localized(nameof(AppStrings.StoreHeroMessage), pickedCulture))).ToBeVisibleAsync();
        //#else
        await Expect(Page.GetByText(Localized(nameof(AppStrings.HomeMessage), pickedCulture))).ToBeVisibleAsync();
        //#endif

        await Page.ReloadAsync();
        await Page.WaitForBlazorInteractive();
        await ExpectCulture(pickedCulture);

        // A link in another language opens in its own, and leaves the picked one and its 30 days.
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"/{CultureInfoManager.DefaultCulture.Name}{PageUrls.Terms}").ToString());
        await Page.WaitForBlazorInteractive();
        await ExpectCulture(CultureInfoManager.DefaultCulture);
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var cookie = (await Context.CookiesAsync()).Single(cookie => cookie.Name == CookieRequestCultureProvider.DefaultCookieName);
        Assert.Contains(pickedCulture.Name, cookie.Value, "A link in another language replaces the picked one.");
        Assert.IsGreaterThan(DateTimeOffset.UtcNow.AddDays(29).ToUnixTimeSeconds(), (long)cookie.Expires, "The picked language is forgotten before its 30 days.");

        // A link that names no language: the picked one outranks the browser's.
        await Page.GotoAsync(server.WebAppAddress.ToString());
        await Page.WaitForBlazorInteractive();
        await ExpectCulture(pickedCulture);
    }

    /// <summary>The page's language and direction, and the language in its address.</summary>
    private async Task ExpectCulture(CultureInfo culture)
    {
        await Expect(Page).ToHaveURLAsync(new Regex($"/{Regex.Escape(culture.Name)}(/|$)"));

        var html = Page.Locator("html");
        await Expect(html).ToHaveAttributeAsync("lang", culture.Name);

        // As HTML reads it: the server renders "rtl", the client writes "Rtl".
        var rtl = new Regex("^rtl$", RegexOptions.IgnoreCase);

        if (culture.TextInfo.IsRightToLeft)
            await Expect(html).ToHaveAttributeAsync("dir", rtl);
        else
            await Expect(html).Not.ToHaveAttributeAsync("dir", rtl);
    }

    /// <summary>Opens the header's app menu, clicking its button until the app says it is open.</summary>
    private async Task OpenAppMenu()
    {
        var menuButton = Page.Locator("header .app-menu .bit-drm-btn").First;
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1);

        while (await menuButton.GetAttributeAsync("aria-expanded") != "true")
        {
            if (DateTimeOffset.UtcNow > deadline)
                throw new TimeoutException("The app menu doesn't open.");

            await menuButton.ClickAsync();
            await Page.WaitForTimeoutAsync(250);
        }
    }

    private Task<string?> StoredAccent() => Page.EvaluateAsync<string?>("() => localStorage.getItem('bit-accent-color')");

    private static string Localized(string key, CultureInfo culture) => AppStrings.ResourceManager.GetString(key, culture)!;

    private Task<HttpResponseMessage> Send(HttpClient httpClient, string path, string? cookieCulture = null, string? acceptLanguage = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);

        if (cookieCulture is not null)
            request.Headers.Add("Cookie", $"{CookieRequestCultureProvider.DefaultCookieName}={Uri.EscapeDataString($"c={cookieCulture}|uic={cookieCulture}")}");

        if (acceptLanguage is not null)
            request.Headers.AcceptLanguage.Add(new(acceptLanguage));

        return httpClient.SendAsync(request, TestContext.CancellationToken);
    }

    private async Task AssertRedirectsTo(HttpClient httpClient, string path, string expectedLocation, string? cookieCulture = null, string? acceptLanguage = null)
    {
        using var response = await Send(httpClient, path, cookieCulture, acceptLanguage);

        Assert.AreEqual(HttpStatusCode.Found, response.StatusCode, $"{path} (cookie {cookieCulture}, browser {acceptLanguage}) isn't sent to a language.");
        Assert.IsNotNull(response.Headers.Location, $"{path} (cookie {cookieCulture}, browser {acceptLanguage}) isn't sent anywhere.");
        Assert.AreEqual(expectedLocation, response.Headers.Location.OriginalString, $"{path} (cookie {cookieCulture}, browser {acceptLanguage}) lands in the wrong language.");
    }
}
