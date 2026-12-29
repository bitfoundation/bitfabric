using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The passwords and codes of one account are checked one after the other, also when they arrive together, so five wrong
/// ones lock it however they are sent.
/// </summary>
[TestClass]
public class CodesOfOneAccountAreCheckedInTurnTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow(nameof(IIdentityController.ConfirmEmail))]
    [DataRow(nameof(IIdentityController.ConfirmPhone))]
    [DataRow(nameof(IIdentityController.ResetPassword))]
    [DataRow(nameof(IIdentityController.SignIn))]
    [DataRow(nameof(IIdentityController.Refresh))]
    public async Task CodesOfOneAccountAreCheckedInTurn(string action)
    {
        var cancellationToken = TestContext.CancellationToken;
        var codeProvider = new CountingCodeProvider();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.PostConfigure<IdentityOptions>(codeProvider.Replace)).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (send, sentCode, userId) = await AskForCode(server, client, action, cancellationToken);
        var anotherCode = sentCode == "000000" ? "000001" : "000000";

        codeProvider.Checked = 0;
        var answers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Answer(send, anotherCode)));
        var summary = string.Join(", ", answers.CountBy(answer => answer).Select(answer => $"{answer.Value} {answer.Key}"));

        Assert.AreEqual(5, codeProvider.Checked, $"Of 20 codes sent together, five are checked before the account is locked. Answers: {summary}.");
        // Sign-in's fifth answer says so already.
        Assert.AreEqual(action is nameof(IIdentityController.SignIn) ? 16 : 15, answers.Count(answer => answer is "locked"), $"Answers: {summary}.");
        Assert.AreEqual("locked", await Answer(send, sentCode), "A locked account takes no code.");

        await EndLock(server, userId);
        Assert.AreEqual("accepted", await Answer(send, sentCode), "The code that was sent works once the lock is over.");
    }

    [TestMethod]
    [DataRow(nameof(IIdentityController.SignIn))]
    [DataRow(nameof(IIdentityController.SendTwoFactorToken))]
    public async Task PasswordsOfOneAccountAreCheckedInTurn(string action)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();
        var account = await TestUser.Create(server, cancellationToken);

        if (action is nameof(IIdentityController.SendTwoFactorToken))
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(user => user.Id == account.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.TwoFactorEnabled, true), cancellationToken);
        }

        Task Send(string password) => action is nameof(IIdentityController.SignIn)
            ? identityController.SignIn(new() { Email = account.Email, Password = password }, cancellationToken)
            : identityController.SendTwoFactorToken(new() { Email = account.Email, Password = password }, cancellationToken);

        var answers = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Answer(Send, $"Wrong-P@ssw0rd-{i}")));

        Assert.AreEqual(16, answers.Count(answer => answer is "locked"), $"Of 20 wrong passwords sent together, the fifth locks the account. Answers: {string.Join(", ", answers)}.");
        Assert.AreEqual("locked", await Answer(Send, account.Password), "A locked account takes no password.");

        await EndLock(server, account.Id);
        Assert.AreEqual("accepted", await Answer(Send, account.Password));
    }

    /// <summary>Has a code sent to a new account, and returns how to send one back, the code itself and whose it is.</summary>
    private static async Task<(Func<string, Task> Send, string SentCode, Guid UserId)> AskForCode(AppTestServer server, AppClient client, string action, CancellationToken cancellationToken)
    {
        var identityController = client.GetController<IIdentityController>();

        if (action is nameof(IIdentityController.ConfirmPhone))
        {
            var phoneNumber = $"+1202{Random.Shared.Next(200, 1000)}{Random.Shared.Next(1000, 10000)}";
            await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { PhoneNumber = phoneNumber }, null, cancellationToken));
            var texted = await server.WaitForCapturedSms(phoneNumber, cancellationToken);

            return (code => identityController.ConfirmPhone(new() { PhoneNumber = phoneNumber, Token = code }, cancellationToken),
                Regex.Match(texted.MessageText, @"\d{6}").Value, await UserIdOf(server, user => user.PhoneNumber == phoneNumber, cancellationToken));
        }

        if (action is nameof(IIdentityController.ConfirmEmail))
        {
            var newEmail = MagicLinkSignInUtils.NewTestEmail();
            await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { Email = newEmail }, null, cancellationToken));
            var mailed = await server.WaitForCapturedEmail(newEmail, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);

            return (code => identityController.ConfirmEmail(new() { Email = newEmail, Token = code }, cancellationToken),
                mailed.Token!, await UserIdOf(server, user => user.Email == newEmail, cancellationToken));
        }

        if (action is nameof(IIdentityController.Refresh))
        {
            var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
            await client.GetController<IUserController>().SendElevatedAccessToken(cancellationToken);
            var stepUp = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.ElevatedAccess, cancellationToken);
            var refreshToken = await client.Services.GetRequiredService<IStorageService>().GetItem("refresh_token");

            return (code => identityController.Refresh(new() { RefreshToken = refreshToken, ElevatedAccessToken = code }, cancellationToken), stepUp.Token!, userId);
        }

        var account = await TestUser.Create(server, cancellationToken);

        if (action is nameof(IIdentityController.SignIn))
        {
            await identityController.SendOtp(new() { Email = account.Email }, null, cancellationToken);
            var signIn = await server.WaitForCapturedEmail(account.Email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);

            return (code => identityController.SignIn(new() { Email = account.Email, Otp = code }, cancellationToken), signIn.Token!, account.Id);
        }

        await identityController.SendResetPasswordToken(new() { Email = account.Email }, cancellationToken);
        var reset = await server.WaitForCapturedEmail(account.Email, e => e.Kind is CapturedEmailKind.ResetPassword, cancellationToken);

        return (code => identityController.ResetPassword(new() { Email = account.Email, Token = code, Password = "N3w-P@ssw0rd", ConfirmPassword = "N3w-P@ssw0rd" }, cancellationToken),
            reset.Token!, account.Id);
    }

    private static async Task<string> Answer(Func<string, Task> send, string code)
    {
        try
        {
            await send(code);
            return "accepted";
        }
        catch (KnownException exp)
        {
            return exp.TryGetExtensionDataValue<TimeSpan>("TryAgainIn", out _) ? "locked" : exp.Key ?? exp.GetType().Name;
        }
    }

    private static async Task<Guid> UserIdOf(AppTestServer server, Expression<Func<User, bool>> isUser, CancellationToken cancellationToken)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(isUser).Select(user => user.Id).SingleAsync(cancellationToken);
    }

    /// <summary>What the five minutes do: Identity's lock doesn't follow the app's clock, so a test can't move past it.</summary>
    private static async Task EndLock(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.LockoutEnd, (DateTimeOffset?)null));
    }

    /// <summary>The app's own provider of six-digit codes, counting the ones it checks.</summary>
    private sealed class CountingCodeProvider : PhoneNumberTokenProvider<User>
    {
        public int Checked;

        public void Replace(IdentityOptions options) => options.Tokens.ProviderMap[TokenOptions.DefaultPhoneProvider] = new(typeof(PhoneNumberTokenProvider<User>)) { ProviderInstance = this };

        public override Task<bool> ValidateAsync(string purpose, string token, UserManager<User> manager, User user)
        {
            Interlocked.Increment(ref Checked);
            return base.ValidateAsync(purpose, token, manager, user);
        }
    }
}
