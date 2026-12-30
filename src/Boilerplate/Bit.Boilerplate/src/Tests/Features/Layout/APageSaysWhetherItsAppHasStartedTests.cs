//+:cnd:noEmit
using System.Collections.Concurrent;

namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// The page the server drew looks ready before the app behind it runs. Until then it says so, and with a Reload that the app
/// couldn't start (See AppStartIndicator.razor).
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class APageSaysWhetherItsAppHasStartedTests : AppPageTest
{
    [TestMethod]
    [DataRow(nameof(BlazorWebAppMode.BlazorServer))]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly))]
    public async Task APage_Should_SayThatItsAppIsStarting(string blazorMode)
    {
        await using var server = await StartServer(blazorMode);
        var arrival = new TaskCompletionSource();
        await Page.RouteAsync(new Regex(@"/_blazor/negotiate|/_framework/dotnet\."), async route =>
        {
            await arrival.Task;
            await route.ContinueAsync();
        });

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());
        await Expect(Page.GetByText(AppStrings.GettingPageReady)).ToBeVisibleAsync();

        arrival.SetResult();
        await Page.WaitForBlazorInteractive();
        await Expect(Page.GetByText(AppStrings.GettingPageReady)).ToBeHiddenAsync();
        // Blazor adds what comes at the page's end before this element, and throws when it is gone.
        await Expect(Page.Locator("#app-starting")).ToBeAttachedAsync();
    }

    [TestMethod]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly), @"/_framework/dotnet\.native\.")]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly), @"/bit-butil\.js")]
    [DataRow(nameof(BlazorWebAppMode.BlazorServer), @"/bit\.blazor\.web\.es2019\.js")]
    public async Task AnAppThatCantStart_Should_OfferAReload(string blazorMode, string missingFile)
    {
        await using var server = await StartServer(blazorMode);
        await Page.RouteAsync(new Regex(missingFile), route => route.FulfillAsync(new() { Status = 503 }));

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());
        var card = Page.Locator("#app-starting");
        await Expect(card.GetByText(AppStrings.SomethingWentWrong)).ToBeVisibleAsync();
        await Expect(card.GetByText(AppStrings.GettingPageReady)).ToBeHiddenAsync();

        await Page.UnrouteAllAsync();
        await card.GetByRole(AriaRole.Button).ClickAsync();
        await Page.WaitForBlazorInteractive();
        await Expect(card).ToBeHiddenAsync();
    }

    /// <summary>Without its script the app would start only to put errors over what the server drew.</summary>
    [TestMethod]
    [DataRow(nameof(BlazorWebAppMode.BlazorServer))]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly))]
    public async Task AnAppWithoutItsScript_Should_NotStart(string blazorMode)
    {
        await using var server = await StartServer(blazorMode);
        await Page.RouteAsync(new Regex(@"/scripts/app\.js"), route => route.FulfillAsync(new() { Status = 503 }));
        var starts = WatchStarts();

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());
        await Expect(Page.Locator("#app-starting").GetByText(AppStrings.SomethingWentWrong)).ToBeVisibleAsync();

        await Page.EvaluateAsync("Blazor.start()");
        Assert.IsEmpty(starts);
    }

    //#if (framework == 'net11.0')
    /// <summary>A browser as old as Safari 17, which lacks what .NET's WebAssembly runtime needs. Blazor Server would run it.</summary>
    [TestMethod]
    public async Task ABrowserTooOldForWebAssembly_Should_ReadThatItIs()
    {
        await using var server = await StartServer(nameof(BlazorWebAppMode.BlazorWebAssembly));
        await Page.AddInitScriptAsync("WebAssembly.validate = () => false;");
        var starts = WatchStarts();

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());
        var card = Page.Locator("#app-starting");
        await Expect(card.GetByText(AppStrings.BrowserTooOld)).ToBeVisibleAsync();
        await Expect(card.GetByRole(AriaRole.Button)).ToBeHiddenAsync();
        Assert.IsEmpty(starts);
    }
    //#endif

    private ConcurrentBag<string> WatchStarts()
    {
        ConcurrentBag<string> starts = [];
        Page.Request += (_, request) =>
        {
            if (Regex.IsMatch(request.Url, @"/_blazor/negotiate|/_framework/dotnet\.")) starts.Add(request.Url);
        };
        return starts;
    }

    private async Task<AppTestServer> StartServer(string blazorMode)
    {
        var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = blazorMode;
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);
        return server;
    }
}
