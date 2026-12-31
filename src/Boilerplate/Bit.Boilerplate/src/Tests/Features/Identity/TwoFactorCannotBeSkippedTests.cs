using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// With two-factor on, nothing signs the account in without the second factor: not the password, not a one-time code,
/// not a mailed second-factor code used twice, not a password reset. The authenticator's key is shown only to a stepped-up
/// session while it is being set up, and a two-factor session stays one after its token is refreshed.
/// </summary>
[TestClass]
public class TwoFactorCannotBeSkippedTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task TwoFactorCannotBeSkipped()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        var userController = client.GetController<IUserController>();
        var identityController = client.GetController<IIdentityController>();
        var authManager = client.AuthManager;

        var authorizationService = client.Services.GetRequiredService<IAuthorizationService>();
        async Task<bool> IsATwoFactorSession() => await authorizationService.IsAuthorized((await authManager.GetAuthenticationStateAsync()).User, AuthPolicies.TFA_ENABLED);

        // While two-factor is off, a stepped-up session gets the key, its link and its QR code to set an authenticator app up with...
        await TestAccountUtils.Elevate(client, email, cancellationToken);
        var beforeEnrolment = await userController.TwoFactorAuth(new(), cancellationToken);
        Assert.IsFalse(string.IsNullOrWhiteSpace(beforeEnrolment.SharedKey));
        Assert.IsFalse(string.IsNullOrWhiteSpace(beforeEnrolment.AuthenticatorUri));
        Assert.IsFalse(string.IsNullOrWhiteSpace(beforeEnrolment.QrCode));

        // ...and resetting the key gives a new one to set the app up again with.
        var afterReset = await userController.TwoFactorAuth(new() { ResetSharedKey = true }, cancellationToken);
        Assert.IsFalse(string.IsNullOrWhiteSpace(afterReset.SharedKey));
        Assert.AreNotEqual(beforeEnrolment.SharedKey, afterReset.SharedKey);

        await TestAccountUtils.SetPassword(server, userId, cancellationToken);
        var (sharedKey, recoveryCodes) = await TestAccountUtils.EnableTwoFactor(client, email, cancellationToken);

        // Once it is on, the key is never shown again: it is the second factor itself, and a stolen access token could
        // otherwise read it and make codes forever.
        var afterEnrolment = await userController.TwoFactorAuth(new(), cancellationToken);
        Assert.IsTrue(afterEnrolment.IsTwoFactorEnabled);
        Assert.IsEmpty(afterEnrolment.SharedKey ?? "");
        Assert.IsEmpty(afterEnrolment.AuthenticatorUri ?? "");
        Assert.IsEmpty(afterEnrolment.QrCode ?? "");

        // The password alone is asked for the second factor.
        Assert.IsTrue(await authManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken));

        // So is a one-time code, and it opens no session before the second factor passes.
        await identityController.SendOtp(new() { Email = email }, null, cancellationToken);
        var otp = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
        var sessionsBefore = await CountSessions(server, userId);

        Assert.IsTrue(await authManager.SignIn(new() { Email = email, Otp = otp.Token }, cancellationToken));
        Assert.AreEqual(sessionsBefore, await CountSessions(server, userId), "A one-time code opened a session before the second factor.");

        // The second step never uses the first one's way, and this account has no other: Get code says so, rather than that a
        // code is on its way, and starts no wait for the next one.
        var noOtherWay = await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendTwoFactorToken(new() { Email = email, Otp = otp.Token }, cancellationToken));
        Assert.AreEqual(nameof(AppStrings.NoOtherWayForTwoFactorToken), noOtherWay.Key);

        // A second-factor code sent by e-mail signs in once, and only once.
        await identityController.SendTwoFactorToken(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken);
        var mailedSecondFactor = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.TwoFactor, cancellationToken);

        Assert.IsFalse(await authManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password, TwoFactorCode = mailedSecondFactor.Token }, cancellationToken));
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(
            () => authManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password, TwoFactorCode = mailedSecondFactor.Token }, cancellationToken));

        // A sign-in with the authenticator is a two-factor session, and stays one after its five-minute token is refreshed,
        // or the pages that ask for two-factor would refuse her at the first refresh.
        await TestAccountUtils.SignInWithTwoFactor(client, email, sharedKey, cancellationToken);
        Assert.IsTrue(await IsATwoFactorSession());

        await authManager.RefreshToken(requestedBy: nameof(TwoFactorCannotBeSkipped));
        Assert.IsTrue(await IsATwoFactorSession(), "The refresh dropped the second factor.");

        // Whoever reads her inbox can't reset her password without the second factor; a recovery code does it, and is spent.
        await identityController.SendResetPasswordToken(new() { Email = email }, cancellationToken);
        var reset = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.ResetPassword, cancellationToken);

        ResetPasswordRequestDto ResetWith(string? twoFactorCode) => new()
        {
            Email = email,
            Token = reset.Token,
            Password = TestAccountUtils.Password,
            ConfirmPassword = TestAccountUtils.Password,
            TwoFactorCode = twoFactorCode
        };

        var withoutTheSecondFactor = await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.ResetPassword(ResetWith(null), cancellationToken));
        Assert.AreEqual(nameof(AppStrings.ResetPasswordTwoFactorCodeRequired), withoutTheSecondFactor.Key, "The reset page asks for the second factor by this answer.");
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.ResetPassword(ResetWith("not-a-code"), cancellationToken));

        await identityController.ResetPassword(ResetWith(recoveryCodes[0]), cancellationToken);
        Assert.IsTrue(await authManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken), "After the reset, two-factor is still on.");

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        Assert.AreEqual(recoveryCodes.Length - 1, await userManager.CountRecoveryCodesAsync((await userManager.FindByIdAsync(userId.ToString()))!), "The recovery code wasn't spent.");
    }

    private async Task<int> CountSessions(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.CountAsync(us => us.UserId == userId, TestContext.CancellationToken);
    }
}
