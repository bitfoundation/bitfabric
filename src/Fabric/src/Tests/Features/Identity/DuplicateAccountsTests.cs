using Microsoft.AspNetCore.Identity;
using Bit.Fabric.Shared.Features.Identity.Dtos;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// One inbox is one account, and a throwaway address is none, through the app's own api (bitfabric-internal/specs/accounts.md;
/// bitfoundation/bitfabric#132).
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public class DuplicateAccountsTests
{
    [TestMethod]
    public async Task SigningUpWithAnAlias_Should_MakeNoSecondAccount_AndTellTheOwner()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);
        var alias = email.Replace("@", "+again@", StringComparison.Ordinal);

        using var api = RawApi(server);
        using var response = await api.PostAsJsonAsync("api/v1/Identity/SignUp", new SignUpRequestDto { UserName = Guid.CreateVersion7().ToString(), Email = alias, Password = TestUsers.Password }, TestContext.CancellationToken);
        Assert.IsTrue(response.IsSuccessStatusCode, "Sign up answers as for any address, telling nobody whether it has an account.");

        // The owner of the inbox hears that the account exists, at the address they signed up with
        await server.WaitForCapturedEmail(email, captured => captured.Kind is CapturedEmailKind.AccountAlreadyExists, TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        Assert.AreEqual(1, await userManager.Users.CountAsync(user => user.Email == email || user.Email == alias, TestContext.CancellationToken), "No second account.");
    }

    [TestMethod]
    public async Task GmailsDotsAndGooglemail_Should_BeTheSameAccount()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var name = Guid.CreateVersion7().ToString("N");
        var email = $"{name[..8]}.{name[8..]}@gmail.com";

        // Signed up and confirmed through the api, as the sign up and confirm pages do it (See TestUsers.SignUp)
        using (var api = RawApi(server))
        {
            using var signUp = await api.PostAsJsonAsync("api/v1/Identity/SignUp", new SignUpRequestDto { UserName = name, Email = email, Password = TestUsers.Password }, TestContext.CancellationToken);
            Assert.IsTrue(signUp.IsSuccessStatusCode);

            var confirmation = await server.WaitForCapturedEmail(email, captured => captured.Kind is CapturedEmailKind.EmailToken, TestContext.CancellationToken);
            using var confirm = await api.PostAsJsonAsync("api/v1/Identity/ConfirmEmail", new ConfirmEmailRequestDto { Email = email, Token = confirmation.Token }, TestContext.CancellationToken);
            Assert.IsTrue(confirm.IsSuccessStatusCode);
        }

        // The same inbox, written another way, signs in to the same account
        await using var client = server.CreateAppClient();
        await client.AuthManager.SignIn(new() { Email = $"{name}+other@GoogleMail.com", Password = TestUsers.Password }, TestContext.CancellationToken);

        var user = await client.GetController<IUserController>().GetCurrentUser(TestContext.CancellationToken);
        Assert.AreEqual(email, user.Email, "The account keeps the address it was made with.");
    }

    [TestMethod]
    public async Task ChangingAnEmail_Should_RefuseAnotherAccountsAlias_AndAThrowawayAddress()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var someoneElse = await TestUsers.SignUp(server, TestContext.CancellationToken);
        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        await client.AuthManager.SignIn(new() { Email = email, Password = TestUsers.Password }, TestContext.CancellationToken);
        await EnterElevatedAccess(server, client, email);

        var users = client.GetController<IUserController>();

        var duplicate = await Assert.ThrowsExactlyAsync<BadRequestException>(() => users.SendChangeEmailToken(new() { Email = someoneElse.Replace("@", "+mine@", StringComparison.Ordinal) }, TestContext.CancellationToken));
        Assert.AreEqual(AppStrings.DuplicateEmailOrPhoneNumber, duplicate.Message);

        var throwaway = await Assert.ThrowsExactlyAsync<BadRequestException>(() => users.SendChangeEmailToken(new() { Email = $"{Guid.CreateVersion7():N}@mailinator.com" }, TestContext.CancellationToken));
        Assert.AreEqual(AppStrings.DisposableEmailNotAllowed, throwaway.Message);
    }

    [TestMethod]
    [DataRow("mailinator.com", DisplayName = "A listed domain")]
    [DataRow("inbox.yopmail.com", DisplayName = "A subdomain of a listed one")]
    public async Task SigningUpWithAThrowawayAddress_Should_BeRefused_AndMakeNoAccount(string domain)
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var email = $"{Guid.CreateVersion7():N}@{domain}";

        using var api = RawApi(server);
        using var response = await api.PostAsJsonAsync("api/v1/Identity/SignUp", new SignUpRequestDto { UserName = Guid.CreateVersion7().ToString(), Email = email, Password = TestUsers.Password }, TestContext.CancellationToken);

        Assert.IsFalse(response.IsSuccessStatusCode, "A throwaway address is refused.");
        Assert.Contains(AppStrings.DisposableEmailNotAllowed, await response.Content.ReadAsStringAsync(TestContext.CancellationToken));

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        Assert.IsNull(await userManager.FindByEmailAsync(email), "No account was made.");
    }

    [TestMethod]
    public async Task SigningInWithACodeToAThrowawayAddress_Should_MakeNoAccount()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var email = $"{Guid.CreateVersion7():N}@mailinator.com";

        // The sign in popup makes the account on the first code it is asked to send (See SignInModalService)
        using var api = RawApi(server);
        using var response = await api.PostAsJsonAsync("api/v1/Identity/SendOtp", new IdentityRequestDto { Email = email }, TestContext.CancellationToken);

        Assert.IsFalse(response.IsSuccessStatusCode, "A throwaway address gets no code.");
        Assert.Contains(AppStrings.DisposableEmailNotAllowed, await response.Content.ReadAsStringAsync(TestContext.CancellationToken));

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        Assert.IsNull(await userManager.FindByEmailAsync(email), "No account was made.");
    }

    private static HttpClient RawApi(AppTestServer server)
    {
        var api = server.CreateRawHttpClient();
        // The origin the api builds the e-mailed links for (See AppTestServer.BuildAppHttpClient)
        api.DefaultRequestHeaders.Add("X-Origin", server.WebAppAddress.ToString());
        return api;
    }

    /// <summary>The code the server emails for an elevated session, entered as the app's dialog does.</summary>
    private async Task EnterElevatedAccess(AppTestServer server, AppClient client, string email)
    {
        await client.GetController<IUserController>().SendElevatedAccessToken(TestContext.CancellationToken);

        var token = server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured
            .Last(captured => captured.Kind is CapturedEmailKind.ElevatedAccess && string.Equals(captured.ToEmailAddress, email, StringComparison.OrdinalIgnoreCase)).Token;

        Assert.IsNotNull(await client.AuthManager.RefreshToken(requestedBy: "test", elevatedAccessToken: token));
    }

    public TestContext TestContext { get; set; } = default!;
}
