//+:cnd:noEmit
using Boilerplate.Client.Core.Infrastructure.Services.DiagnosticLog;
using Microsoft.Extensions.Logging;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Several accounts signed in on one device, through the app's own AuthManager: each keeps its own session, signing out
/// of one leaves the others, and an account behind a PIN opens only with that PIN, which can't be guessed. The browser's
/// side of it is <see cref="DeviceAccountsTests"/>.
/// </summary>
[TestClass]
public class DeviceAccountsApiTests
{
    private const string Pin = "12ab34cd";
    private const string WrongPin = "87654321";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task DeviceAccounts()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using (var device = server.CreateAppClient())
        {
            var authManager = device.AuthManager;

            // Adding a second account keeps the first one signed in...
            var (firstEmail, firstUserId) = await TestAccountUtils.CreateAndSignIn(device, cancellationToken);
            var firstSessionId = (await CurrentUser(device)).GetSessionId();
            var firstUserName = (await device.GetController<IUserController>().GetCurrentUser(cancellationToken)).UserName;
            Assert.AreEqual(firstUserName, (await CurrentUser(device)).Identity!.Name);
            var firstAccountsError = $"The first account's error {Guid.NewGuid():N}";
            new DiagnosticLogger(TimeProvider.System).LogError("{Error}", firstAccountsError);
            var (_, secondUserId) = await TestAccountUtils.CreateAndAddAccount(device, cancellationToken);

            Assert.AreEqual(secondUserId, (await CurrentUser(device)).GetUserId());
            Assert.DoesNotContain(log => log.Message == firstAccountsError, DiagnosticLogger.Store, "The next account reads what the last one left in the device's log.");
            Assert.AreSequenceEqual(new[] { firstUserId }, await OtherAccountIds(device));
            Assert.AreEqual(firstUserName, (await authManager.GetOtherUserSessions()).Single().UserName, "An account kept before the app loaded its profile keeps its user name.");
            Assert.AreEqual(1, await CountSessions(server, firstUserId));

            // ...and switching back acts as the first account, on its own session.
            Assert.IsTrue(await authManager.SwitchAccount(firstUserId));
            Assert.AreEqual(firstSessionId, (await CurrentUser(device)).GetSessionId());
            Assert.AreEqual(firstUserId, (await device.GetController<IUserController>().GetCurrentUser(cancellationToken)).Id);
            Assert.AreSequenceEqual(new[] { secondUserId }, await OtherAccountIds(device));

            // A wrong password typed while signed in keeps the session she has, and counts once.
            await Assert.ThrowsAsync<KnownException>(() => authManager.SignIn(new() { Email = firstEmail, Password = "not-the-password" }, cancellationToken));
            Assert.AreEqual(1, await CountFailedSignIns(server, firstUserId));
            Assert.AreEqual(firstSessionId, (await CurrentUser(device)).GetSessionId());
            Assert.AreEqual(1, await CountSessions(server, firstUserId));

            // Signing in again, to the active account or to another one on the device, replaces its session instead of
            // leaving a stale one in her sessions list, and leaves the other accounts be.
            await SignInWithAMailedCode(device, firstEmail);
            Assert.AreNotEqual(firstSessionId, (await CurrentUser(device)).GetSessionId());
            Assert.AreEqual(1, await CountSessions(server, firstUserId));
            Assert.AreSequenceEqual(new[] { secondUserId }, await OtherAccountIds(device));
            Assert.AreEqual(1, await CountSessions(server, secondUserId));

            Assert.IsTrue(await authManager.SwitchAccount(secondUserId));
            await SignInWithAMailedCode(device, firstEmail);
            Assert.AreEqual(firstUserId, (await CurrentUser(device)).GetUserId());
            Assert.AreEqual(1, await CountSessions(server, firstUserId));
            Assert.AreSequenceEqual(new[] { secondUserId }, await OtherAccountIds(device));

            // Signing out ends only the active account, and the next one takes its place.
            await authManager.SignOut(cancellationToken);
            Assert.AreEqual(0, await CountSessions(server, firstUserId));
            Assert.AreEqual(1, await CountSessions(server, secondUserId));
            Assert.AreEqual(secondUserId, (await CurrentUser(device)).GetUserId());
            Assert.IsEmpty(await OtherAccountIds(device));

            // "Sign out of all" ends the sessions of the accounts that weren't active too, so a shared device keeps no one signed in.
            var (_, thirdUserId) = await TestAccountUtils.CreateAndAddAccount(device, cancellationToken);
            await authManager.SignOutAll(cancellationToken);

            Assert.IsFalse((await CurrentUser(device)).IsAuthenticated());
            Assert.IsEmpty(await OtherAccountIds(device));
            Assert.AreEqual(0, await CountSessions(server, secondUserId));
            Assert.AreEqual(0, await CountSessions(server, thirdUserId));
        }

        await using (var device = server.CreateAppClient())
        {
            var authManager = device.AuthManager;
            var storage = device.Services.GetRequiredService<IStorageService>();

            var (email, userId) = await TestAccountUtils.CreateAndSignIn(device, cancellationToken);
            var sessionId = (await CurrentUser(device)).GetSessionId();
            var refreshToken = await storage.GetItem("refresh_token");

            // An account without a PIN can't be locked: it would have no way back.
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => authManager.Lock());

            // With a PIN, once another account is signed in on the device, nobody at the device can switch into it without
            // the PIN, nor read its tokens from storage.
            await authManager.SetPin(Pin);
            var (_, otherUserId) = await TestAccountUtils.CreateAndAddAccount(device, cancellationToken);

            Assert.IsFalse(await authManager.HasPin(), "The PIN belongs to the account that set it.");
            Assert.DoesNotContain(refreshToken!, await StoredSessions(storage));
            //#if (notification == true)
            Assert.DoesNotContain(sessionId, await authManager.GetDeviceSessionIds(), "A code pushed for the account behind the PIN would open it on this device.");
            //#endif

            Assert.IsFalse(await authManager.SwitchAccount(userId));
            Assert.IsFalse(await authManager.SwitchAccount(userId, WrongPin));
            Assert.AreEqual(otherUserId, (await CurrentUser(device)).GetUserId());

            // Signing out of the other account doesn't hand the device to the one behind the PIN.
            await authManager.SignOut(cancellationToken);
            Assert.IsFalse((await CurrentUser(device)).IsAuthenticated());
            Assert.AreSequenceEqual(new[] { userId }, await OtherAccountIds(device));
            Assert.AreEqual(1, await CountSessions(server, userId));

            // The PIN opens the account's own session, and comes back with it, so the account locks again the next time.
            Assert.IsTrue(await authManager.SwitchAccount(userId, Pin));
            Assert.AreEqual(sessionId, (await CurrentUser(device)).GetSessionId());
            Assert.AreEqual(userId, (await device.GetController<IUserController>().GetCurrentUser(cancellationToken)).Id);
            Assert.IsTrue(await authManager.HasPin());
            //#if (notification == true)
            Assert.Contains(sessionId, await authManager.GetDeviceSessionIds());
            //#endif

            // Locking leaves no account active, the session alive, and the tokens out of storage's reach.
            await authManager.Lock();
            Assert.IsFalse((await CurrentUser(device)).IsAuthenticated());
            Assert.DoesNotContain(refreshToken!, await StoredSessions(storage));
            Assert.AreSequenceEqual(new[] { userId }, await OtherAccountIds(device));
            Assert.AreEqual(1, await CountSessions(server, userId), "Locking isn't signing out.");

            Assert.IsFalse(await authManager.SwitchAccount(userId, WrongPin));
            Assert.IsTrue(await authManager.SwitchAccount(userId, Pin));
            Assert.AreEqual(sessionId, (await CurrentUser(device)).GetSessionId());

            await authManager.Lock();
            Assert.AreEqual(0, (await authManager.GetOtherUserSessions()).Single().FailedPinAttempts, "The right PIN starts the count of wrong ones over.");

            // She forgot her PIN: signing in again gets her back in, and the PIN is gone.
            await SignInWithAMailedCode(device, email);
            Assert.AreEqual(userId, (await CurrentUser(device)).GetUserId());
            Assert.IsFalse(await authManager.HasPin());

            // A PIN can't be guessed: once the allowed attempts run out, the account leaves the device.
            await authManager.SetPin(Pin);
            await authManager.Lock();

            for (var attempt = 1; attempt < AccountPinCipher.MaxFailedAttempts; attempt++)
            {
                Assert.IsFalse(await authManager.SwitchAccount(userId, WrongPin));
            }

            Assert.AreSequenceEqual(new[] { userId }, await OtherAccountIds(device), "The account stays until the last allowed attempt.");

            Assert.IsFalse(await authManager.SwitchAccount(userId, WrongPin));
            Assert.IsEmpty(await OtherAccountIds(device));
            Assert.IsFalse(await authManager.SwitchAccount(userId, Pin));
        }

        // A renewal that starts just as she locks her account doesn't open the other one on the device.
        await using (var device = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(device, cancellationToken);
            await TestAccountUtils.CreateAndAddAccount(device, cancellationToken);
            await device.AuthManager.SetPin(Pin);
            await device.AuthManager.Lock();

            Assert.IsNull(await device.AuthManager.RefreshToken(requestedBy: nameof(DeviceAccounts)));
            Assert.IsFalse((await CurrentUser(device)).IsAuthenticated());
            Assert.HasCount(2, await OtherAccountIds(device));
        }
    }

    private async Task SignInWithAMailedCode(AppClient device, string email)
    {
        await device.GetController<IIdentityController>().SendOtp(new() { Email = email }, null, TestContext.CancellationToken);

        var otp = await device.Server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.Otp, TestContext.CancellationToken);

        Assert.IsFalse(await device.AuthManager.SignIn(new() { Email = email, Otp = otp.Token }, TestContext.CancellationToken));
    }

    private static async Task<ClaimsPrincipal> CurrentUser(AppClient device) => (await device.AuthManager.GetAuthenticationStateAsync()).User;

    private static async Task<Guid[]> OtherAccountIds(AppClient device) => [.. (await device.AuthManager.GetOtherUserSessions()).Select(userSession => userSession.UserId)];

    /// <summary>What the device keeps about its other accounts, persistent or not.</summary>
    private static async Task<string> StoredSessions(IStorageService storage) => $"{await storage.GetItem("user_sessions")}{await storage.GetItem("temp_user_sessions")}";

    private async Task<int> CountFailedSignIns(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(u => u.Id == userId).Select(u => u.AccessFailedCount).SingleAsync(TestContext.CancellationToken);
    }

    private async Task<int> CountSessions(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.CountAsync(us => us.UserId == userId, TestContext.CancellationToken);
    }
}
