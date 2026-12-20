using System.Buffers.Text;
using System.Security.Cryptography;
using Bit.Fabric.Server.Api.Features.PushNotification;
using Bit.Fabric.Shared.Features.PushNotification;

namespace Bit.Fabric.Tests.Features.PushNotification;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class NotificationsSwitchTests : AppPageTest
{
    private const string NotificationsEnabledStoreKey = "NotificationsEnabled"; // NotificationPreferenceService.NotificationsEnabledStoreKey

    /// <summary>
    /// A device that turns notifications on gets the welcome push that says the setup worked - to it alone, and nothing
    /// leaves the process here. The switch in the app menu starts off, and turning it on records the choice and shows it
    /// even where the browser refuses the push: in-app messages need no permission, so only the push is called out as
    /// blocked.
    /// </summary>
    [TestMethod]
    public async Task NotificationsSwitch()
    {
        var cancellationToken = TestContext.CancellationToken;
        var pushSender = new FakePushSender();

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestServices: pushSender.ReplaceIn).Start(cancellationToken);

        // ---- The welcome push goes to the device that just subscribed, and to no other ----
        var subscription = NewBrowserSubscription();
        var otherSubscription = NewBrowserSubscription();

        try
        {
            using (var httpClient = server.CreateRawHttpClient())
            {
                foreach (var device in new[] { subscription, otherSubscription })
                {
                    (await httpClient.PostAsJsonAsync("api/v1/PushNotification/Subscribe", device, cancellationToken)).EnsureSuccessStatusCode();
                }

                (await httpClient.PostAsJsonAsync("api/v1/PushNotification/TestPushNotificationSetup", subscription, cancellationToken)).EnsureSuccessStatusCode();
            }

            var stored = await ReadSubscription(server, subscription.DeviceId!);

            var job = await server.WaitForBackgroundJob<PushNotificationJobRunner>(candidate => candidate.Args[0] is int[] ids && ids.Contains(stored.Id), cancellationToken);

            Assert.AreSequenceEqual([stored.Id], (int[])job.Job.Args[0], "The welcome push is for the device that asked for it, and only for it.");

            await server.WaitForBackgroundJobToSucceed(job.Id, cancellationToken);

            await pushSender.WaitForPush(push => push.PushChannel == stored.PushChannel, cancellationToken);

            Assert.HasCount(1, pushSender.Sent, "Another device got the welcome push.");
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().PushNotificationSubscriptions
                .Where(s => s.DeviceId == subscription.DeviceId || s.DeviceId == otherSubscription.DeviceId)
                .ExecuteDeleteAsync(CancellationToken.None);
        }

        // ---- The app menu's switch records the choice, and says the browser refuses the push ----
        await TestUser.CreateAndSignIn(Page, server, cancellationToken);
        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        var permission = await Page.EvaluateAsync<string>("() => Notification.permission");

        // Nothing below means anything without a refusal to see; and a "default" permission is asked of nobody in an
        // automated browser, so it never settles.
        if (permission is not "denied")
        {
            Assert.Inconclusive($"The switch's refusal needs a browser whose notification permission is denied, but it is '{permission}'.");
            return;
        }

        var callout = Page.Locator(".app-menu-callout");
        var notificationsSwitch = callout.GetByRole(AriaRole.Switch, new() { NameRegex = new("notifications", RegexOptions.IgnoreCase) });

        // A menu that is only markup yet swallows the click never opens.
        await Page.WaitForBlazorInteractive();
        await Page.Locator(".menu-chevron").ClickAsync();
        await Expect(notificationsSwitch).ToBeVisibleAsync();

        // Off until the user turns it on.
        await Expect(notificationsSwitch).ToHaveAttributeAsync("aria-checked", "false");

        await notificationsSwitch.ClickAsync();

        await Expect(notificationsSwitch).ToHaveAttributeAsync("aria-checked", "true");
        await Page.WaitForFunctionAsync($"() => localStorage.getItem('{NotificationsEnabledStoreKey}') === 'true'");

        await Expect(callout).ToContainTextAsync(AppStrings.PushNotificationsBlockedMessage);
    }

    /// <summary>A subscription nothing will ever be delivered to: the keys are real, the endpoint's host is FCM's.</summary>
    private static PushNotificationSubscriptionDto NewBrowserSubscription()
    {
        using var keyPair = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var publicKey = keyPair.PublicKey.ExportParameters().Q;
        var marker = Guid.NewGuid().ToString("N");

        return new()
        {
            DeviceId = $"push-welcome-{marker}",
            Platform = "browser",
            Endpoint = $"https://fcm.googleapis.com/fcm/send/{marker}",
            P256dh = Base64Url.EncodeToString([0x04, .. publicKey.X!, .. publicKey.Y!]),
            Auth = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16))
        };
    }

    private async Task<PushNotificationSubscription> ReadSubscription(AppTestServer server, string deviceId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().PushNotificationSubscriptions.AsNoTracking().SingleAsync(s => s.DeviceId == deviceId, TestContext.CancellationToken);
    }
}
