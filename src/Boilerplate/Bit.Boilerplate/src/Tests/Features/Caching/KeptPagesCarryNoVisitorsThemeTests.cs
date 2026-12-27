using Bit.BlazorUI;

namespace Boilerplate.Tests.Features.Caching;

/// <summary>
/// A page the server or the CDN keeps goes to every visitor, so it carries nobody's theme, theme pair or accent color: the script in
/// the head sets each visitor's own look before Blazor starts, and stores nothing for one who never picked any.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class KeptPagesCarryNoVisitorsThemeTests : AppPageTest
{
    public override BrowserNewContextOptions ContextOptions()
    {
        var options = base.ContextOptions();

        options.ColorScheme = ColorScheme.Light;

        return options;
    }

    [TestMethod]
    public async Task KeptPagesCarryNoVisitorsTheme()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["ResponseCaching:EnableOutputCaching"] = "true";
            configuration["ResponseCaching:EnableCdnEdgeCaching"] = "true";
        }).Start(TestContext.CancellationToken);

        var url = new Uri(server.WebAppAddress, $"{(CultureInfoManager.InvariantGlobalization ? "" : $"/{CultureInfoManager.DefaultCulture.Name}")}{PageUrls.Terms}").ToString();

        // The visitor whose request fills the cache picked the dark theme and an accent color before.
        using var httpClient = new HttpClient(new HttpClientHandler { UseCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Cookie", $"{BitThemeCookie.PreferenceCookieName}={AppThemePresets.Dark}; {BitThemeCookie.PairCookieName}=dark; {BitAccentColorNames.CookieName}={BitAccentColorSwitcher.DefaultAccents[1].Color.TrimStart('#')}");
        using var kept = await httpClient.SendAsync(request, TestContext.CancellationToken);
        var html = await kept.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.IsNotNull(kept.Headers.CacheControl?.SharedMaxAge, "The page under test is one every visitor gets.");
        var root = Regex.Match(html, "<html[^>]*>").Value;
        Assert.DoesNotContain(" bit-theme=", root, "The kept page names a theme.");
        Assert.DoesNotContain($"<style id=\"{BitAccentColorNames.StyleElementId}\"", html, "The kept page has an accent color.");

        // The next one, on a light system, never picked anything.
        await Page.GotoAsync(url, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.AreEqual(AppThemePresets.Light, await AppliedTheme(Page), "The theme before Blazor starts.");
        await Page.WaitForBlazorInteractive();
        Assert.AreEqual(AppThemePresets.Light, await AppliedTheme(Page), "The theme once the app runs.");
        Assert.IsNull(await Page.EvaluateAsync<string?>("() => localStorage.getItem('bit-current-theme')"), "A theme nobody picked is stored.");

        // One who did gets it on the same copy.
        await Page.EvaluateAsync("theme => BitBlazorUI.Theme.set(theme)", AppThemePresets.Dark);
        await Page.GotoAsync(url, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        Assert.AreEqual(AppThemePresets.Dark, await AppliedTheme(Page), "The visitor's own theme before Blazor starts.");
    }

    private static Task<string?> AppliedTheme(IPage page) => page.EvaluateAsync<string?>("() => document.documentElement.getAttribute('bit-theme')");
}
