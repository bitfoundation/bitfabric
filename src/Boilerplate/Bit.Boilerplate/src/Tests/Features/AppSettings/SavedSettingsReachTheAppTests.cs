//+:cnd:noEmit
using Boilerplate.Server.Api.Features.AppSettings;
using Boilerplate.Shared.Features.AppSettings;

namespace Boilerplate.Tests.Features.AppSettings;

[TestClass, TestCategory("UITest"), Retry(2)]
public class SavedSettingsReachTheAppTests : AppPageTest
{
    private const string BirthDateAndGender = $"{nameof(SharedSettings.FeatureSwitches)}:{nameof(FeatureSwitches.BirthDateAndGender)}";

    /// <summary>
    /// A switch a global admin turns off on the App settings page shows in the app from its next start, a reload on the
    /// web: the profile stops asking for a birth date and gender. Reset, it asks again, so the value the device stored
    /// for its start doesn't outlive the saved one. In WebAssembly the app reads them from what the page that starts it
    /// stored on the device, and in Blazor Server from the server's own.
    /// </summary>
    // DoNotParallelize: the whole app's values reach every server the tests start meanwhile, in the same database.
    [TestMethod, DoNotParallelize]
    [DataRow(nameof(BlazorWebAppMode.BlazorServer))]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly))]
    public async Task ASavedSettingShowsFromTheAppsNextStart(string blazorMode)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = blazorMode).Start(cancellationToken);

        var admin = await TestUser.Create(server, cancellationToken);
        await using var grant = await TestAccountUtils.GrantGlobalAdmin(server, admin.Id, cancellationToken);
        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, admin.Email, cancellationToken);

        try
        {
            await Expect(await StartOnTheProfile(server)).ToBeVisibleAsync();

            await ChangeOnTheSettingsPage(server, setting => setting.GetByRole(AriaRole.Switch).ClickAsync(), AppStrings.Save);
            await Expect(await StartOnTheProfile(server)).ToHaveCountAsync(0);

            await ChangeOnTheSettingsPage(server, _ => Task.CompletedTask, AppStrings.AppSettingsResetToDefault);
            await Expect(await StartOnTheProfile(server)).ToBeVisibleAsync();
        }
        finally
        {
            await DeleteWholeAppValue(server);
        }
    }

    /// <summary>
    /// The native apps know the saved values only from what the app stores at its start, so a slow answer is stored too.
    /// </summary>
    [TestMethod]
    public async Task ASlowAnswerIsStoredForTheNextStart()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly)).Start(TestContext.CancellationToken);

        await Page.RouteAsync($"**/{nameof(IAppSettingsController.GetClientValues)}*", async route =>
        {
            await Task.Delay(TimeSpan.FromSeconds(3));
            await route.FulfillAsync(new() { Json = new Dictionary<string, string> { ["Slow"] = "Answer" } });
        });

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString());

        await Page.WaitForFunctionAsync("() => Object.values(localStorage).some(value => value.includes('\"Slow\"'))");
    }

    /// <summary>
    /// A service worker may keep the page that starts the app, with the values of the day it was rendered. The app stores
    /// those it fetches as it runs, and at its next start the kept page doesn't put the old ones back.
    /// </summary>
    [TestMethod]
    public async Task AKeptStartPageDoesntBringOldValuesBack()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly)).Start(TestContext.CancellationToken);

        var startPage = new Uri(server.WebAppAddress, PageUrls.Terms).ToString();
        using var visitor = new HttpClient();
        var keptPage = await visitor.GetStringAsync(startPage, TestContext.CancellationToken);
        await Page.RouteAsync(url => url == startPage, route => route.FulfillAsync(new() { ContentType = "text/html", Body = keptPage }));

        const string savedSince = $$"""{"{{BirthDateAndGender}}":"False"}""";
        const string storedValues = $"localStorage.getItem('{SavedAppSettingsService.StorageKey}')";
        const string askingForValues = $"**/{nameof(IAppSettingsController.GetClientValues)}*";

        await Page.RouteAsync(askingForValues, route => route.FulfillAsync(new() { ContentType = "application/json", Headers = [new("Access-Control-Allow-Origin", "*")], Body = savedSince }));

        await Page.GotoAsync(startPage);
        await Page.WaitForFunctionAsync($"() => {storedValues} === '{savedSince}'");

        await Page.UnrouteAsync(askingForValues);
        await Page.RouteAsync(askingForValues, route => route.AbortAsync());
        await Page.ReloadAsync();

        Assert.AreEqual(savedSince, await Page.EvaluateAsync<string>(storedValues), "The kept page put the values of the day it was rendered back.");
    }

    /// <summary>Loads the profile as the app's next start and waits until the app runs it, then gives the gender field.</summary>
    private async Task<ILocator> StartOnTheProfile(AppTestServer server)
    {
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}").ToString());

        // Pre-rendering shows the server's values; the app's own are those it shows once it runs.
        await Page.WaitForBlazorInteractive();
        await Expect(Page.GetByPlaceholder(AppStrings.FullName)).ToBeVisibleAsync();

        return Page.GetByText(AppStrings.Gender, new() { Exact = true });
    }

    /// <summary>Changes the switch, then presses <paramref name="button"/> of its row.</summary>
    private async Task ChangeOnTheSettingsPage(AppTestServer server, Func<ILocator, Task> change, string button)
    {
        await Page.GoToInApp(PageUrls.AppSettings);
        await Page.WaitForBlazorInteractive();

        var setting = Page.Locator("section.setting").Filter(new() { HasText = AppStrings.AppSettingBirthDateAndGender });

        await change(setting);
        await setting.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }).ClickAsync();

        // The snack bar, and the live region that reads it out.
        await Expect(Page.GetByText(AppStrings.AppSettingsSaved, new() { Exact = true }).Filter(new() { Visible = true }).First).ToBeVisibleAsync();
        //#if (api == "Standalone")

        // Server.Web stands apart from the api and fetches the values as it starts (See ServerWebAppSettingsRefresher).
        await server.RestartWebApp(TestContext.CancellationToken);
        //#endif
    }

    private async Task DeleteWholeAppValue(AppTestServer server)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.AppSettings
            //#if (multitenant == true)
            .Where(row => row.TenantId == null)
            //#endif
            .Where(row => row.Key == BirthDateAndGender)
            .ExecuteDeleteAsync(TestContext.CancellationToken);

        await scope.ServiceProvider.GetRequiredService<AppSettingsStore>().Reload(TestContext.CancellationToken);
    }
}
