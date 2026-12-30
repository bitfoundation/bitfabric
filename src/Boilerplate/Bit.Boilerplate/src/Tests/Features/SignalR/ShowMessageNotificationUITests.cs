using System.Text.RegularExpressions;
using Microsoft.AspNetCore.SignalR;
using Boilerplate.Server.Api.Infrastructure.SignalR;
using Boilerplate.Shared.Infrastructure.Services;

namespace Boilerplate.Tests.Features.SignalR;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class ShowMessageNotificationUITests : AppPageTest
{
    /// <summary>
    /// A <c>SHOW_MESSAGE</c> notification that carries a <c>pageUrl</c>, as the roles page's Send notification and the
    /// Diagnostic page send it, opens that page when it's clicked. The browser hands a click on a notification the page
    /// showed back to the page, never to the service worker's <c>notificationclick</c>, so on a desktop browser the
    /// link only opens if the page listens for that click itself.
    /// <para>
    /// The browser's Notification is replaced by a stand-in that keeps each one shown, because Playwright can't click
    /// the operating system's notification; the test calls its <c>onclick</c> the way the browser does on a click.
    /// </para>
    /// <para>
    /// In WebAssembly the browser itself holds the connection, so there the message arrives on a network that lets no
    /// WebSocket through too, over long polling.
    /// </para>
    /// </summary>
    [TestMethod]
    [DataRow(nameof(BlazorWebAppMode.BlazorServer), true)]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly), false)]
    public async Task ANotificationsPageUrl_Should_OpenWhenTheNotificationIsClicked(string blazorMode, bool webSockets)
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = blazorMode)
            .Start(TestContext.CancellationToken);

        var closedWebSockets = 0;

        if (webSockets is false)
        {
            await Page.RouteWebSocketAsync(new Regex("/app-hub"), socket =>
            {
                Interlocked.Increment(ref closedWebSockets);
                _ = socket.CloseAsync();
            });
        }

        await Context.AddInitScriptAsync("""
            window.shownNotifications = [];
            window.Notification = class {
                static permission = 'granted';
                static requestPermission() { return Promise.resolve('granted'); }
                constructor(title, options) { this.title = title; this.data = options?.data ?? null; window.shownNotifications.push(this); }
                close() { this.onclose?.(); }
            };
            """);

        // A per-test account, so its session's connection is the only one the message can reach.
        var email = MagicLinkSignInUtils.NewTestEmail();
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, email, TestContext.CancellationToken);

        var connectionId = await WaitForSignalRConnection(server, email, TestContext.CancellationToken);

        var shown = await server.ApiApp.Services.GetRequiredService<IHubContext<AppHub>>().Clients.Client(connectionId)
            .InvokeAsync<bool>(SharedAppMessages.SHOW_MESSAGE, "Read the terms", new Dictionary<string, string?> { { "pageUrl", PageUrls.Terms } }, TestContext.CancellationToken);

        Assert.IsTrue(shown, "The app didn't show the message as a notification.");
        Assert.AreEqual("Boilerplate", await Page.EvaluateAsync<string>("window.shownNotifications.at(-1).title"));

        await Page.EvaluateAsync("window.shownNotifications.at(-1).onclick?.()");

        Assert.AreEqual(webSockets, closedWebSockets is 0, "The browser's connection tries a WebSocket first.");

        await Expect(Page).ToHaveURLAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());
    }

    /// <summary>
    /// The account's session gets its connection id once its hub has connected and signed in (See
    /// AppHub.ChangeAuthenticationStateImplementation). SignalR traffic is invisible to Playwright, so the database is
    /// read until it's there.
    /// </summary>
    public static async Task<string> WaitForSignalRConnection(AppTestServer server, string email, CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();

            var connectionId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions
                .IgnoreQueryFilters()
                .Where(us => us.User!.Email == email && us.SignalRConnectionId != null)
                .Select(us => us.SignalRConnectionId)
                .FirstOrDefaultAsync(cancellationToken);

            if (connectionId is not null)
                return connectionId;

            if (DateTimeOffset.UtcNow >= deadline)
                throw new TimeoutException($"No SignalR connection for '{email}' within the timeout.");

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }
    }
}
