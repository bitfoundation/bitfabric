//+:cnd:noEmit
using Microsoft.AspNetCore.Identity;
//#if (signalR == true)
using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Boilerplate.Server.Api.Infrastructure.SignalR;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The changes that decide who can get back into an account - its e-mail, its second factor, a new passkey, deleting it -
/// need a fresh step-up code besides the sign-in, so an access token stolen for five minutes can't take the account over
/// for good. The code goes only where the account has proven it can receive one.
/// </summary>
[TestClass]
public class StepUpCodeGuardsSensitiveChangesTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task StepUpCodeGuardsSensitiveChanges()
    {
        var cancellationToken = TestContext.CancellationToken;

        //#if (signalR == true)
        // The hub is replaced, so the test sees which devices the server sends a code to.
        ConcurrentQueue<string> messagedConnectionIds = new();
        var hubClients = A.Fake<IHubClients>();
        A.CallTo(() => hubClients.Clients(A<IReadOnlyList<string>>._))
            .Invokes((IReadOnlyList<string> connectionIds) => connectionIds.ToList().ForEach(messagedConnectionIds.Enqueue));
        var hubContext = A.Fake<IHubContext<AppHub>>();
        A.CallTo(() => hubContext.Clients).Returns(hubClients);
        //#endif

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services =>
        {
            //#if (signalR == true)
            services.AddSingleton(hubContext);
            //#endif
        }).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        var userController = client.GetController<IUserController>();
        var identityController = client.GetController<IIdentityController>();

        // A sign-in with a one-time code, here the confirmation link's, has just proven the inbox the step-up code would go
        // to, so it starts elevated: the authenticator key, shown only to an elevated session, comes back at once. The
        // session still isn't trusted with codes, as a mailed one proves nothing a second time.
        Assert.IsTrue(await ElevatedUntil(client) > DateTimeOffset.UtcNow, "A sign-in with a one-time code didn't start elevated.");
        Assert.IsFalse(string.IsNullOrWhiteSpace((await userController.TwoFactorAuth(new(), cancellationToken)).SharedKey));
        Assert.IsFalse((await ReadCurrentSession(client)).Trusted, "A session opened with a mailed code is trusted with the next code.");

        // So does one with the code a sign-in mails on request, the magic link's.
        await using var otherDevice = server.CreateAppClient();
        await otherDevice.GetController<IIdentityController>().SendOtp(new() { Email = email }, null, cancellationToken);
        var otp = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
        await otherDevice.AuthManager.SignIn(new() { Email = email, Otp = otp.Token }, cancellationToken);
        Assert.IsTrue(await ElevatedUntil(otherDevice) > DateTimeOffset.UtcNow, "A sign-in with a mailed code didn't start elevated.");

        // A password proves none of what the step-up code asks for, so its session starts without it.
        await TestAccountUtils.SetPassword(server, userId, cancellationToken);
        await client.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken);
        Assert.IsNull(await ElevatedUntil(client), "A password sign-in started elevated.");

        // Signed in, but without the step-up code, none of them goes through.
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => userController.SendChangeEmailToken(new() { Email = MagicLinkSignInUtils.NewTestEmail() }, cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => userController.TwoFactorAuth(new() { Enable = false }, cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => userController.TwoFactorAuth(new() { ResetSharedKey = true }, cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => userController.CreateWebAuthnCredential(EmptyAttestation, cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => userController.Delete(cancellationToken));
        Assert.IsTrue(await UserExists(server, userId), "A refused delete deleted the account.");

        // Reading the two-factor settings stays open, or the settings page would ask for a code just to show them, but the
        // authenticator key isn't in them: a code made from it is what turns two-factor on, with the right code or not.
        var twoFactorSettings = await userController.TwoFactorAuth(new(), cancellationToken);
        Assert.IsFalse(twoFactorSettings.IsTwoFactorEnabled);
        Assert.IsEmpty(twoFactorSettings.SharedKey ?? "");
        Assert.IsEmpty(twoFactorSettings.AuthenticatorUri ?? "");
        Assert.IsEmpty(twoFactorSettings.QrCode ?? "");

        var authenticatorKey = await AuthenticatorKeyOf(server, userId);
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => userController.TwoFactorAuth(new() { Enable = true, TwoFactorCode = TestAccountUtils.AuthenticatorCode(authenticatorKey) }, cancellationToken));

        // A passkey assertion that matches no stored credential fails the refresh rather than elevating the session.
        var storage = client.Services.GetRequiredService<IStorageService>();
        var refreshToken = await storage.GetItem("refresh_token");
        await Assert.ThrowsAsync<Exception>(() => identityController.Refresh(new() { RefreshToken = refreshToken, WebAuthnClientResponse = UnknownPasskeyAssertion }, cancellationToken));
        Assert.IsNull(await ElevatedUntil(client));

        // The code goes to the confirmed e-mail and nowhere else: no phone is confirmed, and no session of the account is
        // trusted with codes. The answer tells the user so.
        var sentTo = await userController.SendElevatedAccessToken(cancellationToken);
        Assert.IsTrue(sentTo.SentToEmail);
        Assert.IsFalse(sentTo.SentToPhoneNumber);
        Assert.IsFalse(sentTo.SentToOtherDevices);
        Assert.IsFalse((await ReadCurrentSession(client)).Trusted, "A session opened with a password is trusted with the next code.");

        // A code from the authenticator key doesn't elevate while two-factor is off...
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.Refresh(new()
        {
            RefreshToken = refreshToken,
            ElevatedAccessToken = TestAccountUtils.AuthenticatorCode(authenticatorKey)
        }, cancellationToken));

        // ...while the mailed code does: the settings then show the key, and adding a passkey gets past the guard.
        var stepUpCode = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.ElevatedAccess, cancellationToken);
        await client.AuthManager.RefreshToken(requestedBy: nameof(StepUpCodeGuardsSensitiveChanges), elevatedAccessToken: stepUpCode.Token);

        var shownKey = (await userController.TwoFactorAuth(new(), cancellationToken)).SharedKey;
        Assert.IsNotNull(shownKey);
        Assert.AreEqual(authenticatorKey, shownKey.Replace(" ", "").ToUpperInvariant());

        var enrolment = await Assert.ThrowsAsync<Exception>(() => userController.CreateWebAuthnCredential(EmptyAttestation, cancellationToken));
        Assert.IsNotInstanceOfType<ForbiddenException>(enrolment, "An elevated session can't add a passkey.");

        // A device that signed in with the second factor is trusted with codes, as long as it can actually receive them.
        // The account starts on a device of its own, whose session, opened with a mailed code, it keeps once two-factor is
        // on: a device that signs the same account in again signs its earlier session out.
        await using var oldDevice = server.CreateAppClient();
        var (twoFactorEmail, twoFactorUserId) = await TestAccountUtils.CreateAndSignIn(oldDevice, cancellationToken);
        //#if (signalR == true)
        var sessionOpenedWithAMailedCode = await ReadCurrentSession(oldDevice);
        //#endif
        await TestAccountUtils.SetPassword(server, twoFactorUserId, cancellationToken);
        var (sharedKey, _) = await TestAccountUtils.EnableTwoFactor(oldDevice, twoFactorEmail, cancellationToken);

        await using var phone = server.CreateAppClient();
        await TestAccountUtils.SignInWithTwoFactor(phone, twoFactorEmail, sharedKey, cancellationToken);
        var phoneSession = await ReadCurrentSession(phone);
        Assert.IsTrue(phoneSession.Trusted, "A session that passed the second factor isn't trusted with codes.");

        //#if (signalR == true)
        // Only a live hub connection reaches another device.
        await using var laptop = server.CreateAppClient();
        await TestAccountUtils.SignInWithTwoFactor(laptop, twoFactorEmail, sharedKey, cancellationToken);
        var laptopUserController = laptop.GetController<IUserController>();

        // Online and allowed to notify, the phone gets the code the laptop asks for, and the answer says so...
        var oldConnectionId = await SetReachability(server, sessionOpenedWithAMailedCode.Id, notificationsAllowed: true, connected: true);
        var phoneConnectionId = await SetReachability(server, phoneSession.Id, notificationsAllowed: true, connected: true);

        Assert.IsTrue((await laptopUserController.SendElevatedAccessToken(cancellationToken)).SentToOtherDevices);

        // ...and so does a sign-in code anyone can ask for, which never reaches the session the account kept from before
        // two-factor, opened with a mailed code.
        messagedConnectionIds.Clear();
        await using var anonymous = server.CreateAppClient();
        await anonymous.GetController<IIdentityController>().SendOtp(new() { Email = twoFactorEmail }, null, cancellationToken);

        Assert.Contains(phoneConnectionId!, messagedConnectionIds);
        Assert.DoesNotContain(oldConnectionId!, messagedConnectionIds);

        await AllowAnotherCodeRightAway(server, twoFactorUserId);

        // Muted or offline, the phone isn't named, so the user doesn't wait on a phone that never rings.
        await SetReachability(server, phoneSession.Id, notificationsAllowed: false, connected: true);
        Assert.IsFalse((await laptopUserController.SendElevatedAccessToken(cancellationToken)).SentToOtherDevices, "A muted device was named.");

        await AllowAnotherCodeRightAway(server, twoFactorUserId);
        await SetReachability(server, phoneSession.Id, notificationsAllowed: true, connected: false);
        Assert.IsFalse((await laptopUserController.SendElevatedAccessToken(cancellationToken)).SentToOtherDevices, "An offline device was named.");
        //#endif
    }

    private static JsonElement EmptyAttestation => JsonDocument.Parse("{}").RootElement;

    /// <summary>What a browser sends for a passkey, for a credential no account has.</summary>
    private static JsonElement UnknownPasskeyAssertion => JsonDocument.Parse(
        """
        {
            "id": "AQIDBA",
            "rawId": "AQIDBA",
            "type": "public-key",
            "response": {
                "authenticatorData": "BQYHCA",
                "clientDataJSON": "eyJoaSI6MX0",
                "signature": "CQoLDA",
                "userHandle": "DQ4PEA"
            }
        }
        """).RootElement;

    /// <summary>The authenticator key the database holds for <paramref name="userId"/>, as whoever got it some other way would have it.</summary>
    private static async Task<string> AuthenticatorKeyOf(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();

        var key = await userManager.GetAuthenticatorKeyAsync((await userManager.FindByIdAsync(userId.ToString()))!);
        Assert.IsFalse(string.IsNullOrWhiteSpace(key), "Reading the two-factor settings made no authenticator key.");

        return key;
    }

    private async Task<bool> UserExists(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AnyAsync(u => u.Id == userId, TestContext.CancellationToken);
    }

    /// <summary>Until when the access token <paramref name="client"/> holds is elevated, or null when it isn't.</summary>
    private static async Task<DateTimeOffset?> ElevatedUntil(AppClient client)
    {
        var accessToken = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");

        return IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetElevatedSessionExpiresOn();
    }

    /// <summary>The session behind the access token <paramref name="client"/> holds.</summary>
    private async Task<UserSession> ReadCurrentSession(AppClient client)
    {
        var accessToken = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");
        var sessionId = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetSessionId();

        await using var scope = client.Server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.AsNoTracking()
            .SingleAsync(us => us.Id == sessionId, TestContext.CancellationToken);
    }

    //#if (signalR == true)
    /// <summary>
    /// What a device needs to receive a code: notifications allowed, and a live hub connection. Returns the connection's id.
    /// </summary>
    private async Task<string?> SetReachability(AppTestServer server, Guid sessionId, bool notificationsAllowed, bool connected)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var session = await dbContext.UserSessions.SingleAsync(us => us.Id == sessionId, TestContext.CancellationToken);
        session.NotificationStatus = notificationsAllowed ? UserSessionNotificationStatus.Allowed : UserSessionNotificationStatus.Muted;
        session.SignalRConnectionId = connected ? Guid.NewGuid().ToString() : null;

        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return session.SignalRConnectionId;
    }

    /// <summary>A step-up code can't be asked for again right away; the test clears that wait between its deliveries.</summary>
    private async Task AllowAnotherCodeRightAway(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.ElevatedAccessTokenRequestedOn, (DateTimeOffset?)null), TestContext.CancellationToken);
    }
    //#endif
}
