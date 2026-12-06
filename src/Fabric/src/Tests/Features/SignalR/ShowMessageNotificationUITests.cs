using Microsoft.AspNetCore.SignalR;
using Bit.Fabric.Server.Api.Infrastructure.SignalR;
using Bit.Fabric.Shared.Infrastructure.Services;

namespace Bit.Fabric.Tests.Features.SignalR;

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
    /// </summary>
    [TestMethod]
    public async Task ANotificationsPageUrl_Should_OpenWhenTheNotificationIsClicked()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Context.AddInitScriptAsync("""
            window.shownNotifications = [];
            window.Notification = class {
                static permission = 'granted';
                static requestPermission() { return Promise.resolve('granted'); }
                constructor(title, options) { this.title = title; this.data = options?.data ?? null; window.shownNotifications.push(this); }
                close() { this.onclose?.(); }
            };
            """);

        // A user of its own, so its session's connection is the only one the message can reach. A new user has no full
        // name, so the header shows the e-mail.
        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);
        await SignInPanelUtils.SignIn(Page, server, email, TestUsers.Password, email);

        var connectionId = await WaitForSignalRConnection(server, email, TestContext.CancellationToken);

        var shown = await server.ApiApp.Services.GetRequiredService<IHubContext<AppHub>>().Clients.Client(connectionId)
            .InvokeAsync<bool>(SharedAppMessages.SHOW_MESSAGE, "Read the terms", new Dictionary<string, string?> { { "pageUrl", PageUrls.Terms } }, TestContext.CancellationToken);

        Assert.IsTrue(shown, "The app didn't show the message as a notification.");

        await Page.EvaluateAsync("window.shownNotifications.at(-1).onclick?.()");

        await Expect(Page).ToHaveURLAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());
    }

    /// <summary>
    /// The user's session gets its connection id once its hub has connected and signed in (See
    /// AppHub.ChangeAuthenticationStateImplementation). SignalR traffic is invisible to Playwright, so the database is
    /// read until it's there.
    /// </summary>
    private static async Task<string> WaitForSignalRConnection(AppTestServer server, string email, CancellationToken cancellationToken)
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
