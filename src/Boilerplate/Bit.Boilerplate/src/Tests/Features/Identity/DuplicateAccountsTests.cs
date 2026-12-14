//+:cnd:noEmit
using Microsoft.AspNetCore.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// One inbox is one account, and a throwaway address is none: an address written another way that reaches the same inbox,
/// such as with a <c>+tag</c> or Gmail's dots, finds the account it reaches, and an address of a throwaway email service
/// gets no account and no code.
/// </summary>
[TestClass]
public class DuplicateAccountsTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task SigningUpWithAnAlias_Should_MakeNoSecondAccount_AndTellTheOwner()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = await StartServer(cancellationToken);

        await using var owner = server.CreateAppClient();
        var (email, _) = await TestAccountUtils.CreateAndSignIn(owner, cancellationToken);
        var alias = email.Replace("@", "+again@", StringComparison.Ordinal);

        await using var stranger = server.CreateAppClient();
        await stranger.GetController<IIdentityController>().SignUp(NewSignUp(alias), cancellationToken);

        // The owner of the inbox hears that the account exists, at the address they signed up with
        await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.AccountAlreadyExists, cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        Assert.AreEqual(1, await userManager.Users.CountAsync(u => u.Email == email || u.Email == alias, cancellationToken), "No second account.");
    }

    [TestMethod]
    public async Task GmailsDotsAndGooglemail_Should_BeTheSameAccount()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = await StartServer(cancellationToken);

        var name = Guid.NewGuid().ToString("N");
        var email = $"{name[..8]}.{name[8..]}@gmail.com";

        // Made and confirmed the way TestAccountUtils.CreateAndSignIn does it
        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { Email = email }, null, cancellationToken));
        var confirmation = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);
        await identityController.ConfirmEmail(new() { Email = email, Token = confirmation.Token }, cancellationToken);

        Guid userId;
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            userId = (await scope.ServiceProvider.GetRequiredService<UserManager<User>>().FindByEmailAsync(email))!.Id;
        }
        await TestAccountUtils.SetPassword(server, userId, cancellationToken);

        // The same inbox, written another way, signs in to the same account
        await using var otherDevice = server.CreateAppClient();
        await otherDevice.AuthManager.SignIn(new() { Email = $"{name}+other@GoogleMail.com", Password = TestAccountUtils.Password }, cancellationToken);

        var user = await otherDevice.GetController<IUserController>().GetCurrentUser(cancellationToken);
        Assert.AreEqual(email, user.Email, "The account keeps the address it was made with.");
    }

    [TestMethod]
    public async Task ChangingAnEmail_Should_RefuseAnotherAccountsAlias_AndAThrowawayAddress()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = await StartServer(cancellationToken);

        await using var someoneElsesDevice = server.CreateAppClient();
        var (someoneElse, _) = await TestAccountUtils.CreateAndSignIn(someoneElsesDevice, cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        var userController = client.GetController<IUserController>();

        var duplicate = await Assert.ThrowsExactlyAsync<BadRequestException>(
            () => userController.SendChangeEmailToken(new() { Email = someoneElse.Replace("@", "+mine@", StringComparison.Ordinal) }, cancellationToken));
        Assert.AreEqual(AppStrings.DuplicateEmailOrPhoneNumber, duplicate.Message);

        var throwaway = await Assert.ThrowsExactlyAsync<BadRequestException>(
            () => userController.SendChangeEmailToken(new() { Email = $"{Guid.NewGuid():N}@mailinator.com" }, cancellationToken));
        Assert.AreEqual(AppStrings.DisposableEmailNotAllowed, throwaway.Message);
    }

    [TestMethod]
    [DataRow("mailinator.com", DisplayName = "A listed domain")]
    [DataRow("inbox.yopmail.com", DisplayName = "A subdomain of a listed one")]
    public async Task SigningUpWithAThrowawayAddress_Should_BeRefused_AndMakeNoAccount(string domain)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = await StartServer(cancellationToken);

        var email = $"{Guid.NewGuid():N}@{domain}";

        using var api = RawApi(server);
        using var response = await api.PostAsJsonAsync("api/v1/Identity/SignUp", NewSignUp(email), cancellationToken);

        Assert.IsFalse(response.IsSuccessStatusCode, "A throwaway address is refused.");
        Assert.Contains(AppStrings.DisposableEmailNotAllowed, await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.IsFalse(await HasAccount(server, email), "No account was made.");
    }

    [TestMethod]
    public async Task SigningInWithACodeToAThrowawayAddress_Should_MakeNoAccount()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = await StartServer(cancellationToken);

        var email = $"{Guid.NewGuid():N}@mailinator.com";

        // The first code asked for an unknown address makes its account (See TestAccountUtils.CreateAndSignIn)
        using var api = RawApi(server);
        using var response = await api.PostAsJsonAsync("api/v1/Identity/SendOtp", new IdentityRequestDto { Email = email }, cancellationToken);

        Assert.IsFalse(response.IsSuccessStatusCode, "A throwaway address gets no code.");
        Assert.Contains(AppStrings.DisposableEmailNotAllowed, await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.IsFalse(await HasAccount(server, email), "No account was made.");
    }

    private static async Task<AppTestServer> StartServer(CancellationToken cancellationToken)
    {
        var server = new AppTestServer();
        await server.Build(configureTestServices: services =>
        {
            //#if (captcha == "reCaptcha")
            RecaptchaStandIn.AcceptEveryAnswer(services);
            //#endif
        }).Start(cancellationToken);
        return server;
    }

    private static HttpClient RawApi(AppTestServer server)
    {
        var api = server.CreateRawHttpClient();
        // The origin the api builds its e-mailed links for, which the app's clients send as well
        api.DefaultRequestHeaders.Add("X-Origin", server.WebAppAddress.ToString());
        return api;
    }

    private static SignUpRequestDto NewSignUp(string email) => new()
    {
        UserName = Guid.NewGuid().ToString(),
        Email = email,
        Password = TestAccountUtils.Password,
        //#if (captcha == "reCaptcha")
        GoogleRecaptchaResponse = "test"
        //#endif
    };

    private static async Task<bool> HasAccount(AppTestServer server, string email)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<User>>().FindByEmailAsync(email) is not null;
    }
}
