//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Whoever owns the e-mail address owns the account. Someone who signs up with another person's address before or after
/// her keeps no password on the account she then confirms, while her own sign-up keeps hers.
/// </summary>
[TestClass]
public class SignUpOwnershipTests
{
    private const string StrangersPassword = "hack1234";
    private const string OwnersPassword = "alice456";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task SignUpOwnership()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services =>
        {
            //#if (captcha == "reCaptcha")
            RecaptchaStandIn.AcceptEveryAnswer(services);
            //#endif
        }).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        async Task Confirm(string email)
        {
            var confirmation = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);
            await identityController.ConfirmEmail(new() { Email = email, Token = confirmation.Token }, cancellationToken);
        }

        Task<bool> SignIn(string email, string password) => client.AuthManager.SignIn(new() { Email = email, Password = password }, cancellationToken);

        // Her own sign-up, confirmed, keeps her password, also when she sent it twice.
        foreach (var times in (int[])[1, 2])
        {
            var email = MagicLinkSignInUtils.NewTestEmail();

            for (var i = 0; i < times; i++)
            {
                await identityController.SignUp(NewSignUp(email, OwnersPassword), cancellationToken);
            }

            await Confirm(email);
            Assert.IsFalse(await SignIn(email, OwnersPassword), $"Signed up {times} time(s), her password doesn't sign her in.");
        }

        // A stranger who signed up with her address first keeps no password once she signs up and confirms, and neither
        // does she: two people asked for the account, so the confirmed address signs in with a code until she sets one.
        var strangerFirst = MagicLinkSignInUtils.NewTestEmail();
        await identityController.SignUp(NewSignUp(strangerFirst, StrangersPassword), cancellationToken);
        await identityController.SignUp(NewSignUp(strangerFirst, OwnersPassword), cancellationToken);
        await Confirm(strangerFirst);

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => SignIn(strangerFirst, StrangersPassword));
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => SignIn(strangerFirst, OwnersPassword));

        // The same when the stranger signs up after her...
        var strangerAfter = MagicLinkSignInUtils.NewTestEmail();
        await identityController.SignUp(NewSignUp(strangerAfter, OwnersPassword), cancellationToken);
        await identityController.SignUp(NewSignUp(strangerAfter, StrangersPassword), cancellationToken);
        await Confirm(strangerAfter);

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => SignIn(strangerAfter, StrangersPassword));

        // ...and when she confirms through a code she asked for on the sign-in page instead.
        var ownerAsksForACode = MagicLinkSignInUtils.NewTestEmail();
        await identityController.SignUp(NewSignUp(ownerAsksForACode, StrangersPassword), cancellationToken);
        await Assert.ThrowsAsync<KnownException>(() => identityController.SendOtp(new() { Email = ownerAsksForACode }, null, cancellationToken));
        await Confirm(ownerAsksForACode);

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => SignIn(ownerAsksForACode, StrangersPassword));

        // A sign-up can't claim an e-mail address and a phone number at once: the unproven one would be taken over once
        // the other is confirmed.
        var withBoth = NewSignUp(MagicLinkSignInUtils.NewTestEmail(), OwnersPassword);
        withBoth.PhoneNumber = "+31684207362";
        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => identityController.SignUp(withBoth, cancellationToken));
    }

    private static SignUpRequestDto NewSignUp(string email, string password) => new()
    {
        UserName = Guid.NewGuid().ToString(),
        Email = email,
        Password = password,
        //#if (captcha == "reCaptcha")
        GoogleRecaptchaResponse = "test"
        //#endif
    };
}
