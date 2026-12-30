using Microsoft.JSInterop;
using Microsoft.Extensions.Time.Testing;
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A signed-in user stays signed in as her five-minute access token is refreshed, with the "remember me" she chose, and
/// through a refresh whose answer got lost on a flaky network. A refresh token that was stolen, already rotated, or
/// signed out is refused, and the two kinds of token can't stand in for each other.
/// </summary>
[TestClass]
public class SessionLifetimeTests
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task SessionLifetime()
    {
        var cancellationToken = TestContext.CancellationToken;

        // One clock for the api, which issues, rotates and expires the tokens, and for the client, which refreshes them.
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock))).Start(cancellationToken);

        string email;
        await using (var signUpClient = server.CreateAppClient())
        {
            (email, var userId) = await TestAccountUtils.CreateAndSignIn(signUpClient, cancellationToken);
            await TestAccountUtils.SetPassword(server, userId, cancellationToken);
        }

        List<AppClient> devices = [];

        // Each step signs in on a device of its own, so the sessions it rotates and replays are its own.
        async Task<(AppClient Device, Guid SessionId, string RefreshToken)> SignInOnANewDevice(bool rememberMe = true)
        {
            var device = server.CreateAppClient();
            devices.Add(device);

            Assert.IsFalse(await device.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password, RememberMe = rememberMe }, cancellationToken));

            var storage = device.Services.GetRequiredService<IStorageService>();
            var sessionId = IAuthTokenProvider.ParseAccessToken(await storage.GetItem("access_token"), validateExpiry: false).GetSessionId();

            return (device, sessionId, (await storage.GetItem("refresh_token"))!);
        }

        try
        {
            // "Remember me" holds after a refresh: unchecked, nothing stays on a shared computer for the next person to find.
            foreach (var rememberMe in (bool[])[false, true])
            {
                var (device, _, _) = await SignInOnANewDevice(rememberMe);
                var storage = device.Services.GetRequiredService<IStorageService>();

                Assert.IsFalse(string.IsNullOrWhiteSpace(await device.AuthManager.RefreshToken(requestedBy: nameof(SessionLifetime))));
                Assert.AreEqual(rememberMe, await storage.IsPersistent("refresh_token"), $"Remember me: {rememberMe}");
                Assert.AreEqual(rememberMe, await storage.IsPersistent("access_token"), $"Remember me: {rememberMe}");
            }

            // A refresh hands out a new refresh token, and the session shows when it was last used.
            var rotating = await SignInOnANewDevice();
            clock.Advance(RefreshInterval);

            var rotated = await Refresh(rotating.Device, rotating.RefreshToken);
            Assert.AreNotEqual(rotating.RefreshToken, rotated.RefreshToken, "The refresh token wasn't replaced.");
            Assert.AreEqual(clock.GetUtcNow().ToUnixTimeSeconds(), (await ReadSession(server, rotating.SessionId))!.RenewedOn);

            // A refresh token used again after it was replaced is a stolen copy: refused, and the session ends for the thief too.
            var replayed = await SignInOnANewDevice();
            clock.Advance(RefreshInterval);
            await Refresh(replayed.Device, replayed.RefreshToken);
            clock.Advance(RefreshInterval);

            var refused = await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => Refresh(replayed.Device, replayed.RefreshToken));
            Assert.AreEqual(AppStrings.SessionNoLongerValidMessage, refused.Message);
            Assert.IsNull(await ReadSession(server, replayed.SessionId), "A replayed refresh token left its session alive.");

            // A device whose answer to a refresh was lost retries a few seconds later with the token it still has, and stays signed in...
            var flaky = await SignInOnANewDevice();
            clock.Advance(RefreshInterval);
            await Refresh(flaky.Device, flaky.RefreshToken);
            clock.Advance(TimeSpan.FromSeconds(3));

            Assert.IsNotNull((await Refresh(flaky.Device, flaky.RefreshToken)).AccessToken, "A retry after a lost answer signed the device out.");

            // ...but only with the token the last refresh replaced, not an older one.
            var older = await SignInOnANewDevice();
            clock.Advance(RefreshInterval);
            var firstRotation = await Refresh(older.Device, older.RefreshToken);
            clock.Advance(RefreshInterval);
            await Refresh(older.Device, firstRotation.RefreshToken);
            clock.Advance(TimeSpan.FromSeconds(3));

            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => Refresh(older.Device, older.RefreshToken));
            Assert.IsNull(await ReadSession(server, older.SessionId));

            // Signing out ends the session on the server, so its refresh token can't be used again; a bogus token ends nothing.
            var signingOut = await SignInOnANewDevice();
            var identityController = signingOut.Device.GetController<IIdentityController>();

            await identityController.RevokeRefreshToken(new() { RefreshToken = "not-a-refresh-token" }, cancellationToken);
            Assert.IsNotNull(await ReadSession(server, signingOut.SessionId));

            await identityController.RevokeRefreshToken(new() { RefreshToken = signingOut.RefreshToken }, cancellationToken);
            Assert.IsNull(await ReadSession(server, signingOut.SessionId));
            refused = await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => Refresh(signingOut.Device, signingOut.RefreshToken));
            Assert.AreEqual(AppStrings.SessionNoLongerValidMessage, refused.Message);

            // A device that wasn't used for as long as a session lasts reads the same.
            var unused = await SignInOnANewDevice();
            clock.Advance(TimeSpan.FromDays(15));

            refused = await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => Refresh(unused.Device, unused.RefreshToken));
            Assert.AreEqual(AppStrings.SessionNoLongerValidMessage, refused.Message);

            // A leaked five-minute access token doesn't buy a two-week session, and doesn't sign the real user out either...
            var leaked = await SignInOnANewDevice();
            var leakedStorage = leaked.Device.Services.GetRequiredService<IStorageService>();

            await Assert.ThrowsExactlyAsync<UnauthorizedException>(async () => await Refresh(leaked.Device, (await leakedStorage.GetItem("access_token"))!));
            Assert.IsNotNull(await ReadSession(server, leaked.SessionId));

            // ...and a stolen refresh token doesn't work as an access token.
            var userController = leaked.Device.GetController<IUserController>();
            Assert.AreEqual(email, (await userController.GetCurrentUser(cancellationToken)).Email, ignoreCase: true);

            await leakedStorage.SetItem("access_token", leaked.RefreshToken);
            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => userController.GetCurrentUser(cancellationToken));
        }
        finally
        {
            foreach (var device in devices)
            {
                await device.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// The app reports its device as it starts. When the session was ended from another device, that signs this one out,
    /// instead of telling the person that a resource wasn't found.
    /// </summary>
    [TestMethod]
    public async Task ReportingAnEndedSession_Should_SignItsDeviceOut()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        // A device's app, whose JavaScript runs: without it the app never refreshes a token (See AuthDelegatingHandler).
        await server.Build(configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Scoped(_ => A.Fake<IJSRuntime>()))).Start(cancellationToken);

        await using var device = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(device, cancellationToken);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.Where(session => session.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        }

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => device.GetController<IUserController>().UpdateSession(new(), cancellationToken));
        Assert.IsNull(await device.Services.GetRequiredService<IStorageService>().GetItem("access_token"), "The device still holds the ended session's token.");
    }

    private Task<TokenResponseDto> Refresh(AppClient device, string refreshToken)
    {
        return device.GetController<IIdentityController>().Refresh(new() { RefreshToken = refreshToken }, TestContext.CancellationToken);
    }

    private async Task<UserSession?> ReadSession(AppTestServer server, Guid sessionId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.AsNoTracking()
            .SingleOrDefaultAsync(us => us.Id == sessionId, TestContext.CancellationToken);
    }
}
