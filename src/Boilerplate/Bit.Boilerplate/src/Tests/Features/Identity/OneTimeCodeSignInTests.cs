using Bunit;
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
