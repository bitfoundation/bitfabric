//+:cnd:noEmit
//#if (signalR == true)
using Microsoft.AspNetCore.SignalR;
using Boilerplate.Tests.Features.SignalR;
using Boilerplate.Server.Api.Infrastructure.SignalR;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Pages are rendered on the server before the app starts in the browser, from a cookie that carries the access token.
/// A signed-in user's pages render for her, script on the page can't read that cookie, and signing out, locking
/// the account or ending the session from another device removes it, so the next person at the computer doesn't get pages
/// rendered as her.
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

        // The cookie ends with its token, so a renewed token renews it too. The first renewal alone wouldn't show it: it drops
        // how she signed in from the token, which the app announces as a change of the user.
        foreach (var section in new[] { PageUrls.SettingsSections.Sessions, PageUrls.SettingsSections.Activity })
        {
            await Page.EvaluateAsync("""
                () => {
                    const [header, claims, signature] = localStorage.getItem('access_token').split('.');
                    const ranOut = JSON.stringify({ ...JSON.parse(atob(claims.replaceAll('-', '+').replaceAll('_', '/'))), exp: 1 });
                    localStorage.setItem('access_token', [header, btoa(ranOut).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', ''), signature].join('.'));
                }
                """);
            await Page.EvaluateAsync("url => window.postMessage({ key: 'PUBLISH_MESSAGE', message: 'NAVIGATE_TO', payload: url }, window.location.origin)", $"{PageUrls.Settings}/{section}");

            var renewed = cookie;
            var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);
            while (renewed!.Value == cookie!.Value)
            {
                Assert.IsLessThan(deadline, DateTimeOffset.UtcNow, "The cookie still holds the token from before the renewal.");
                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
                renewed = await AccessTokenCookie(server, expected: true);
            }

            cookie = renewed;
        }

        // Signing out removes the cookie, so the pages render for nobody again.
        await AppMenuUtils.ClickItem(Page, AppStrings.SignOut);
        await Page.GetByRole(AriaRole.Alertdialog, new() { Name = AppStrings.SignOut }).GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }).ClickAsync();

        await AccessTokenCookie(server, expected: false);
        Assert.Contains(PageUrls.NotAuthorized, (await Context.APIRequest.GetAsync(protectedPage)).Url, "After signing out, a page rendered as her.");

        // So does locking the account. Signed in with a code, she sets the PIN without confirming it's her once more.
        const string pin = "12ab34cd";
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, MagicLinkSignInUtils.NewTestEmail(), cancellationToken);
        await AccessTokenCookie(server, expected: true);

        await AppMenuUtils.ClickItem(Page, AppStrings.Lock);
        var lockDialog = Page.Locator(".bit-mdl", new() { HasText = AppStrings.LockAccountTitle });
        await BitOtpInputUtils.FillOtpInputs(lockDialog.Locator(".bit-otp", new() { HasText = AppStrings.NewPin }), pin);
        await BitOtpInputUtils.FillOtpInputs(lockDialog.Locator(".bit-otp", new() { HasText = AppStrings.RepeatPin }), pin);

        await AccessTokenCookie(server, expected: false);
        Assert.Contains(PageUrls.NotAuthorized, (await Context.APIRequest.GetAsync(protectedPage)).Url, "Behind her PIN, a page rendered as her.");
        //#if (signalR == true)

        // And so does ending this browser's session from another device.
        var email = MagicLinkSignInUtils.NewTestEmail();
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, email, cancellationToken);
        await AccessTokenCookie(server, expected: true);

        var connectionId = await ShowMessageNotificationUITests.WaitForSignalRConnection(server, email, cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userSession = await dbContext.UserSessions.IgnoreQueryFilters().SingleAsync(us => us.SignalRConnectionId == connectionId, cancellationToken);
        dbContext.UserSessions.Remove(userSession);
        await dbContext.SaveChangesAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IHubContext<AppHub>>().Clients.PublishSessionRevoked([userSession.Id], cancellationToken);

        await AccessTokenCookie(server, expected: false);
        //#endif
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
                Assert.Fail(expected ? "Signing in left no access token cookie for the page's host." : "The access token cookie stayed behind.");

            await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.CancellationToken);
        }
    }
}
