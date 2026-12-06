using System.Collections.Concurrent;
using Microsoft.AspNetCore.Localization;

namespace Boilerplate.Tests.Features.Culture;

[TestClass, TestCategory("UITest"), TestCategory("Localization"), Retry(2)]
public class AppStartsInItsCultureTests : AppPageTest
{
    /// <summary>
    /// Blazor WebAssembly downloads only the ICU data of the culture the app starts in (See CultureService.IsCultureDataLoaded),
    /// megabytes less on a visitor's first load than all of it. Opened in the default culture, the browser downloads that
    /// culture's data and no other; a culture picked outside it reloads the app into its own data, without which the page
    /// formats dates and numbers and sets its direction wrong; and a culture cookie the startup script can't decode no
    /// longer keeps the app on its loading screen. It runs WebAssembly without prerendering, so the page's language and
    /// direction come from the app's own culture data rather than the server's html.
    /// </summary>
    [TestMethod]
    public async Task AppStartsInItsCulture()
    {
        if (CultureInfoManager.InvariantGlobalization)
        {
            Assert.Inconclusive("An invariant globalization build loads no ICU data and runs in one language.");
        }

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly);
            configuration["WebAppRender:PrerenderEnabled"] = "false";
        }).Start(TestContext.CancellationToken);

        ConcurrentQueue<string> icuDataFiles = [];
        Context.Request += (_, request) =>
        {
            var fileName = new Uri(request.Url).Segments.Last();
            if (fileName.StartsWith("icudt", StringComparison.Ordinal))
                icuDataFiles.Enqueue(fileName);
        };

        var defaultCulture = CultureInfoManager.DefaultCulture;

        await Page.GotoAsync(new Uri(server.WebAppAddress, $"/{defaultCulture.Name}/").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        Assert.IsNotEmpty(icuDataFiles, "The app started without any ICU data.");
        Assert.IsTrue(icuDataFiles.All(file => file.StartsWith(IcuDataOf(defaultCulture), StringComparison.Ordinal)),
            $"Opened in {defaultCulture.Name}, the browser downloaded {string.Join(", ", icuDataFiles)} rather than only its own data.");

        // Right to left where the app has one, so the switch shows in the page's direction too.
        var otherCulture = CultureInfoManager.SupportedCultures.Select(supported => supported.Culture)
            .Where(culture => IcuDataOf(culture) != IcuDataOf(defaultCulture))
            .OrderByDescending(culture => culture.TextInfo.IsRightToLeft).FirstOrDefault();

        if (otherCulture is not null)
        {
            await AppMenuUtils.ClickItem(Page, Localized(nameof(AppStrings.Language), defaultCulture));
            await Page.GetByText(CultureInfoManager.SupportedCultures.Single(supported => supported.Culture.Name == otherCulture.Name).DisplayName, new() { Exact = true }).ClickAsync();

            await Expect(Page.GetByText(Localized(nameof(AppStrings.HomeMessage), otherCulture))).ToBeVisibleAsync();
            if (otherCulture.TextInfo.IsRightToLeft)
            {
                await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", new Regex("^rtl$", RegexOptions.IgnoreCase));
            }
            Assert.Contains(file => file.StartsWith(IcuDataOf(otherCulture), StringComparison.Ordinal), icuDataFiles,
                $"{otherCulture.Name} runs without its own ICU data: {string.Join(", ", icuDataFiles)}.");
        }

        // A cookie whose value isn't valid percent-encoding, as another app on the same domain may leave, on the installed
        // app's shell, whose address names no culture, so the cookie is all the startup script has to go by.
        await Context.AddCookiesAsync([new() { Name = CookieRequestCultureProvider.DefaultCookieName, Value = "c%3Den-US%7Cuic%3D%E0%A4%A", Url = server.WebAppAddress.ToString() }]);
        await Page.GotoAsync(new Uri(server.WebAppAddress, "/?no-prerender=true").ToString());
        await Page.WaitForBlazorInteractive();

        var startedIn = CultureInfo.GetCultureInfo(await Page.Locator("html").GetAttributeAsync("lang") ?? defaultCulture.Name);
        await Expect(Page.GetByText(Localized(nameof(AppStrings.HomeMessage), startedIn))).ToBeVisibleAsync();
    }

    /// <summary>The ICU data file the .NET WebAssembly runtime keeps a culture in.</summary>
    private static string IcuDataOf(CultureInfo culture) => culture.TwoLetterISOLanguageName switch
    {
        "en" or "fr" or "it" or "de" or "es" => "icudt_EFIGS.",
        "zh" or "ja" or "ko" => "icudt_CJK.",
        _ => "icudt_no_CJK."
    };

    private static string Localized(string key, CultureInfo culture) => AppStrings.ResourceManager.GetString(key, culture)!;
}
