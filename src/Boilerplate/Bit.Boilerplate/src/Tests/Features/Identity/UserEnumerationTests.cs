//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Nobody may learn from the app whether an e-mail address has an account. Every endpoint that sends a code or signs
/// someone up answers an unknown address exactly like a known one, and the account's owner is told instead.
/// </summary>
[TestClass]
public class UserEnumerationTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task UserEnumeration()
    {
        var cancellationToken = TestContext.CancellationToken;

        // The app runs in this process, on its real database; the e-mails it sends are captured instead of delivered.
        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services =>
        {
            //#if (captcha == "reCaptcha")
            RecaptchaStandIn.AcceptEveryAnswer(services);
            //#endif
        }).Start(cancellationToken);

        // The app's own api clients, as the app calls them, with a new account of their own.
        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        var (existingEmail, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var unknownEmail = MagicLinkSignInUtils.NewTestEmail();

        // Asking for a password reset or a confirmation code succeeds for both addresses...
        foreach (var email in (string[])[unknownEmail, existingEmail])
        {
            await identityController.SendResetPasswordToken(new() { Email = email }, cancellationToken);
            await identityController.SendConfirmEmailToken(new() { Email = email }, cancellationToken);
        }

        // ...asking again right away is refused for both...
        foreach (var email in (string[])[unknownEmail, existingEmail])
        {
            await Assert.ThrowsExactlyAsync<TooManyRequestsException>(
                () => identityController.SendResetPasswordToken(new() { Email = email }, cancellationToken));
        }

        // ...and a wrong password, or a wrong reset code, gets the same answer for both.
        var wrongPasswordForTheUnknown = await Assert.ThrowsExactlyAsync<BadRequestException>(
            () => identityController.SendTwoFactorToken(new() { Email = unknownEmail, Password = "WrongP@ssw0rd" }, cancellationToken));
        var wrongPasswordForTheExisting = await Assert.ThrowsExactlyAsync<BadRequestException>(
            () => identityController.SendTwoFactorToken(new() { Email = existingEmail, Password = "WrongP@ssw0rd" }, cancellationToken));

        Assert.AreEqual(wrongPasswordForTheExisting.Message, wrongPasswordForTheUnknown.Message);

        var wrongCodeForTheUnknown = await Assert.ThrowsExactlyAsync<BadRequestException>(
            () => identityController.ResetPassword(WithAWrongCode(unknownEmail), cancellationToken));
        var wrongCodeForTheExisting = await Assert.ThrowsExactlyAsync<BadRequestException>(
            () => identityController.ResetPassword(WithAWrongCode(existingEmail), cancellationToken));

        Assert.AreEqual(wrongCodeForTheExisting.Key, wrongCodeForTheUnknown.Key);

        // Signing up with a taken address answers like any sign-up, and its owner gets a link to sign in instead...
        await identityController.SignUp(NewSignUp(existingEmail), cancellationToken);

        var notice = await server.WaitForCapturedEmail(existingEmail, e => e.Kind is CapturedEmailKind.AccountAlreadyExists, cancellationToken);
        Assert.IsNotNull(notice.Link);

        // ...once, so trying again doesn't turn sign-up into a way to flood someone's inbox.
        await identityController.SignUp(NewSignUp(existingEmail), cancellationToken);

        var notices = server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured
            .Count(e => e.IsTo(existingEmail) && e.Kind is CapturedEmailKind.AccountAlreadyExists);
        Assert.AreEqual(1, notices);
    }

    private static ResetPasswordRequestDto WithAWrongCode(string email) => new()
    {
        Email = email,
        Token = "000000",
        Password = "P@ssw0rdP@ssw0rd",
        ConfirmPassword = "P@ssw0rdP@ssw0rd"
    };

    private static SignUpRequestDto NewSignUp(string email) => new()
    {
        UserName = Guid.NewGuid().ToString(),
        Email = email,
        Password = "P@ssw0rdP@ssw0rd",
        //#if (captcha == "reCaptcha")
        GoogleRecaptchaResponse = "test"
        //#endif
    };
}
