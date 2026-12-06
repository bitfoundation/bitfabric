namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass, TestCategory("UITest"), Retry(2)]
public class HangfireOpensForTheRightPeopleTests : AppPageTest
{
    /// <summary>
    /// The Hangfire dashboard runs and deletes the app's jobs. It opens from the dev tools' App tab and at /hangfire for the
    /// global admin, by the access_token cookie the browser holds, and for nobody else. It runs in Blazor WebAssembly mode:
    /// only the browser's own call to UpdateSession writes that cookie on the app's host.
    /// </summary>
    [TestMethod]
    public async Task HangfireOpensForTheRightPeople()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly))
            .Start(TestContext.CancellationToken);

        using (var anonymous = await SendToDashboard(server, HttpMethod.Get, accessToken: null))
        {
            var refused = anonymous.StatusCode is HttpStatusCode.Unauthorized
                || (anonymous.StatusCode is HttpStatusCode.Redirect && anonymous.Headers.Location?.ToString().Contains(PageUrls.NotAuthorized, StringComparison.OrdinalIgnoreCase) is true);

            Assert.IsTrue(refused, $"/hangfire answered an anonymous request with {(int)anonymous.StatusCode} {anonymous.Headers.Location}.");
        }

        // A user with no feature: no dashboard in the dev tools, and her cookie doesn't open it either.
        await TestUser.CreateAndSignIn(Page, server, TestContext.CancellationToken);
        await OpenDevTools(Page);

        await Expect(Page.Locator("button[title='Update app']")).ToBeVisibleAsync();
        await Expect(HangfireDashboardButton(Page)).ToHaveCountAsync(0);

        using (var user = await SendToDashboard(server, HttpMethod.Get, await AccessTokenCookie(Context)))
        {
            Assert.AreNotEqual(HttpStatusCode.OK, user.StatusCode, "/hangfire opens for a user without the feature.");
        }

        // The global admin, in a browser of her own.
        await using var adminContext = await NewBrowserContext(server);
        var adminPage = await adminContext.NewPageAsync();

        await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(adminPage, server);
        await OpenDevTools(adminPage);

        var dashboard = await adminPage.RunAndWaitForPopupAsync(() => HangfireDashboardButton(adminPage).ClickAsync());
        await dashboard.WaitForLoadStateAsync(LoadState.DOMContentLoaded);

        Assert.AreEqual(server.WebAppAddress.Host, new Uri(dashboard.Url).Host, "The dashboard opens on another host than the one the cookie is on.");
        // Hangfire answers a browser it doesn't let in with an empty 401, which has no title.
        await Expect(dashboard).ToHaveTitleAsync(new Regex("Hangfire"));

        var adminAccessToken = await AccessTokenCookie(adminContext);

        using (var admin = await SendToDashboard(server, HttpMethod.Get, adminAccessToken))
        {
            Assert.AreEqual(HttpStatusCode.OK, admin.StatusCode, "/hangfire refuses the global admin's access_token cookie.");
            Assert.Contains("Hangfire Dashboard", await admin.Content.ReadAsStringAsync(TestContext.CancellationToken));
        }

        // The cookie alone is what a cross-site form sends, so the dashboard's own POSTs need its antiforgery token too.
        using (var crossSitePost = await SendToDashboard(server, HttpMethod.Post, adminAccessToken, "hangfire/stats"))
        {
            Assert.AreNotEqual(HttpStatusCode.OK, crossSitePost.StatusCode, "/hangfire serves a POST that carries only the access_token cookie.");
        }
    }

    private static ILocator HangfireDashboardButton(IPage page) => page.Locator("button[title='Hangfire dashboard']");

    /// <summary>Taps the empty space of the header 7 times, as a support person tells a user to.</summary>
    private async Task OpenDevTools(IPage page)
    {
        await page.WaitForBlazorInteractive();

        var spacer = page.Locator("header .bit-spc").First;
        for (var tap = 0; tap < 7; tap++)
        {
            await spacer.ClickAsync();
        }

        await Expect(page.GetByRole(AriaRole.Tab, new() { Name = "App", Exact = true })).ToHaveAttributeAsync("aria-selected", "true");
    }

    private static async Task<string> AccessTokenCookie(IBrowserContext context)
    {
        var cookies = await context.CookiesAsync();

        return cookies.SingleOrDefault(cookie => cookie.Name is "access_token")?.Value
            ?? throw new InvalidOperationException($"The browser holds no access_token cookie: {string.Join(", ", cookies.Select(cookie => cookie.Name))}");
    }

    /// <summary>Cookies are this test's to write by hand, and a redirect is an answer of its own.</summary>
    private async Task<HttpResponseMessage> SendToDashboard(AppTestServer server, HttpMethod method, string? accessToken, string path = "hangfire")
    {
        using var httpClient = new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false });
        using var request = new HttpRequestMessage(method, new Uri(server.WebAppAddress, path));

        if (accessToken is not null)
            request.Headers.Add("Cookie", $"access_token={accessToken}");

        if (method == HttpMethod.Post)
            request.Content = new FormUrlEncodedContent([]);

        return await httpClient.SendAsync(request, TestContext.CancellationToken);
    }
}
