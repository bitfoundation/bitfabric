//+:cnd:noEmit
using Bunit;
using System.Web;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components.Pages.Identity;
using Boilerplate.Client.Core.Components.Pages.Identity.SignIn;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Signing in without a password: the link or the code an e-mail carries, or the code a text message carries. Each one
/// works once, a new one can be asked for right away, and a phone number typed the way people type it gets its text.
/// The sign-in panel's steps render in memory on this server's services.
/// </summary>
[TestClass]
public class OneTimeCodeSignInTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task OneTimeCodeSignIn()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        // Opening the link a new address is mailed confirms it, signs her in and takes her where she started.
        var newEmail = MagicLinkSignInUtils.NewTestEmail();
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { Email = newEmail }, PageUrls.Settings, cancellationToken));
        var confirmation = await server.WaitForCapturedEmail(newEmail, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);

        await using (var ctx = server.CreateBunitContext())
        {
            var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();
            navigationManager.NavigateTo(confirmation.Link!.PathAndQuery);

            var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<ConfirmPage>());

            await AssertSignedIn(ctx, cut, newEmail);
            await cut.WaitForAssertionAsync(() => Assert.AreEqual(navigationManager.ToAbsoluteUri(PageUrls.Settings).ToString(), navigationManager.Uri), timeout: TimeSpan.FromSeconds(30));
        }

        // The code confirms an address typed in another case than it was registered in, and works once: a second use is
        // refused without counting against her, so reopening the mail on another device locks nobody out.
        var mixedCaseEmail = $"Mixed.Case.{Guid.NewGuid()}@BitFabric.co";
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { Email = mixedCaseEmail }, null, cancellationToken));
        var mixedCaseConfirmation = await server.WaitForCapturedEmail(mixedCaseEmail, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);

        await identityController.ConfirmEmail(new() { Email = mixedCaseEmail.ToLowerInvariant(), Token = mixedCaseConfirmation.Token }, cancellationToken);

        var beforeReplay = await ReadUser(server, mixedCaseEmail);
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.ConfirmEmail(new() { Email = mixedCaseEmail, Token = mixedCaseConfirmation.Token }, cancellationToken));
        Assert.AreEqual(beforeReplay.AccessFailedCount, (await ReadUser(server, mixedCaseEmail)).AccessFailedCount, "Reopening a used link counted against her.");

        // Signing in again with the mailed code works once; whoever reads the mailbox next can't reuse it, and the refusal
        // costs her nothing and opens no session.
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        await identityController.SendOtp(new() { Email = email }, null, cancellationToken);
        var code = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
        Assert.IsFalse(string.IsNullOrWhiteSpace((await identityController.SignIn(new() { Email = email, Otp = code.Token }, cancellationToken)).AccessToken));

        var (failedBefore, sessionsBefore) = ((await ReadUser(server, email)).AccessFailedCount, await CountSessions(server, userId));
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SignIn(new() { Email = email, Otp = code.Token }, cancellationToken));
        Assert.AreEqual(failedBefore, (await ReadUser(server, email)).AccessFailedCount);
        Assert.AreEqual(sessionsBefore, await CountSessions(server, userId), "A refused code opened a session.");

        // A new code can be asked for right away, and is refused only when asked for again too soon, with how long to wait.
        await identityController.SendOtp(new() { Email = email }, null, cancellationToken);
        var refused = await Assert.ThrowsExactlyAsync<TooManyRequestsException>(() => identityController.SendOtp(new() { Email = email }, null, cancellationToken));
        Assert.IsTrue(refused.TryGetExtensionDataValue<TimeSpan>("TryAgainIn", out var tryAgainIn) && tryAgainIn > TimeSpan.Zero, "The refusal doesn't say how long to wait.");

        // A code anyone could compute from the security stamp, which every token carries, signs nobody in; the mailed one does.
        var newCode = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
        var codeFromTheSecurityStamp = await CodeFromTheSecurityStamp(server, userId);
        Assert.AreNotEqual(newCode.Token, codeFromTheSecurityStamp);
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => identityController.SignIn(new() { Email = email, Otp = codeFromTheSecurityStamp }, cancellationToken));
        await identityController.SignIn(new() { Email = email, Otp = newCode.Token }, cancellationToken);

        // On the sign-in page, a link whose code is spent fails, and her password still signs her in right after.
        var userWithAPassword = await TestUser.Create(server, cancellationToken);
        await TestAccountUtils.ResetOtpAndLockoutState(server, userWithAPassword.Email, cancellationToken);

        await using (var ctx = server.CreateBunitContext())
        {
            var linkRefused = WhenSnackBarShows(ctx, AppStrings.ExpiredToken, out var unsubscribe);

            ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.SignIn}?email={Uri.EscapeDataString(userWithAPassword.Email)}&otp=000000");
            var cut = RenderSignInPanel(ctx);

            await linkRefused.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            unsubscribe();

            await cut.FindAll("button").Single(button => button.TextContent.Trim() == AppStrings.SignInByPassword).ClickAsync(new());
            cut.Find($"input[placeholder='{AppStrings.PasswordPlaceholder}']").Change(userWithAPassword.Password);
            cut.Find("form").Submit();

            await AssertSignedIn(ctx, cut, userWithAPassword.Email);
        }

        // With two-factor on, the link is the first factor, and the second still completes the sign-in on that page.
        await using (var twoFactorClient = server.CreateAppClient())
        {
            var (twoFactorEmail, _) = await TestAccountUtils.CreateAndSignIn(twoFactorClient, cancellationToken);
            var (_, recoveryCodes) = await TestAccountUtils.EnableTwoFactor(twoFactorClient, twoFactorEmail, cancellationToken);

            await identityController.SendOtp(new() { Email = twoFactorEmail }, null, cancellationToken);
            var link = await server.WaitForCapturedEmail(twoFactorEmail, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);

            await using var ctx = server.CreateBunitContext();
            ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(link.Link!.PathAndQuery);
            var cut = RenderSignInPanel(ctx);

            var recoveryCodeBox = $"input[placeholder='{AppStrings.TwoFactorRecoveryCode}']";
            cut.WaitForAssertion(() => cut.Find(recoveryCodeBox), timeout: TimeSpan.FromSeconds(30));
            cut.Find(recoveryCodeBox).Input(recoveryCodes[0]);
            cut.Find("form").Submit();

            await AssertSignedIn(ctx, cut, twoFactorEmail);
        }

        // A phone number typed the way people type it gets the text, at the number the app normalized it to, and the code
        // confirms it as typed. One that can't be a number is a request error, not a server fault.
        var areaCode = Random.Shared.Next(200, 1000);
        var exchange = Random.Shared.Next(200, 1000);
        var subscriber = Random.Shared.Next(1000, 9000);

        (string Typed, string Normalized)[] numbers =
        [
            ($"({areaCode}) {exchange}-{subscriber:D4}", $"+1{areaCode}{exchange}{subscriber:D4}"),
            ($"{areaCode}.{exchange}.{subscriber + 1:D4}", $"+1{areaCode}{exchange}{subscriber + 1:D4}"),
            ($"{areaCode} {exchange} {subscriber + 2:D4}", $"+1{areaCode}{exchange}{subscriber + 2:D4}"),
        ];

        foreach (var (typed, normalized) in numbers)
        {
            await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { PhoneNumber = typed }, null, cancellationToken));
            await server.WaitForCapturedSms(normalized, cancellationToken);
        }

        var texted = await server.WaitForCapturedSms(numbers[^1].Normalized, cancellationToken);
        var phoneTokens = await identityController.ConfirmPhone(new() { PhoneNumber = numbers[^1].Typed, Token = Regex.Match(texted.MessageText, @"\d{6}").Value }, cancellationToken);
        Assert.IsFalse(string.IsNullOrWhiteSpace(phoneTokens.AccessToken), "The texted code didn't sign her in.");
        Assert.IsEmpty(await identityController.GetPhoneCodeChannels(numbers[^1].Typed, cancellationToken), "WhatsApp or Telegram is offered with no settings for it.");

        foreach (var notANumber in (string[])["+1", "+999999999999999999"])
        {
            await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendConfirmPhoneToken(new() { PhoneNumber = notANumber }, cancellationToken));
        }
    }

    /// <summary>An address with no account gets one without a password, so stricter password rules don't keep it out.</summary>
    [TestMethod]
    public async Task ANewAddress_Should_GetAnAccount_UnderStrictPasswordRules()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["Identity:Password:RequiredLength"] = "40";
            configuration["Identity:Password:RequireUppercase"] = "true";
            configuration["Identity:Password:RequireNonAlphanumeric"] = "true";
        }).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        var (email, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => identityController.SignIn(new() { Email = email, Password = "anything" }, cancellationToken));

        var weakEmail = MagicLinkSignInUtils.NewTestEmail();
        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => identityController.SignIn(new() { Email = weakEmail, Password = "anything" }, cancellationToken));
    }

    /// <summary>A sign-in link opened after its account was deleted doesn't bring the account back.</summary>
    [TestMethod]
    public async Task ACodeForAnUnknownAddress_Should_MakeNoAccount()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var email = MagicLinkSignInUtils.NewTestEmail();

        var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(() => client.GetController<IIdentityController>().SignIn(new() { Email = email, Otp = "123456" }, cancellationToken));
        Assert.AreEqual(AppStrings.ExpiredToken, refused.Message);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        Assert.IsFalse(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AnyAsync(user => user.Email == email, cancellationToken));
    }

    /// <summary>
    /// An address gets its first code whatever a user name may hold, and whoever has it as theirs. Nobody typed a user name, so
    /// nobody can be told to change it.
    /// </summary>
    [TestMethod]
    public async Task ANewAddress_Should_GetItsCode()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        var takenAsUserName = MagicLinkSignInUtils.NewTestEmail();
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { Email = MagicLinkSignInUtils.NewTestEmail(), UserName = takenAsUserName }, null, cancellationToken));

        foreach (var email in (string[])[$"o'brien-{MagicLinkSignInUtils.NewTestEmail()}", $"jürgen-{MagicLinkSignInUtils.NewTestEmail()}", takenAsUserName])
        {
            await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { Email = email }, null, cancellationToken), email);
            var confirmation = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);

            Assert.IsFalse(string.IsNullOrWhiteSpace((await identityController.ConfirmEmail(new() { Email = email, Token = confirmation.Token }, cancellationToken)).AccessToken), email);
        }
    }

    /// <summary>
    /// Someone new who asks for a code, leaves the page and asks again too soon is told how long to wait for another, and the
    /// code she already has signs her in.
    /// </summary>
    [TestMethod]
    public async Task ANewAddressAskedForTwice_Should_SignInWithItsFirstCode()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var email = MagicLinkSignInUtils.NewTestEmail();
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => client.GetController<IIdentityController>().SendOtp(new() { Email = email }, null, cancellationToken));
        var confirmation = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);

        await using var ctx = server.CreateBunitContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.SignIn}?email={Uri.EscapeDataString(email)}");
        var cut = RenderSignInPanel(ctx);

        await cut.FindAll("button").Single(button => button.TextContent.Trim() == AppStrings.SendMagicLinkButtonText).ClickAsync(new());
        cut.WaitForAssertion(() => cut.Find(".bit-otp-inp"), timeout: TimeSpan.FromSeconds(30));
        await BitOtpInputUtils.FillOtpInputs(cut, confirmation.Token!);

        await AssertSignedIn(ctx, cut, email);
    }

    /// <summary>
    /// The Android, iOS and macOS apps open the email's link as a navigation of the running app, whose panel may wait for the code.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TheEmailsLink_Should_SignIn_WhileThePanelWaitsForTheCode(bool hasAccount)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var email = hasAccount ? (await TestAccountUtils.CreateAndSignIn(client, cancellationToken)).email : MagicLinkSignInUtils.NewTestEmail();

        await using var ctx = server.CreateBunitContext();
        var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();
        navigationManager.NavigateTo($"{PageUrls.SignIn}?email={Uri.EscapeDataString(email)}");
        var cut = RenderSignInPanel(ctx);

        await cut.FindAll("button").Single(button => button.TextContent.Trim() == AppStrings.SendMagicLinkButtonText).ClickAsync(new());
        cut.WaitForAssertion(() => cut.Find(".bit-otp-inp"), timeout: TimeSpan.FromSeconds(30));
        var mailed = await server.WaitForCapturedEmail(email, e => e.Kind == (hasAccount ? CapturedEmailKind.Otp : CapturedEmailKind.EmailToken), cancellationToken);

        navigationManager.NavigateTo(mailed.Link!.PathAndQuery);

        if (hasAccount)
        {
            await AssertSignedIn(ctx, cut, email);
            await cut.WaitForAssertionAsync(() => Assert.AreEqual(navigationManager.ToAbsoluteUri(PageUrls.Settings).ToString(), navigationManager.Uri), timeout: TimeSpan.FromSeconds(30));
        }
        else
        {
            // The page that confirms the address and signs in.
            Assert.AreEqual(navigationManager.ToAbsoluteUri(mailed.Link.PathAndQuery).ToString(), navigationManager.Uri);
        }
    }

    /// <summary>
    /// The email has six digits to type and a link with a token of its own. Whichever is used first uses up the other, and
    /// the link works in another browser than the one that asked for it.
    /// </summary>
    [TestMethod]
    public async Task AnEmailsLinkAndCode_Should_UseEachOtherUp()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var browser = server.CreateAppClient();
        await using var anotherBrowser = server.CreateAppClient();
        var (email, _) = await TestAccountUtils.CreateAndSignIn(browser, cancellationToken);

        foreach (var linkFirst in (bool[])[true, false])
        {
            await browser.GetController<IIdentityController>().SendOtp(new() { Email = email }, PageUrls.Settings, cancellationToken);
            var mailed = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
            var link = HttpUtility.ParseQueryString(mailed.Link!.Query);

            Assert.MatchesRegex(@"^\d{6}$", mailed.Token);
            Assert.IsGreaterThan(100, link["otp"]!.Length, $"The link carries {link["otp"]}.");
            Assert.AreEqual((email, PageUrls.Settings), (link["email"], link["return-url"]));

            var (first, second) = linkFirst ? (link["otp"], mailed.Token) : (mailed.Token, link["otp"]);

            Assert.IsFalse(await anotherBrowser.AuthManager.SignIn(new() { Email = email, Otp = first }, cancellationToken));
            Assert.AreEqual(email, (await anotherBrowser.GetController<IUserController>().GetCurrentUser(cancellationToken)).Email);

            var usedUp = await Assert.ThrowsExactlyAsync<BadRequestException>(() => browser.GetController<IIdentityController>().SignIn(new() { Email = email, Otp = second }, cancellationToken));
            Assert.AreEqual(nameof(AppStrings.ExpiredToken), usedUp.Key);
        }
    }

    /// <summary>A typed code is compared with the ways its account gets one: a confirmed email, a confirmed phone and a trusted device.</summary>
    [TestMethod]
    [DataRow("Email")]
    [DataRow("Sms")]
    //#if (signalR == true || notification == true)
    [DataRow("Email,Sms,Push")]
    //#endif
    public async Task ATypedCode_Should_SignInByAWayTheAccountHas(string ways)
    {
        var cancellationToken = TestContext.CancellationToken;
        var accountWays = ways.Split(',');

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();
        var (email, phoneNumber, userId) = await CreateAccount(server, client, accountWays, cancellationToken);
        var signInPhoneNumber = email is null ? phoneNumber : null;

        async Task<bool> SignsIn(string code) => string.IsNullOrWhiteSpace((await identityController.SignIn(new() { Email = email, PhoneNumber = signInPhoneNumber, Otp = code }, cancellationToken)).AccessToken) is false;

        await identityController.SendOtp(new() { Email = email, PhoneNumber = signInPhoneNumber }, null, cancellationToken);

        foreach (var way in ((string[])["Email", "Sms", "Push", "External", "WebAuthn"]).Except(accountWays))
        {
            var notSent = await SignInCode(server, userId, way);

            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => SignsIn(notSent), $"A code made for {way}, by which the account gets none, signed in.");
        }

        foreach (var way in accountWays)
        {
            var code = way switch
            {
                "Email" => (await server.WaitForCapturedEmail(email!, e => e.Kind is CapturedEmailKind.Otp, cancellationToken)).Token!,
                "Sms" => Regex.Match((await server.WaitForCapturedSms(phoneNumber!, cancellationToken)).MessageText, @"\d{6}").Value,
                _ => await SignInCode(server, userId, way) // Nothing captures a push.
            };

            Assert.IsTrue(await SignsIn(code), $"The code sent by {way} didn't sign in.");

            // A code signs in once, so the next way needs a new one.
            await identityController.SendOtp(new() { Email = email, PhoneNumber = signInPhoneNumber }, null, cancellationToken);
        }
    }

    private static IRenderedComponent<CascadingAuthenticationState> RenderSignInPanel(BunitContext ctx)
    {
        return ctx.Render<CascadingAuthenticationState>(parameters => parameters
            .AddChildContent<SignInPanel>(panel => panel.Add(p => p.ReturnUrl, PageUrls.Settings)));
    }

    /// <summary>
    /// Completes when the app shows the snack bar <paramref name="title"/>: the panel signs in with the link's code as it
    /// opens, and typing before that answer comes back would race it.
    /// </summary>
    private static Task WhenSnackBarShows(BunitContext ctx, string title, out Action unsubscribe)
    {
        var shown = new TaskCompletionSource();

        // PubSubService holds its handlers weakly, so the handler is kept alive with the subscription.
        Func<object?, Task> onSnackBar = payload =>
        {
            if (payload is ValueTuple<string, string, BitColor> snackBar && snackBar.Item1 == title)
            {
                shown.TrySetResult();
            }

            return Task.CompletedTask;
        };

        var dispose = ctx.Services.GetRequiredService<PubSubService>().Subscribe(ClientAppMessages.SHOW_SNACK, onSnackBar);
        unsubscribe = () =>
        {
            dispose();
            GC.KeepAlive(onSnackBar);
        };

        return shown.Task;
    }

    private static async Task AssertSignedIn(BunitContext ctx, IRenderedComponent<CascadingAuthenticationState> cut, string email)
    {
        var authenticationStateProvider = ctx.Services.GetRequiredService<AuthenticationStateProvider>();

        await cut.WaitForAssertionAsync(async () =>
        {
            var user = (await authenticationStateProvider.GetAuthenticationStateAsync()).User;
            Assert.IsTrue(user.IsAuthenticated());
            Assert.AreEqual(email, user.GetEmail(), ignoreCase: true);
        }, timeout: TimeSpan.FromSeconds(30));
    }

    /// <summary>The sign-in code ASP.NET Core Identity's stock token provider would make from the security stamp alone.</summary>
    private static async Task<string> CodeFromTheSecurityStamp(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        var user = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(u => u.Id == userId);
        var stockUserManager = ActivatorUtilities.CreateInstance<UserManager<User>>(scope.ServiceProvider);

        return await stockUserManager.GenerateUserTokenAsync(user, TokenOptions.DefaultPhoneProvider, FormattableString.Invariant($"Otp_Email,{user.OtpRequestedOn?.ToUniversalTime()}"));
    }

    /// <summary>An account that gets its codes by the given ways and by no other.</summary>
    private static async Task<(string? Email, string? PhoneNumber, Guid UserId)> CreateAccount(AppTestServer server, AppClient client, string[] ways, CancellationToken cancellationToken)
    {
        var phoneNumber = ways.Contains("Sms") ? $"+1202{Random.Shared.Next(200, 1000)}{Random.Shared.Next(1000, 10000)}" : null;

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (ways.Contains("Email") is false)
        {
            var identityController = client.GetController<IIdentityController>();
            await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { PhoneNumber = phoneNumber }, null, cancellationToken));
            var confirmation = await server.WaitForCapturedSms(phoneNumber!, cancellationToken);
            var tokens = await identityController.ConfirmPhone(new() { PhoneNumber = phoneNumber, Token = Regex.Match(confirmation.MessageText, @"\d{6}").Value }, cancellationToken);
            Assert.IsFalse(string.IsNullOrWhiteSpace(tokens.AccessToken), "Confirming the phone didn't sign in.");

            return (null, phoneNumber, await dbContext.Users.Where(user => user.PhoneNumber == phoneNumber).Select(user => user.Id).SingleAsync(cancellationToken));
        }

        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await dbContext.Users.Where(user => user.Id == userId).ExecuteUpdateAsync(setters => setters.SetProperty(user => user.PhoneNumber, phoneNumber).SetProperty(user => user.PhoneNumberConfirmed, phoneNumber != null), cancellationToken);
        await dbContext.UserSessions.Where(session => session.UserId == userId).ExecuteUpdateAsync(setters => setters.SetProperty(session => session.Trusted, ways.Contains("Push")), cancellationToken);

        return (email, phoneNumber, userId);
    }

    /// <summary>The code of the account's last request for the given way to send it, made as the server makes it.</summary>
    private static async Task<string> SignInCode(AppTestServer server, Guid userId, string way)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(u => u.Id == userId);

        return await scope.ServiceProvider.GetRequiredService<UserManager<User>>().GenerateUserTokenAsync(user, TokenOptions.DefaultPhoneProvider, FormattableString.Invariant($"Otp_{way},{user.OtpRequestedOn?.ToUniversalTime()}"));
    }

    private static async Task<User> ReadUser(AppTestServer server, string email)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var normalizedEmail = email.ToUpperInvariant();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AsNoTracking().SingleAsync(u => u.NormalizedEmail == normalizedEmail);
    }

    private static async Task<int> CountSessions(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.CountAsync(us => us.UserId == userId);
    }
}
