//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Shared.Features.PushNotification;
using Boilerplate.Server.Api.Features.PushNotification;

namespace Boilerplate.Tests.Features.PushNotification;

[TestClass]
public class PushReachesWhoeverUsesTheDeviceTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The device id is the device's credential, so whoever presents one gets that device's row, and the row follows
    /// whoever uses the device now: through anonymous visits, a sign-in, signing in again after the tokens were cleared, a
    /// hand-over to someone else, tabs subscribing at once and a session moving to another device. Each account signed in
    /// on a device gets its own pushes - once per device, naming the account, opening the app with it - until it signs out;
    /// the device's app version is kept current, so a push aimed at a version reaches the right devices; and turning
    /// notifications off stops them, also on a device that never had any.
    /// </summary>
    [TestMethod]
    public async Task PushReachesWhoeverUsesTheDevice()
    {
        var cancellationToken = TestContext.CancellationToken;
        var pushSender = new FakePushSender();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: pushSender.ReplaceIn).Start(cancellationToken);

        List<string> deviceIds = [];

        string NewDeviceId()
        {
            var deviceId = $"push-{Guid.NewGuid():N}";
            deviceIds.Add(deviceId);
            return deviceId;
        }

        try
        {
            // ---- An anonymous device keeps one row, with the version it runs and - behind Cloudflare - where it is ----
            var anonymousDevice = NewDeviceId();

            await SubscribeAnonymously(server, anonymousDevice, "first-channel", appVersion: "1.9.0", country: "NL", city: "Amsterdam");
            var afterFirstVisit = await ReadSubscription(server, anonymousDevice);

            Assert.IsNotNull(afterFirstVisit);
            Assert.IsNull(afterFirstVisit.UserSessionId, "Nobody signed in, so no session carries any of this: that is why it is on the row.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(afterFirstVisit.IP), "The address an anonymous device subscribed from is recorded too.");
            Assert.AreEqual("1.9.0", afterFirstVisit.AppVersion);
            //#if (cloudflare == true)
            Assert.AreEqual("NL, Amsterdam", afterFirstVisit.Address, "Where the device is comes from the CDN's headers.");
            //#else
            //#if (IsInsideProjectTemplate)
            /*
            //#endif
            Assert.IsNull(afterFirstVisit.Address, "Without Cloudflare in front, these headers are the caller's, so they aren't the device's location.");
            //#if (IsInsideProjectTemplate)
            */
            //#endif
            //#endif

            // The same device later, from elsewhere, after an update: renewed in place, not a row per visit.
            await SubscribeAnonymously(server, anonymousDevice, "second-channel", appVersion: "1.10.0", country: "DE", city: "Berlin");
            var afterUpdate = await ReadSubscription(server, anonymousDevice);

            Assert.HasCount(1, await ReadSubscriptions(server, anonymousDevice));
            Assert.AreEqual("second-channel", afterUpdate!.PushChannel);
            //#if (cloudflare == true)
            Assert.AreEqual("DE, Berlin", afterUpdate.Address, "Rewritten on every subscribe, not kept from the first visit.");
            //#endif
            Assert.IsGreaterThan(afterFirstVisit.AppVersionCode!.Value, afterUpdate.AppVersionCode!.Value,
                "A push aimed at a version reaches the wrong devices unless 1.10 sorts above 1.9.");

            // Whatever the caller sends, a version it can't read is stored as none, rather than as another build's.
            await SubscribeAnonymously(server, anonymousDevice, "third-channel", appVersion: "not-a-version", country: "DE", city: "Berlin");
            Assert.IsNull((await ReadSubscription(server, anonymousDevice))!.AppVersionCode);

            // ---- Turning notifications off removes the device's row, also on a device that never subscribed ----
            var toggledDevice = NewDeviceId();

            await UnsubscribeAnonymously(server, toggledDevice);
            await SubscribeAnonymously(server, toggledDevice, "channel-on");
            await UnsubscribeAnonymously(server, toggledDevice);

            Assert.IsNull(await ReadSubscription(server, toggledDevice), "A row that outlives the switch keeps getting pushes the user just declined.");

            await SubscribeAnonymously(server, toggledDevice, "channel-on-again");
            var toggledOnAgain = await ReadSubscription(server, toggledDevice);

            Assert.IsNotNull(toggledOnAgain, "Turning it on again subscribes again.");
            Assert.AreEqual("channel-on-again", toggledOnAgain.PushChannel);

            // ---- Another user on the same device takes it over, though the previous one never signed out ----
            var sharedDevice = NewDeviceId();

            await using (var firstUser = server.CreateAppClient())
            {
                await TestAccountUtils.CreateAndSignIn(firstUser, cancellationToken);
                await Subscribe(firstUser, sharedDevice, "first-user-channel");
            }

            var firstUsersSession = (await ReadSubscription(server, sharedDevice))?.UserSessionId;
            Assert.IsNotNull(firstUsersSession, "A signed-in subscribe binds the row to the caller's session.");

            await using (var secondUser = server.CreateAppClient())
            {
                await TestAccountUtils.CreateAndSignIn(secondUser, cancellationToken);
                await Subscribe(secondUser, sharedDevice, "second-user-channel");
            }

            var handedOver = await ReadSubscriptions(server, sharedDevice);

            Assert.HasCount(1, handedOver, "The previous user isn't on this device any more.");
            Assert.AreNotEqual(firstUsersSession, handedOver[0].UserSessionId, "The new user on a shared device would get no push of her own, or the previous user's.");
            Assert.AreEqual("second-user-channel", handedOver[0].PushChannel);

            // ---- Signing in again after the tokens were cleared, without signing out: the anonymous start, then the new session ----
            var resignedDevice = NewDeviceId();
            string email;

            await using (var beforeClearing = server.CreateAppClient())
            {
                (email, _) = await TestAccountUtils.CreateAndSignIn(beforeClearing, cancellationToken);
                await Subscribe(beforeClearing, resignedDevice, "channel-before");
            }

            var sessionBeforeClearing = (await ReadSubscription(server, resignedDevice))!.UserSessionId;

            // The tokens are gone, so the app starts anonymous, while the old session survives on the server.
            await SubscribeAnonymously(server, resignedDevice, "channel-anonymous");
            Assert.IsNull((await ReadSubscription(server, resignedDevice))?.UserSessionId, "The device is signed out, so its row lets go of the session whose tokens are gone.");

            await using (var afterClearing = server.CreateAppClient())
            {
                var identityController = afterClearing.GetController<IIdentityController>();

                await identityController.SendOtp(new() { Email = email }, null, cancellationToken);
                var otp = await server.WaitForCapturedEmail(email, captured => captured.Kind is CapturedEmailKind.Otp, cancellationToken);
                await afterClearing.AuthManager.StoreTokens(await identityController.SignIn(new() { Email = email, Otp = otp.Token }, cancellationToken));

                await Subscribe(afterClearing, resignedDevice, "channel-after");
            }

            var resigned = await ReadSubscriptions(server, resignedDevice);

            Assert.HasCount(1, resigned);
            Assert.IsNotNull(resigned[0].UserSessionId);
            Assert.AreNotEqual(sessionBeforeClearing, resigned[0].UserSessionId, "Pushes would go to a session whose tokens the user no longer has.");
            Assert.AreEqual("channel-after", resigned[0].PushChannel);

            // ---- A session moving to a device that already has a row lets go of the one it held ----
            var firstDevice = NewDeviceId();
            var secondDevice = NewDeviceId();

            await SubscribeAnonymously(server, secondDevice, "anonymous-channel");

            await using (var movingClient = server.CreateAppClient())
            {
                await TestAccountUtils.CreateAndSignIn(movingClient, cancellationToken);

                await Subscribe(movingClient, firstDevice, "first-channel");
                var heldBefore = (await ReadSubscription(server, firstDevice))?.UserSessionId;
                Assert.IsNotNull(heldBefore);

                // Both rows match now; a session is on one row at most, so this was an intermittent 500.
                await Subscribe(movingClient, secondDevice, "second-channel");

                var nowOwned = await ReadSubscription(server, secondDevice);

                Assert.IsNotNull(nowOwned);
                Assert.AreEqual(heldBefore, nowOwned.UserSessionId, "The device the session reports now owns it.");
                Assert.AreEqual("second-channel", nowOwned.PushChannel);
                // Gone or anonymous: the server takes the session's old device id for the same device's renewed one.
                Assert.IsNull((await ReadSubscription(server, firstDevice))?.UserSessionId, "The row it held before let go of it.");
            }

            // ---- Every account on a device has its own row, tabs subscribing at once included, and follows a new channel ----
            var familyDevice = NewDeviceId();

            await using var familyClient = server.CreateAppClient();

            var (firstEmail, firstUserId) = await TestAccountUtils.CreateAndSignIn(familyClient, cancellationToken);

            // A user with several tabs open: they all subscribe at once.
            var sessionIds = await familyClient.AuthManager.GetDeviceSessionIds();
            await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => familyClient.GetController<IPushNotificationController>().Subscribe(new()
            {
                DeviceId = familyDevice,
                Platform = "fcmV1",
                PushChannel = "first-channel",
                UserSessionIds = sessionIds
            }, cancellationToken)));

            Assert.HasCount(1, await ReadSubscriptions(server, familyDevice), "Tabs subscribing at once get errors from the unique index, or duplicate pushes.");

            await TestAccountUtils.CreateAndAddAccount(familyClient, cancellationToken);
            await SubscribeTheDevice(familyClient, familyDevice, "first-channel");

            await TestAccountUtils.CreateAndAddAccount(familyClient, cancellationToken);
            await SubscribeTheDevice(familyClient, familyDevice, "second-channel");

            var family = await ReadSubscriptions(server, familyDevice);

            Assert.HasCount(3, family, "The accounts that aren't the active one get no push without a row of their own.");
            Assert.HasCount(3, family.Select(row => row.UserSessionId).Distinct());
            Assert.IsTrue(family.All(row => row.PushChannel == "second-channel"), "Every account on the device follows its new channel, not only the active one.");

            // ---- A push for the device arrives once; a push about one of its accounts names it and opens the app with it ----
            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                Guid[] familySessions = [.. family.Select(row => row.UserSessionId!.Value)];

                await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions
                    .Where(session => familySessions.Contains(session.Id))
                    .ExecuteUpdateAsync(session => session.SetProperty(s => s.NotificationStatus, UserSessionNotificationStatus.Allowed), cancellationToken);

                var pushNotificationService = scope.ServiceProvider.GetRequiredService<PushNotificationService>();

                Assert.AreEqual(1, await pushNotificationService.RequestPush(new() { Message = "For the whole device" }, s => s.DeviceId == familyDevice, cancellationToken),
                    "A device with several accounts has several rows, and still gets the push once.");

                Assert.AreEqual(1, await pushNotificationService.RequestPush(new() { Message = "For the first account", PageUrl = PageUrls.Settings, UserRelatedPush = true },
                    s => s.UserSession!.UserId == firstUserId, cancellationToken));
            }

            await pushSender.WaitForPush(push => push.Payload.Detail.Text == "For the whole device", cancellationToken);
            var aboutTheFirstAccount = await pushSender.WaitForPush(push => push.Payload.Detail.Text == "For the first account", cancellationToken);

            Assert.HasCount(1, pushSender.Sent.Where(push => push.Payload.Detail.Text == "For the whole device"), "The device got the same push more than once.");
            Assert.Contains(firstEmail, aboutTheFirstAccount.Payload.Title.Text, "A push about one of the device's accounts says which one.");
            Assert.Contains(firstUserId.ToString(), aboutTheFirstAccount.Payload.Parameters["pageUrl"].ToString() ?? "", "Opening it opens the app with that account.");

            // ---- An account that signs out loses its row, and the others keep theirs ----
            await familyClient.AuthManager.SignOut(cancellationToken);
            await SubscribeTheDevice(familyClient, familyDevice, "second-channel");

            var afterSigningOut = await ReadSubscriptions(server, familyDevice);

            Assert.HasCount(2, afterSigningOut, "A signed-out account keeps getting pushes on the device.");
            Assert.IsTrue(afterSigningOut.All(row => row.UserSessionId is not null));
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().PushNotificationSubscriptions.Where(s => deviceIds.Contains(s.DeviceId!)).ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    private Task Subscribe(AppClient client, string deviceId, string channel) =>
        client.GetController<IPushNotificationController>().Subscribe(new() { DeviceId = deviceId, Platform = "fcmV1", PushChannel = channel }, TestContext.CancellationToken);

    /// <summary>As the app subscribes a device: for every account signed in on it.</summary>
    private async Task SubscribeTheDevice(AppClient client, string deviceId, string channel) =>
        await client.GetController<IPushNotificationController>().Subscribe(new()
        {
            DeviceId = deviceId,
            Platform = "fcmV1",
            PushChannel = channel,
            UserSessionIds = await client.AuthManager.GetDeviceSessionIds()
        }, TestContext.CancellationToken);

    /// <summary>
    /// A raw client: the app's attaches a bearer token, and these requests carry none. The version and location headers
    /// are the ones the client apps and the CDN add.
    /// </summary>
    private async Task SubscribeAnonymously(AppTestServer server, string deviceId, string channel, string? appVersion = null, string? country = null, string? city = null)
    {
        using var httpClient = server.CreateRawHttpClient();

        if (appVersion is not null) httpClient.DefaultRequestHeaders.Add("X-App-Version", appVersion);
        if (country is not null) httpClient.DefaultRequestHeaders.Add("cf-ipcountry", country);
        if (city is not null) httpClient.DefaultRequestHeaders.Add("cf-ipcity", city);

        using var response = await httpClient.PostAsJsonAsync("api/v1/PushNotification/Subscribe",
            new PushNotificationSubscriptionDto { DeviceId = deviceId, Platform = "fcmV1", PushChannel = channel }, TestContext.CancellationToken);

        response.EnsureSuccessStatusCode();
    }

    /// <summary>A JSON body: an anonymous unsafe request is let through only as JSON (See AutoCsrfProtectionFilter).</summary>
    private async Task UnsubscribeAnonymously(AppTestServer server, string deviceId)
    {
        using var httpClient = server.CreateRawHttpClient();

        using var response = await httpClient.PostAsJsonAsync("api/v1/PushNotification/Unsubscribe",
            new PushNotificationSubscriptionDto { DeviceId = deviceId, Platform = "fcmV1", PushChannel = "channel-off" }, TestContext.CancellationToken);

        response.EnsureSuccessStatusCode();
    }

    private async Task<PushNotificationSubscription[]> ReadSubscriptions(AppTestServer server, string deviceId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().PushNotificationSubscriptions.AsNoTracking().Where(s => s.DeviceId == deviceId).ToArrayAsync(TestContext.CancellationToken);
    }

    private async Task<PushNotificationSubscription?> ReadSubscription(AppTestServer server, string deviceId) => (await ReadSubscriptions(server, deviceId)).SingleOrDefault();
}
