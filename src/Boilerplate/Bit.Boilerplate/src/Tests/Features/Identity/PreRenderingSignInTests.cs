//+:cnd:noEmit
namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Pages are rendered on the server before the app starts in the browser, from a cookie that carries the access token.
/// A signed-in user's pages render for her, script on the page can't read that cookie, and signing out removes it, so the
/// next person at the computer doesn't get pages rendered as her.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class PreRenderingSignInTests : AppPageTest
{
    [TestMethod]
    public async Task PreRenderingSignIn()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            // The app in the browser writes the cookie (See RequestHeadersDelegatingHandler), so it runs as WebAssembly,
            // calling the api from the browser, rather than as Development's Blazor Server, which calls it from the server.
            // With a standalone api it calls the api's own host, and the cookie still has to be the page's.
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly);
        }).Start(cancellationToken);

        var protectedPage = new Uri(server.WebAppAddress, PageUrls.Settings).ToString();

        // Context.APIRequest shares the browser's cookies, so it asks for the page the way a reload does.
        Assert.Contains(PageUrls.NotAuthorized, (await Context.APIRequest.GetAsync(protectedPage)).Url, "A protected page rendered for nobody.");

        await TestUser.CreateAndSignIn(Page, server, cancellationToken);

        var cookie = await AccessTokenCookie(server, expected: true);
        Assert.IsTrue(cookie!.HttpOnly, "Script on the page can read the access token's cookie.");

        var signedIn = await Context.APIRequest.GetAsync(protectedPage);
        Assert.AreEqual(200, signedIn.Status);
        Assert.DoesNotContain(PageUrls.NotAuthorized, signedIn.Url, "The page rendered on the server showed the signed-in user as signed out.");

        // Signing out removes the cookie, so the pages render for nobody again.
        await AppMenuUtils.ClickItem(Page, AppStrings.SignOut);
        await Page.GetByRole(AriaRole.Alertdialog, new() { Name = AppStrings.SignOut }).GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }).ClickAsync();

        await AccessTokenCookie(server, expected: false);
        Assert.Contains(PageUrls.NotAuthorized, (await Context.APIRequest.GetAsync(protectedPage)).Url, "After signing out, a page rendered as her.");
    }

    /// <summary>Waits until the browser holds the access token's cookie for the app's address, or no longer does.</summary>
    private async Task<BrowserContextCookiesResult?> AccessTokenCookie(AppTestServer server, bool expected)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            var cookie = (await Context.CookiesAsync([server.WebAppAddress.ToString()])).SingleOrDefault(cookie => cookie.Name == "access_token");

            if ((cookie is not null) == expected)
                return cookie;

            if (DateTimeOffset.UtcNow >= deadline)
                Assert.Fail(expected ? "Signing in left no access token cookie for the page's host." : "Signing out left the access token cookie behind.");

            await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.CancellationToken);
        }
    }
}
