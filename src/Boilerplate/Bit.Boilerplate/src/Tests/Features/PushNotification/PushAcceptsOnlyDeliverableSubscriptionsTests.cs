using System.Buffers.Text;
using System.Security.Cryptography;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Shared.Features.PushNotification;

namespace Boilerplate.Tests.Features.PushNotification;

[TestClass]
public class PushAcceptsOnlyDeliverableSubscriptionsTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Subscribe is open to anonymous devices, and every subscription it stores is an address the server will later send
    /// to. So it stores only what it can deliver to - a browser push service's endpoint with its keys, or a device token -
    /// and never an address of the caller's choosing, such as the cloud's metadata service or localhost. The push endpoints,
    /// and the diagnostics that sends a test push, stop serving a burst.
    /// </summary>
    [TestMethod]
    public async Task PushAcceptsOnlyDeliverableSubscriptions()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        // Signed in, so these count towards her own limit and leave the anonymous one to the burst below.
        await using var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var pushNotificationController = client.GetController<IPushNotificationController>();

        var deviceIds = new List<string>();

        try
        {
            // ---- An address outside the browsers' push services is refused, and nothing of it is stored ----
            foreach (var endpoint in new[]
            {
                "http://fcm.googleapis.com/fcm/send/plain-http",
                "https://push.example/endpoint",
                "https://169.254.169.254/latest/meta-data",
                "https://localhost/internal",
                "https://fcm.googleapis.com.attacker.example/fcm/send/lookalike",
                "https://fcm.googleapis.com:8443/fcm/send/other-port",
                "fcm.googleapis.com/fcm/send/relative"
            })
            {
                var subscription = NewBrowserSubscription(endpoint);
                deviceIds.Add(subscription.DeviceId!);

                await Assert.ThrowsExactlyAsync<BadRequestException>(() => pushNotificationController.Subscribe(subscription, cancellationToken),
                    $"'{endpoint}' isn't an https address of a browser push service, so the server must never be made to send to it.");
            }

            // ---- So is one missing the channel its platform is delivered through: a device token, or a browser's keys ----
            foreach (var subscription in new PushNotificationSubscriptionDto[]
            {
                new() { DeviceId = $"push-nochannel-{Guid.NewGuid():N}", Platform = "apns" },
                new() { DeviceId = $"push-nochannel-{Guid.NewGuid():N}", Platform = "browser", Endpoint = "https://fcm.googleapis.com/fcm/send/missing-keys" }
            })
            {
                deviceIds.Add(subscription.DeviceId!);

                // An iOS device whose token never came: stored, it would be undeliverable; refused late, it would be a 500.
                await Assert.ThrowsExactlyAsync<BadRequestException>(() => pushNotificationController.Subscribe(subscription, cancellationToken));
            }

            Assert.AreEqual(0, await CountSubscriptions(server, deviceIds), "A refused subscription has been stored.");

            // ---- Every browser's own push service is accepted ----
            // A signed-in session is one device and keeps one row, which each subscription below takes over from the one
            // before, so each is checked as it is stored.
            var marker = Guid.NewGuid().ToString("N");

            foreach (var endpoint in new[]
            {
                $"https://fcm.googleapis.com/fcm/send/{marker}",
                $"https://updates.push.services.mozilla.com/wpush/v2/{marker}",
                $"https://wns2-par02p.notify.windows.com/w/?token={marker}",
                $"https://web.push.apple.com/{marker}"
            })
            {
                var subscription = NewBrowserSubscription(endpoint);
                deviceIds.Add(subscription.DeviceId!);

                await pushNotificationController.Subscribe(subscription, cancellationToken);

                Assert.AreEqual(1, await CountSubscriptions(server, [subscription.DeviceId!]), $"Chrome, Firefox, Edge or Safari users can't turn push on: '{endpoint}' wasn't stored.");
            }
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().PushNotificationSubscriptions.Where(s => deviceIds.Contains(s.DeviceId!)).ExecuteDeleteAsync(CancellationToken.None);
        }

        // ---- An anonymous burst on the push endpoints is throttled, after some requests were served ----
        await using (var anonymousClient = server.CreateAppClient())
        {
            var anonymousController = anonymousClient.GetController<IPushNotificationController>();

            await AssertThrottled(() => anonymousController.Unsubscribe(new() { DeviceId = $"push-burst-{Guid.NewGuid():N}", Platform = "fcmV1" }, cancellationToken),
                "anonymous Subscribe and Unsubscribe requests, each a write to the database");
        }

        // ---- And so is a burst of diagnostics that each ask for a test push ----
        // The same throttle as the push endpoints', which the anonymous burst above spent: here it is her own.
        var diagnosticController = client.GetController<IDiagnosticController>();

        await AssertThrottled(() => diagnosticController.PerformDiagnostic(signalRConnectionId: null, pushNotificationSubscriptionDeviceId: $"push-burst-{Guid.NewGuid():N}", cancellationToken).ToArrayAsync(cancellationToken).AsTask(),
            "diagnostics that each request a test push");
    }

    private static async Task AssertThrottled(Func<Task> request, string what)
    {
        var served = 0;

        for (var i = 0; i < 40; i++)
        {
            try
            {
                await request();
                served++;
            }
            catch (TooManyRequestsException)
            {
                Assert.IsGreaterThan(0, served, "The endpoint serves some requests before throttling starts, or this is no throttle.");
                return;
            }
        }

        Assert.Fail($"A burst of 40 {what} was never throttled ({served} served).");
    }

    /// <summary>A real P-256 key, as a browser hands over: the server reads the keys rather than store them as given.</summary>
    private static PushNotificationSubscriptionDto NewBrowserSubscription(string endpoint)
    {
        using var keyPair = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var publicKey = keyPair.PublicKey.ExportParameters().Q;

        return new()
        {
            DeviceId = $"push-endpoint-{Guid.NewGuid():N}",
            Platform = "browser",
            Endpoint = endpoint,
            P256dh = Base64Url.EncodeToString([0x04, .. publicKey.X!, .. publicKey.Y!]),
            Auth = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16))
        };
    }

    private async Task<int> CountSubscriptions(AppTestServer server, List<string> deviceIds)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().PushNotificationSubscriptions.IgnoreQueryFilters().CountAsync(s => deviceIds.Contains(s.DeviceId!), TestContext.CancellationToken);
    }
}
