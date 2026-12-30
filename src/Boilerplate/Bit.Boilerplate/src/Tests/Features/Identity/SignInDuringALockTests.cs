using System.Web;
using System.Security.Cryptography;
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// An account's lock holds what somebody types: the password, a six-digit code and the second step. What nobody types, a
/// passkey, an outside provider and the mailed link, signs in while the lock lasts and leaves it as it is.
/// </summary>
[TestClass]
public class SignInDuringALockTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AProvider_Should_SignInDuringTheLock()
    {
        using var providers = new IdTokenStandIn();
        await using var account = await LockedAccount.Create(providers, TestContext.CancellationToken);

        var signInPage = await account.UseGoogle();

        // Codes typed meanwhile are refused, and leave the provider's sign-in as it is.
        for (var i = 0; i < 6; i++)
        {
            await account.IsRefusedAsLocked(api => api.SignIn(new() { Email = account.Email, Otp = $"00000{i}" }, TestContext.CancellationToken));
        }

        var tokens = await account.Api.SignIn(signInPage, TestContext.CancellationToken);
        Assert.IsFalse(string.IsNullOrEmpty(tokens.AccessToken), "Google didn't sign in.");

        await account.IsStillLockedForTheRest();
    }

    [TestMethod]
    public async Task APasskey_Should_SignInDuringTheLock()
    {
        using var providers = new IdTokenStandIn();
        await using var account = await LockedAccount.Create(providers, TestContext.CancellationToken);

        var tokens = await account.UseThePasskey();
        Assert.IsFalse(string.IsNullOrEmpty(tokens.AccessToken), "The passkey didn't sign in.");

        await account.IsStillLockedForTheRest();
    }

    /// <summary>The link works in another browser than the one that asked for it, while the six digits beside it wait for the lock's end.</summary>
    [TestMethod]
    [DataRow(true, DisplayName = "asked for before the lock")]
    [DataRow(false, DisplayName = "asked for during the lock")]
    public async Task AMailedLink_Should_SignInDuringTheLock(bool askedBefore)
    {
        var cancellationToken = TestContext.CancellationToken;
        using var providers = new IdTokenStandIn();
        await using var account = await LockedAccount.Create(providers, cancellationToken, askForACodeFirst: askedBefore);

        if (askedBefore is false)
        {
            await account.Api.SendOtp(new() { Email = account.Email }, null, cancellationToken);
        }

        var mailed = await account.Server.WaitForCapturedEmail(account.Email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
        await account.IsRefusedAsLocked(api => api.SignIn(new() { Email = account.Email, Otp = mailed.Token }, cancellationToken));

        await using var anotherBrowser = account.Server.CreateAppClient();
        var link = LockedAccount.SignInPageOf(mailed.Link!.PathAndQuery);
        var tokens = await anotherBrowser.GetController<IIdentityController>().SignIn(link, cancellationToken);
        Assert.IsFalse(string.IsNullOrEmpty(tokens.AccessToken), "The mailed link didn't sign in.");

        await account.IsStillLockedForTheRest();

        var usedUp = await Assert.ThrowsExactlyAsync<BadRequestException>(() => account.Api.SignIn(link, cancellationToken));
        Assert.AreEqual(nameof(AppStrings.ExpiredToken), usedUp.Key, "A used link says it is used, with the account locked too.");
    }

    /// <summary>A text or a notification has six digits only, so an account without a confirmed email is told of the lock, and nothing is sent.</summary>
    [TestMethod]
    [DataRow(false, DisplayName = "a phone")]
    [DataRow(true, DisplayName = "a phone and a trusted device")]
    public async Task AnAccountWithoutAnEmail_Should_BeToldOfTheLock(bool hasATrustedDevice)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);
        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        var phoneNumber = $"+1202{Random.Shared.Next(200, 1000)}{Random.Shared.Next(1000, 10000)}";
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { PhoneNumber = phoneNumber }, null, cancellationToken));
        var confirmation = await server.WaitForCapturedSms(phoneNumber, cancellationToken);
        await identityController.ConfirmPhone(new() { PhoneNumber = phoneNumber, Token = Regex.Match(confirmation.MessageText, @"\d{6}").Value }, cancellationToken);

        if (hasATrustedDevice)
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await dbContext.Users.SingleAsync(user => user.PhoneNumber == phoneNumber, cancellationToken);
            await dbContext.UserSessions.Where(session => session.UserId == user.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.Trusted, true), cancellationToken);
        }

        for (var i = 0; i < 5; i++)
        {
            await Assert.ThrowsAsync<KnownException>(() => identityController.SignIn(new() { PhoneNumber = phoneNumber, Password = $"An0ther-P@ssw0rd-{i}" }, cancellationToken));
        }

        var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { PhoneNumber = phoneNumber }, null, cancellationToken));
        Assert.AreEqual(nameof(AppStrings.UserLockedOut), refused.Key);
        Assert.IsTrue(refused.TryGetExtensionDataValue<TimeSpan>("TryAgainIn", out var tryAgainIn) && tryAgainIn > TimeSpan.Zero, "The refusal doesn't say how long to wait.");
        Assert.HasCount(1, server.ApiApp.Services.GetRequiredService<SmsCaptureStore>().Captured.Where(sms => sms.PhoneNumber == phoneNumber), "A code was texted during the lock.");
    }

    /// <summary>
    /// The first step passes, and the second one answers with the lock and how long it lasts: no code is sent, none is
    /// taken, and a recovery code is still good afterwards.
    /// </summary>
    [TestMethod]
    public async Task TheLock_Should_HoldTheSecondStep()
    {
        var cancellationToken = TestContext.CancellationToken;
        using var providers = new IdTokenStandIn();
        await using var account = await LockedAccount.Create(providers, cancellationToken, twoFactor: true, askForACodeFirst: true);

        var mailed = await account.Server.WaitForCapturedEmail(account.Email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
        string[] secondCodes = [account.AnotherCode, account.RightCode, account.RecoveryCode];

        // The link first, as Google's sign-in replaces it.
        foreach (var way in (string[])["mailed link", "Google"])
        {
            var signInPage = way is "Google" ? await account.UseGoogle() : LockedAccount.SignInPageOf(mailed.Link!.PathAndQuery);

            Assert.IsTrue((await account.Api.SignIn(signInPage, cancellationToken)).RequiresTwoFactor, way);
            await account.IsRefusedAsLocked(api => api.SendTwoFactorToken(signInPage, cancellationToken), way);

            foreach (var secondCode in secondCodes)
            {
                signInPage.TwoFactorCode = secondCode;
                await account.IsRefusedAsLocked(api => api.SignIn(signInPage, cancellationToken), $"{way}, {secondCode}");
            }
        }

        Assert.IsTrue((await account.UseThePasskey()).RequiresTwoFactor, "passkey");
        await account.IsRefusedAsLocked(async api => await api.VerifyWebAuthAndSendTwoFactorToken(await account.PasskeyAnswer(), cancellationToken), "passkey");
        foreach (var secondCode in secondCodes)
        {
            await account.IsRefusedAsLocked(_ => account.UseThePasskey(secondCode), $"passkey, {secondCode}");
        }

        Assert.DoesNotContain(e => e.Kind is CapturedEmailKind.TwoFactor, account.Server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured, "A second code was mailed during the lock.");
        await account.IsStillLockedForTheRest();

        await account.EndLock();
        Assert.IsFalse(string.IsNullOrEmpty((await account.UseThePasskey(account.RecoveryCode)).AccessToken), "The recovery code was used up during the lock.");
    }

    /// <summary>Second codes count toward the lock after a provider as they do after a password.</summary>
    [TestMethod]
    public async Task SecondCodesAfterAProvider_Should_CountTowardTheLock()
    {
        var cancellationToken = TestContext.CancellationToken;
        using var providers = new IdTokenStandIn();
        await using var account = await LockedAccount.Create(providers, cancellationToken, twoFactor: true, locked: false);

        var signInPage = await account.UseGoogle();
        signInPage.TwoFactorCode = account.AnotherCode;
        for (var i = 0; i < 4; i++)
        {
            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => account.Api.SignIn(signInPage, cancellationToken), $"Second code {i + 1}.");
        }
        await account.IsRefusedAsLocked(api => api.SignIn(signInPage, cancellationToken));

        signInPage.TwoFactorCode = account.RightCode;
        await account.IsRefusedAsLocked(api => api.SignIn(signInPage, cancellationToken));
        await account.IsStillLockedForTheRest();
    }

    /// <summary>An account with a password, a passkey and Google, locked by five passwords that aren't its own.</summary>
    private sealed class LockedAccount : IAsyncDisposable
    {
        private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        private readonly byte[] credentialId = RandomNumberGenerator.GetBytes(16);
        private readonly string googleSubject = Guid.NewGuid().ToString("N");

        private Guid userId;
        private AppClient client = default!;
        private AppClient device = default!;
        private IdTokenStandIn providers = default!;
        private byte[] userHandle = default!;
        private DateTimeOffset? lockedUntil;
        private string? sharedKey;
        private CancellationToken cancellationToken;

        public AppTestServer Server { get; } = new();
        public string Email { get; private set; } = default!;
        public string RecoveryCode { get; private set; } = default!;
        public string RightCode => TestAccountUtils.AuthenticatorCode(sharedKey!);
        public string AnotherCode => RightCode == "000000" ? "000001" : "000000";

        /// <summary>A device nobody is signed in on.</summary>
        public IIdentityController Api => device.GetController<IIdentityController>();

        public static async Task<LockedAccount> Create(IdTokenStandIn providers, CancellationToken cancellationToken, bool twoFactor = false, bool locked = true, bool askForACodeFirst = false)
        {
            var account = new LockedAccount { providers = providers, cancellationToken = cancellationToken };

            await account.Server.Build(configureTestServices: providers.Serve, configureTestConfiguration: providers.Configure).Start(cancellationToken);
            account.client = account.Server.CreateAppClient();
            account.device = account.Server.CreateAppClient();

            (account.Email, account.userId) = await TestAccountUtils.CreateAndSignIn(account.client, cancellationToken);
            await TestAccountUtils.SetPassword(account.Server, account.userId, cancellationToken);

            var userController = account.client.GetController<IUserController>();
            var options = await userController.GetWebAuthnCredentialOptions(cancellationToken);
            await userController.CreateWebAuthnCredential(NativeAppPasskeysTests.Attestation(options, account.RpId, account.credentialId, account.key, $"https://{account.RpId}"), cancellationToken);
            account.userHandle = NativeAppPasskeysTests.UserHandle(options);

            if (twoFactor)
            {
                (account.sharedKey, var recoveryCodes) = await TestAccountUtils.EnableTwoFactor(account.client, account.Email, cancellationToken);
                account.RecoveryCode = recoveryCodes[0];
            }

            if (askForACodeFirst)
            {
                await account.Api.SendOtp(new() { Email = account.Email }, null, cancellationToken);
            }

            for (var i = 0; locked && i < 5; i++)
            {
                await Assert.ThrowsAsync<KnownException>(() => account.Api.SignIn(new() { Email = account.Email, Password = $"An0ther-P@ssw0rd-{i}" }, cancellationToken));
            }

            account.lockedUntil = await account.ReadLockoutEnd();
            Assert.AreEqual(locked, account.lockedUntil > DateTimeOffset.UtcNow);

            return account;
        }

        private string RpId => Server.WebAppAddress.Host;

        /// <summary>Signs in at Google, and returns what the sign-in page it ends on sends.</summary>
        public async Task<SignInRequestDto> UseGoogle() =>
            SignInPageOf(await Api.SignInWithIdToken(new() { Provider = "Google", IdToken = providers.Google(googleSubject, Email) }, cancellationToken));

        /// <summary>What the sign-in page sends when it is opened at <paramref name="address"/>.</summary>
        public static SignInRequestDto SignInPageOf(string address)
        {
            var query = HttpUtility.ParseQueryString(address[address.IndexOf('?')..]);

            return new() { Email = query["email"], Otp = query["otp"] };
        }

        public async Task<SignInResponseDto> UseThePasskey(string? secondCode = null)
        {
            return await Api.VerifyWebAuthAndSignIn(new() { ClientResponse = await PasskeyAnswer(), TfaCode = secondCode }, cancellationToken);
        }

        public async Task<JsonElement> PasskeyAnswer()
        {
            var options = await Api.GetWebAuthnAssertionOptions(new() { UserIds = [userId] }, cancellationToken);

            return NativeAppPasskeysTests.Assertion(options, RpId, credentialId, key, $"https://{RpId}", userHandle);
        }

        public async Task IsRefusedAsLocked(Func<IIdentityController, Task> tryToSignIn, string? way = null)
        {
            var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(() => tryToSignIn(Api), way ?? "");
            Assert.AreEqual(nameof(AppStrings.UserLockedOut), refused.Key, way);
            Assert.IsTrue(refused.TryGetExtensionDataValue<TimeSpan>("TryAgainIn", out var tryAgainIn) && tryAgainIn > TimeSpan.Zero, way);
        }

        /// <summary>The password and a typed code are refused as before, until the same moment as before.</summary>
        public async Task IsStillLockedForTheRest()
        {
            await IsRefusedAsLocked(api => api.SignIn(new() { Email = Email, Password = TestAccountUtils.Password }, cancellationToken));
            await IsRefusedAsLocked(api => api.SignIn(new() { Email = Email, Otp = "000000" }, cancellationToken));

            if (lockedUntil > DateTimeOffset.UtcNow)
                Assert.AreEqual(lockedUntil, await ReadLockoutEnd());
        }

        /// <summary>What the five minutes do: Identity's lock doesn't follow the app's clock, so a test can't move past it.</summary>
        public async Task EndLock()
        {
            await using var scope = Server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(user => user.Id == userId).ExecuteUpdateAsync(setters => setters.SetProperty(user => user.LockoutEnd, (DateTimeOffset?)null), cancellationToken);
        }

        private async Task<DateTimeOffset?> ReadLockoutEnd()
        {
            await using var scope = Server.ApiApp.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(user => user.Id == userId).Select(user => user.LockoutEnd).SingleAsync(cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            key.Dispose();
            await device.DisposeAsync();
            await client.DisposeAsync();
            await Server.DisposeAsync();
        }
    }
}
