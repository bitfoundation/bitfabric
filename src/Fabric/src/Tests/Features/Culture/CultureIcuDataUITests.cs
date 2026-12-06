using System.Globalization;
using System.Collections.Concurrent;
using Bit.Fabric.Tests.Features.Layout;

namespace Bit.Fabric.Tests.Features.Culture;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class CultureIcuDataUITests : AppPageTest
{
    /// <summary>
    /// Blazor WebAssembly downloads only the ICU data of the culture the app starts in (See <c>CultureService.IsCultureDataLoaded</c>):
    /// <list type="number">
    /// <item>Open the home page in English: the browser downloads icudt_EFIGS.dat, the data of English, French, Italian, German and Spanish, and no other.</item>
    /// <item>Pick Persian, which that data doesn't have: the app reloads into icudt_no_CJK.dat and turns right-to-left, which only Persian's own ICU data tells it to.</item>
    /// </list>
    /// It runs in Blazor WebAssembly mode without prerendering, so the direction comes from the app's own culture data rather than from the server's html.
    /// </summary>
    [TestMethod]
    public async Task ChangingCulture_Should_DownloadOnlyTheIcuDataOfTheCulture()
    {
        await using var server = new AppTestServer(Context);

        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly);
            configuration["WebAppRender:PrerenderEnabled"] = "false";
        }).Start(TestContext.CancellationToken);

        ConcurrentBag<string> icuDataFiles = [];
        Context.Request += (_, request) =>
        {
            var fileName = new Uri(request.Url).Segments.Last();
            if (fileName.StartsWith("icudt", StringComparison.Ordinal))
                icuDataFiles.Add(fileName);
        };

        await Page.GotoAsync(new Uri(server.WebAppAddress, "/en-US/").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        Assert.IsNotEmpty(icuDataFiles);
        Assert.IsTrue(icuDataFiles.All(file => file.StartsWith("icudt_EFIGS.", StringComparison.Ordinal)), string.Join(", ", icuDataFiles));

        await AppShellPage.OpenAccountMenu(Page, AppStrings.AccountMenuTitle);
        await AppShellPage.AccountMenu(Page).GetByRole(AriaRole.Button, new() { Name = AppStrings.Language }).ClickAsync();
        await AppShellPage.AccountMenu(Page).GetByText("فارسی", new() { Exact = true }).ClickAsync();

        var persian = CultureInfo.GetCultureInfo("fa-IR");
        await Expect(AppShellPage.Section(Page, AppStrings.ResourceManager.GetString(nameof(AppStrings.AppMenuCompany), persian)!)).ToBeVisibleAsync();

        var html = Page.Locator("html");
        await Expect(html).ToHaveAttributeAsync("lang", "fa-IR");
        await Expect(html).ToHaveAttributeAsync("dir", "rtl");
        Assert.Contains(file => file.StartsWith("icudt_no_CJK.", StringComparison.Ordinal), icuDataFiles, string.Join(", ", icuDataFiles));
    }
}
