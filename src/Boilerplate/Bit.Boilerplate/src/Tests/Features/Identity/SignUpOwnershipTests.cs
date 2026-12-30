//+:cnd:noEmit
using Bunit;
using System.Web;
using Bit.BlazorUI;
using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Client.Core.Components.Pages.Identity.SignIn;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Whoever owns the e-mail address owns the account. Someone who signs up, or signs in on the sign-in page, with another
/// person's address before or after her keeps no password on the account she then confirms, unless all she does is open
/// the link; her own sign-up or sign-in keeps hers. The sign-in panel renders in memory on this server's services.
/// </summary>
[TestClass]
public class SignUpOwnershipTests
{
    private const string StrangersPassword = "hack1234";
    private const string OwnersPassword = "alice456";

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    //#if (captcha == "reCaptcha")
    [TestMethod]
    public async Task ASignUp_Should_MakeNoAccount_WithoutASolvedCaptcha()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var signUp = NewSignUp(MagicLinkSignInUtils.NewTestEmail(), OwnersPassword);
        signUp.GoogleRecaptchaResponse = "";

        var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(() => client.GetController<IIdentityController>().SignUp(signUp, cancellationToken));
        Assert.AreEqual(nameof(AppStrings.InvalidGoogleRecaptchaResponse), refused.Key);
        Assert.IsFalse(await HasAccount(server, signUp.Email!), "A sign-up without a solved captcha made an account.");
    }
    //#endif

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

        Task Confirm(string email) => ConfirmEmail(server, identityController, email, byLink: false, cancellationToken);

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

        // On the sign-in page, a new address with a password the rules refuse gets their error, and no account or mail. With
        // a good one it leads to the code step, the mailed code signs her in, and the password she typed is kept, as sign-up
        // keeps it.
        var signsInOnThePage = MagicLinkSignInUtils.NewTestEmail();
        var tooShort = string.Format(AppStrings.PasswordTooShort, server.ApiApp.Services.GetRequiredService<IOptions<IdentityOptions>>().Value.Password.RequiredLength);

        await using (var ctx = server.CreateBunitContext())
        {
            ConcurrentQueue<string> snackBars = [];
            Func<object?, Task> onSnackBar = payload =>
            {
                if (payload is ValueTuple<string, string, BitColor> snackBar) snackBars.Enqueue(snackBar.Item1);
                return Task.CompletedTask;
            };
            var unsubscribe = ctx.Services.GetRequiredService<PubSubService>().Subscribe(ClientAppMessages.SHOW_SNACK, onSnackBar);

            ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.SignIn}?email={Uri.EscapeDataString(signsInOnThePage)}");
            var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters
                .AddChildContent<SignInPanel>(panel => panel.Add(p => p.SignInPanelType, SignInPanelType.Password)));

            cut.Find($"input[placeholder='{AppStrings.PasswordPlaceholder}']").Change("1234");
            cut.Find("form").Submit();

            cut.WaitForAssertion(() => Assert.Contains(tooShort, snackBars), timeout: TimeSpan.FromSeconds(30));
            unsubscribe();
            GC.KeepAlive(onSnackBar); // PubSubService holds its handlers weakly.

            Assert.IsFalse(await HasAccount(server, signsInOnThePage), "A password the rules refuse made an account.");
            Assert.DoesNotContain(e => e.IsTo(signsInOnThePage), server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured, "A password the rules refuse mailed a code.");

            cut.Find($"input[placeholder='{AppStrings.PasswordPlaceholder}']").Change(OwnersPassword);
            cut.Find("form").Submit();

            var confirmation = await server.WaitForCapturedEmail(signsInOnThePage, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);
            cut.WaitForAssertion(() => cut.Find(".bit-otp-inp"), timeout: TimeSpan.FromSeconds(30));

            // Resend, though too soon for another code, leaves her password alone.
            await cut.FindAll("a, button").Single(element => element.TextContent.Trim() == AppStrings.Resend).ClickAsync(new());

            await BitOtpInputUtils.FillOtpInputs(cut, confirmation.Token!);

            var authenticationStateProvider = ctx.Services.GetRequiredService<AuthenticationStateProvider>();
            await cut.WaitForAssertionAsync(async () => Assert.AreEqual(signsInOnThePage, (await authenticationStateProvider.GetAuthenticationStateAsync()).User.GetEmail(), ignoreCase: true),
                timeout: TimeSpan.FromSeconds(30));
        }

        Assert.IsFalse(await SignIn(signsInOnThePage, OwnersPassword), "Signed in on the sign-in page and confirmed by its code, her password doesn't sign her in.");
    }

    /// <summary>Its own server, as one address gets only so many sign-in requests a minute.</summary>
    [TestMethod]
    public async Task APasswordTypedOnTheSignInPage()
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

        Task Confirm(string email, bool byLink = false) => ConfirmEmail(server, identityController, email, byLink, cancellationToken);

        Task<bool> SignIn(string email, string password) => client.AuthManager.SignIn(new() { Email = email, Password = password }, cancellationToken);

        // Opening the link keeps the password, whoever typed it: a stranger's password typed there for her address
        // stays when all she does is open the link, as her own would.
        var strangerSignsInOnThePage = MagicLinkSignInUtils.NewTestEmail();
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => SignIn(strangerSignsInOnThePage, StrangersPassword));
        await Confirm(strangerSignsInOnThePage, byLink: true);

        Assert.IsFalse(await SignIn(strangerSignsInOnThePage, StrangersPassword), "The password typed on the sign-in page doesn't sign in once the link is opened.");

        // A stranger who typed her address and his password on the sign-in page keeps none once she signs up, signs in with
        // her own password or asks for a code before confirming, and neither does she: the address signs in with a code.
        (string Way, Func<string, Task> Act)[] ownerComesHerself =
        [
            ("signs up", email => identityController.SignUp(NewSignUp(email, OwnersPassword), cancellationToken)),
            ("signs in", email => Assert.ThrowsExactlyAsync<BadRequestException>(() => SignIn(email, OwnersPassword))),
            ("asks for a code", email => Assert.ThrowsAsync<KnownException>(() => identityController.SendOtp(new() { Email = email }, null, cancellationToken))),
        ];

        foreach (var (way, act) in ownerComesHerself)
        {
            var email = MagicLinkSignInUtils.NewTestEmail();

            await Assert.ThrowsExactlyAsync<BadRequestException>(() => SignIn(email, StrangersPassword));
            await act(email);
            await Confirm(email);

            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => SignIn(email, StrangersPassword), $"The stranger's password still signs in after she {way} and confirms.");
            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => SignIn(email, OwnersPassword), $"A password signs in after she {way} and confirms.");
        }

        // A sign-up can't claim an e-mail address and a phone number at once: the unproven one would be taken over once
        // the other is confirmed.
        var withBoth = NewSignUp(MagicLinkSignInUtils.NewTestEmail(), OwnersPassword);
        withBoth.PhoneNumber = "+31684207362";
        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => identityController.SignUp(withBoth, cancellationToken));
    }

    private static async Task ConfirmEmail(AppTestServer server, IIdentityController identityController, string email, bool byLink, CancellationToken cancellationToken)
    {
        var confirmation = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);
        var token = byLink ? HttpUtility.ParseQueryString(confirmation.Link!.Query)["emailToken"] : confirmation.Token;
        await identityController.ConfirmEmail(new() { Email = email, Token = token }, cancellationToken);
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

    private static async Task<bool> HasAccount(AppTestServer server, string email)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var normalizedEmail = email.ToUpperInvariant();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.IgnoreQueryFilters().AnyAsync(u => u.NormalizedEmail == normalizedEmail);
    }
}
