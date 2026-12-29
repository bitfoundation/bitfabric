//+:cnd:noEmit
//#if (signalR == true)
using System.Text.Json;
//#endif
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Identity.Dtos;
//#if (signalR == true)
using Microsoft.AspNetCore.SignalR.Client;
using Boilerplate.Tests.Features.SignalR;
//#endif
//#if (notification == true)
using Boilerplate.Shared.Features.PushNotification;
//#endif

namespace Boilerplate.Tests.Features.Identity;

public enum AccountChange { NewPassword, PasswordReset, NewEmail, NewPhoneNumber, TwoFactorOn, TwoFactorOff, NewAuthenticatorKey }

/// <summary>
/// A new password ends the account's other sessions at once: they leave its list, the apps open in them sign out, and later
/// codes go to the devices still signed in. The same goes for a reset, a new email or phone number and each change of
/// two-factor. The device the change is made on goes out at its next refresh. Signing out of all other devices in Settings
/// ends the same sessions, and this device stays signed in.
/// </summary>
[TestClass]
public class AnAccountChangeSignsOutItsOtherDevicesTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow(AccountChange.NewPassword, DisplayName = "a new password")]
    [DataRow(AccountChange.PasswordReset, DisplayName = "a reset")]
    [DataRow(AccountChange.NewEmail, DisplayName = "a new email")]
    [DataRow(AccountChange.NewPhoneNumber, DisplayName = "a new phone number")]
    [DataRow(AccountChange.TwoFactorOn, DisplayName = "two-factor on")]
    [DataRow(AccountChange.TwoFactorOff, DisplayName = "two-factor off")]
    [DataRow(AccountChange.NewAuthenticatorKey, DisplayName = "a new authenticator key")]
    public async Task AnAccountChange_Should_SignOutTheOtherDevicesAtOnce(AccountChange change)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        //#if (notification == true)
        var pushSender = new FakePushSender();
        var otherDeviceId = $"push-{Guid.NewGuid():N}";
        //#endif
        await server.Build(configureTestServices: services =>
        {
            //#if (notification == true)
            pushSender.ReplaceIn(services);
            //#endif
        }).Start(cancellationToken);

        await using var ownDevice = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(ownDevice, cancellationToken);
        await TestAccountUtils.SetPassword(server, userId, cancellationToken);

        await using var otherDevice = server.CreateAppClient();

        if (change is AccountChange.TwoFactorOff or AccountChange.NewAuthenticatorKey)
        {
            var sharedKey = await TestAccountUtils.EnableTwoFactorAndSignInWithIt(ownDevice, email, userId, cancellationToken);
            await TestAccountUtils.SignInWithTwoFactor(otherDevice, email, sharedKey, cancellationToken);
        }
        else
        {
            await otherDevice.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken);
        }

        var ownSessionId = await SessionIdOf(ownDevice);
        var otherSessionId = await SessionIdOf(otherDevice);

        //#if (notification == true)
        await TrustAndAllowNotifications(server, otherSessionId);
        await otherDevice.GetController<IPushNotificationController>().Subscribe(new() { DeviceId = otherDeviceId, Platform = "fcmV1", PushChannel = otherDeviceId }, cancellationToken);
        //#endif

        //#if (signalR == true)
        var otherToken = await otherDevice.Services.GetRequiredService<IStorageService>().GetItem("access_token");
        await using var otherConnection = SignedOutDevicesLeaveTheHubTests.CreateHubConnection(server, otherToken);
        var revoked = WhenRevoked(otherConnection);
        await otherConnection.StartAsync(cancellationToken);
        await otherConnection.InvokeAsync(SharedAppMessages.ChangeAuthenticationState, otherToken, cancellationToken);
        //#endif

        email = await Make(change, ownDevice, email, cancellationToken);

        Assert.DoesNotContain(otherSessionId, await SessionsOf(server, userId), "The other device is still among the account's sessions.");
        Assert.AreEqual(userId, await WhoEndedASessionOf(server, userId), "The activity log doesn't have the session as ended by its owner.");

        //#if (signalR == true)
        Assert.AreEqual(otherSessionId, await revoked.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken), "The app open on the other device isn't told it is signed out.");
        //#endif

        //#if (notification == true)
        // The codes of the change itself were sent before it.
        await server.WaitForBackgroundJobsToComplete(cancellationToken);
        var sentBefore = pushSender.Sent.Count(push => push.PushChannel == otherDeviceId);

        await using (var anyone = server.CreateAppClient())
        {
            await anyone.GetController<IIdentityController>().SendOtp(new() { Email = email }, null, cancellationToken);
        }

        await server.WaitForBackgroundJobsToComplete(cancellationToken);
        Assert.AreEqual(sentBefore, pushSender.Sent.Count(push => push.PushChannel == otherDeviceId), "A sign-in code went to a device that is signed out.");
        //#endif

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => Refresh(otherDevice));

        // Nobody is signed in to reset a password, so a reset spares no device.
        if (change is not AccountChange.PasswordReset)
        {
            Assert.Contains(ownSessionId, await SessionsOf(server, userId), "The device the change was made on was signed out in the middle of it.");
        }

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => Refresh(ownDevice));
        Assert.IsEmpty(await SessionsOf(server, userId));
    }

    [TestMethod]
    public async Task SigningOutOfAllOtherDevices_Should_KeepThisOne()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var ownDevice = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(ownDevice, cancellationToken);
        await TestAccountUtils.SetPassword(server, userId, cancellationToken);

        await using var firstDevice = server.CreateAppClient();
        await using var secondDevice = server.CreateAppClient();
        await firstDevice.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken);
        await secondDevice.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken);

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => firstDevice.GetController<IUserController>().RevokeOtherSessions(cancellationToken), "A password alone signed the other devices out.");
        Assert.HasCount(3, await SessionsOf(server, userId));

        await ownDevice.GetController<IUserController>().RevokeOtherSessions(cancellationToken);

        Assert.AreSequenceEqual(new[] { await SessionIdOf(ownDevice) }, await SessionsOf(server, userId));
        Assert.AreEqual(userId, await WhoEndedASessionOf(server, userId));
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => Refresh(firstDevice));
        Assert.IsNotNull((await Refresh(ownDevice)).AccessToken);
    }

    /// <summary>Returns the account's email after the change.</summary>
    private static async Task<string> Make(AccountChange change, AppClient device, string email, CancellationToken cancellationToken)
    {
        const string newPassword = "N3w-P@ssw0rdP@ssw0rd";
        var user = device.GetController<IUserController>();

        switch (change)
        {
            case AccountChange.NewPassword:
                await user.ChangePassword(new() { OldPassword = TestAccountUtils.Password, NewPassword = newPassword, ConfirmPassword = newPassword }, cancellationToken);
                break;

            case AccountChange.PasswordReset:
                await using (var anyone = device.Server.CreateAppClient())
                {
                    var identity = anyone.GetController<IIdentityController>();
                    await identity.SendResetPasswordToken(new() { Email = email }, cancellationToken);
                    var code = await device.Server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.ResetPassword, cancellationToken);
                    await identity.ResetPassword(new() { Email = email, Token = code.Token, Password = newPassword, ConfirmPassword = newPassword }, cancellationToken);
                }
                break;

            case AccountChange.NewEmail:
                await TestAccountUtils.Elevate(device, email, cancellationToken);
                var newEmail = MagicLinkSignInUtils.NewTestEmail();
                await user.SendChangeEmailToken(new() { Email = newEmail }, cancellationToken);
                var emailCode = await device.Server.WaitForCapturedEmail(newEmail, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);
                await user.ChangeEmail(new() { Email = newEmail, Token = emailCode.Token }, cancellationToken);
                return newEmail;

            case AccountChange.NewPhoneNumber:
                await TestAccountUtils.Elevate(device, email, cancellationToken);
                var phoneNumber = FormattableString.Invariant($"+3161{Random.Shared.Next(1_000_000, 10_000_000)}");
                await user.SendChangePhoneNumberToken(new() { PhoneNumber = phoneNumber }, cancellationToken);
                var sms = await device.Server.WaitForCapturedSms(phoneNumber, cancellationToken);
                await user.ChangePhoneNumber(new() { PhoneNumber = phoneNumber, Token = sms.MessageText.Split('#')[^1] }, cancellationToken);
                break;

            case AccountChange.TwoFactorOn:
                await TestAccountUtils.EnableTwoFactor(device, email, cancellationToken);
                break;

            case AccountChange.TwoFactorOff:
                await user.TwoFactorAuth(new() { Enable = false }, cancellationToken);
                break;

            case AccountChange.NewAuthenticatorKey:
                await user.TwoFactorAuth(new() { ResetSharedKey = true }, cancellationToken);
                break;
        }

        return email;
    }

    //#if (signalR == true)
    /// <summary>The session named by the first <see cref="SharedAppMessages.SESSION_REVOKED"/> that reaches the connection.</summary>
    private static Task<Guid> WhenRevoked(HubConnection hubConnection)
    {
        var revoked = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);

        hubConnection.On<string, JsonElement?>(SharedAppMessages.PUBLISH_MESSAGE, (message, payload) =>
        {
            if (message is SharedAppMessages.SESSION_REVOKED)
            {
                revoked.TrySetResult(payload!.Value.GetGuid());
            }
        });

        return revoked.Task;
    }
    //#endif

    private async Task<TokenResponseDto> Refresh(AppClient device)
    {
        var refreshToken = await device.Services.GetRequiredService<IStorageService>().GetItem("refresh_token");

        return await device.GetController<IIdentityController>().Refresh(new() { RefreshToken = refreshToken }, TestContext.CancellationToken);
    }

    private async Task<Guid[]> SessionsOf(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.Where(session => session.UserId == userId).Select(session => session.Id).ToArrayAsync(TestContext.CancellationToken);
    }

    private async Task<Guid?> WhoEndedASessionOf(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        // A reset ends every session of the account, each with a row.
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.IgnoreQueryFilters()
            .Where(row => row.AboutUserId == userId && row.Action == AuditAction.SessionRevoked).Select(row => row.UserId).Distinct().SingleAsync(TestContext.CancellationToken);
    }

    //#if (notification == true)
    /// <summary>A device signed in with a passkey, say, that allowed notifications: the kind that gets the account's codes.</summary>
    private async Task TrustAndAllowNotifications(AppTestServer server, Guid sessionId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.Where(session => session.Id == sessionId)
            .ExecuteUpdateAsync(session => session
                .SetProperty(s => s.Trusted, true)
                .SetProperty(s => s.NotificationStatus, UserSessionNotificationStatus.Allowed), TestContext.CancellationToken);
    }
    //#endif

    private static async Task<Guid> SessionIdOf(AppClient device)
    {
        var accessToken = await device.Services.GetRequiredService<IStorageService>().GetItem("access_token");

        return IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetSessionId();
    }
}
