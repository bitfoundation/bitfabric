//+:cnd:noEmit
using Boilerplate.Server.Api;

namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// What a user, or the customer's support, needs when something goes wrong is placed on every page by the app's layout,
/// which the customer changes: the status page's notice of an incident, the panel that asks to update an app the server
/// no longer supports, the snack bar an api error reaches, the seven taps that open the dev tools, and the chatbot's
/// button. Rendered alone, each of them stays green when a layout change drops it, so they are checked in the app's real
/// layout, at a phone's width and a desktop's.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class LifelinesSurviveTheLayoutTests : AppPageTest
{
    private static readonly (string Name, int Width, int Height)[] screens = [("phone", 390, 844), ("desktop", 1280, 800)];

    /// <summary>The status page's notice is what this test is about, so it stays where it is.</summary>
    protected override bool ClosesStatusNotices => false;

    [TestMethod]
    public async Task LifelinesSurviveTheLayout()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        var statusPage = new FakeStatusPage(server);
        statusPage.AnswerWithIncident();
        await server.Build(configureTestConfiguration: configuration =>
        {
            statusPage.PointAppAtIt(configuration);
            //#if (signalR == true)
            configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests";
            //#endif
        }, configureTestEndpoints: statusPage.Map).Start(cancellationToken);

        // An account whose password the test gets wrong: an address without one gets a confirmation instead.
        var user = await TestUser.Create(server, cancellationToken);

        foreach (var screen in screens)
        {
            var page = await OpenTheApp(server, screen);

            // A few seconds after the app opens, it asks the status page, and shows its notice of the incident.
            var notice = page.Locator(".status-notice");
            await Expect(notice).ToContainTextAsync(FakeStatusPage.IncidentName);
            await notice.Locator(".close").ClickAsync();
            await Expect(notice).ToHaveCountAsync(0);

            //#if (signalR == true)
            await Expect(page.Locator(".open-panel-button")).ToBeVisibleAsync();
            //#endif

            // An api error reaches the snack bar: here, a sign-in with a wrong password.
            await page.GoToInApp(PageUrls.SignIn);
            await SignInPanelUtils.SubmitCredentials(page, user.Email, "not-the-password");
            var invalidCredentials = BitSnackBarUtils.GetSnackBar(page, AppStrings.InvalidUserCredentials);
            await Expect(invalidCredentials).ToBeVisibleAsync();
            // Closed, since it covers the header's empty space, and a click held over it would stop its countdown.
            await invalidCredentials.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true }).ClickAsync();
            await Expect(invalidCredentials).ToHaveCountAsync(0);

            // Support walks a user into the dev tools with seven taps on the header's empty space; six open nothing.
            await page.GoToInApp(PageUrls.Home);
            // The sign-in page's header outlives its page for a moment, and a tap on it counts there.
            await Expect(page.GetByText(AppStrings.BackToHome, new() { Exact = true })).ToHaveCountAsync(0);
            var devTools = page.Locator("button[title='Throw test error']");
            var headersEmptySpace = page.Locator("header .bit-spc").First;

            for (var tap = 0; tap < 6; tap++)
            {
                await headersEmptySpace.ClickAsync();
            }

            await Expect(devTools).ToHaveCountAsync(0);
            await headersEmptySpace.ClickAsync();
            await Expect(devTools).ToBeVisibleAsync();

            await page.Context.CloseAsync();
        }

        // With all well on the status page, the app asks it and shows no notice.
        statusPage.AnswerAllClear();
        var requestsBefore = statusPage.RequestCount;

        foreach (var screen in screens)
        {
            var page = await OpenTheApp(server, screen);

            await statusPage.WaitForRequests(requestsBefore + 1, cancellationToken);
            requestsBefore = statusPage.RequestCount;
            await Expect(page.Locator(".status-notice")).ToHaveCountAsync(0);

            await page.Context.CloseAsync();
        }

        // The server stops supporting the app's version, as after a deployment that raises the minimum, and the app's next
        // api call shows the panel that asks to update it.
        var appVersion = typeof(AppTelemetryContext).Assembly.GetName().Version ?? new Version(1, 0, 0);
        var serverSettings = server.ApiApp.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ServerApiSettings>>().Value;
        serverSettings.SupportedAppVersions ??= new();
        serverSettings.SupportedAppVersions.MinimumSupportedWebAppVersion = new Version(appVersion.Major + 1, 0, 0);

        foreach (var screen in screens)
        {
            var page = await OpenTheApp(server, screen);

            await page.GoToInApp(PageUrls.SignIn);
            var email = MagicLinkSignInUtils.NewTestEmail();
            await page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(email);
            await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText }).ClickAsync();

            // Scoped to the panel: the refusal's own message is the same title, and may reach the snack bar too.
            await Expect(page.Locator(".force-update-snack-bar").GetByText(AppStrings.ForceUpdateTitle, new() { Exact = true })).ToBeVisibleAsync();

            await page.Context.CloseAsync();
        }
    }

    /// <summary>The app's home page, in a browser of its own sized as <paramref name="screen"/>.</summary>
    private async Task<IPage> OpenTheApp(AppTestServer server, (string Name, int Width, int Height) screen)
    {
        var context = await NewBrowserContext(server);
        var page = await context.NewPageAsync();

        await page.SetViewportSizeAsync(screen.Width, screen.Height);
        await page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForBlazorInteractive();

        return page;
    }
}
