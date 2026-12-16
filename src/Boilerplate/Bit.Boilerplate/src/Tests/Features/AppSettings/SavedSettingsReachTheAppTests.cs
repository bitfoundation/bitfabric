//+:cnd:noEmit
using Boilerplate.Server.Api.Features.AppSettings;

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

        // The seeded test account is the global admin.
        await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);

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

    /// <summary>Loads the profile as the app's next start and waits until the app runs it, then gives the gender field.</summary>
    private async Task<ILocator> StartOnTheProfile(AppTestServer server)
    {
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}").ToString());

        // Pre-rendering shows the server's values; the app's own are those it shows once it runs.
        await Page.WaitForBlazorInteractive();
        await Expect(Page.GetByPlaceholder(AppStrings.FullName)).ToBeVisibleAsync();

        return Page.GetByText(AppStrings.Gender, new() { Exact = true });
    }

    /// <summary>Changes the switch, then presses <paramref name="button"/> of its row, answering the step-up code the first change asks for.</summary>
    private async Task ChangeOnTheSettingsPage(AppTestServer server, Func<ILocator, Task> change, string button)
    {
        await Page.GoToInApp(PageUrls.AppSettings);
        await Page.WaitForBlazorInteractive();

        var setting = Page.Locator("section.setting").Filter(new() { HasText = AppStrings.AppSettingBirthDateAndGender });

        await change(setting);
        await setting.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }).ClickAsync();

        var otpPrompt = Page.Locator(".bit-otp-inp").First;
        // The snack bar, and the live region that reads it out.
        var saved = Page.GetByText(AppStrings.AppSettingsSaved, new() { Exact = true }).Filter(new() { Visible = true }).First;

        await Expect(otpPrompt.Or(saved).First).ToBeVisibleAsync();

        if (await otpPrompt.IsVisibleAsync())
        {
            var captured = await server.WaitForCapturedEmail(TestData.DefaultTestEmail, e => e.Kind is CapturedEmailKind.ElevatedAccess, TestContext.CancellationToken);
            await BitOtpInputUtils.FillOtpInputs(Page, captured.Token!);
        }

        await Expect(saved).ToBeVisibleAsync();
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
