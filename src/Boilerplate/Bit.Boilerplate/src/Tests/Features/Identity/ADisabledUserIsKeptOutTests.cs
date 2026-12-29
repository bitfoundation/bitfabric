//+:cnd:noEmit
using System.Text.Json;
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Identity.OAuth;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif
using static Boilerplate.Tests.Features.Identity.OAuth.OAuthTestClient;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A global admin disables a user: every session of theirs ends, the ones their connected apps hold included, and no way
/// to sign in lets them back in. Each says the account is disabled, but only to someone who proved it is theirs. Enabling
/// the user gives all of it back.
/// </summary>
[TestClass]
public class ADisabledUserIsKeptOutTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ADisabledUserIsKeptOut()
    {
        var cancellationToken = TestContext.CancellationToken;
        using var providers = new IdTokenStandIn();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: providers.Serve, configureTestConfiguration: providers.Configure).Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (_, adminId, userManagement, grant) = await SignInAsAdmin(adminClient);
        await using var _ = grant;

        // Signed in on two devices, with a password, and a code to reset it already mailed.
        await using var device = server.CreateAppClient();
        await using var otherDevice = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(device, cancellationToken);
        await TestAccountUtils.SetPassword(server, userId, cancellationToken);
        await otherDevice.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken);

        await using var anonymous = server.CreateAppClient();
        var identity = anonymous.GetController<IIdentityController>();
        await identity.SendResetPasswordToken(new() { Email = email }, cancellationToken);
        var resetCode = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.ResetPassword, cancellationToken);

        Assert.AreEqual(2, await CountSessions(server, userId), "The control: both devices are signed in.");
        var refreshToken = await device.Services.GetRequiredService<IStorageService>().GetItem("refresh_token");

        async Task<string> AnswerToAWrongPassword() => (await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => identity.SignIn(new() { Email = email, Password = "wrong-Password-1" }, cancellationToken))).Message;
        var wrongPasswordWhileEnabled = await AnswerToAWrongPassword();

        await userManagement.Disable(userId, cancellationToken);

        // ---- Their sessions ended, and the device is told why as it asks for its next token ----
        Assert.AreEqual(0, await CountSessions(server, userId));

        var refused = await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => identity.Refresh(new() { RefreshToken = refreshToken }, cancellationToken));
        Assert.AreEqual(AppStrings.UserDisabled, refused.Message);

        //#if (signalR == true)
        var otherToken = await otherDevice.Services.GetRequiredService<IStorageService>().GetItem("access_token");
        Assert.AreEqual(AppStrings.UserDisabled, await SignalR.SignedOutDevicesLeaveTheHubTests.MessageOnceRevoked(otherDevice,
            IAuthTokenProvider.ParseAccessToken(otherToken, validateExpiry: false).GetSessionId(), cancellationToken), "The open app didn't say why it signed out.");
        //#endif

        // ---- A wrong password gets the answer it got before, so trying one tells a stranger nothing about the account ----
        Assert.AreEqual(wrongPasswordWhileEnabled, await AnswerToAWrongPassword());

        // ---- No way in works, and each says why ----
        await AssertDisabled("password", () => identity.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken));

        await identity.SendOtp(new() { Email = email }, null, cancellationToken);
        var code = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
        await AssertDisabled("mailed code", () => identity.SignIn(new() { Email = email, Otp = code.Token }, cancellationToken));

        // Google's button, and every provider's icon, sign in with a code of the same kind.
        var signInPage = await identity.SignInWithIdToken(new() { Provider = "Google", IdToken = providers.Google(Guid.NewGuid().ToString("N"), email) }, cancellationToken);
        var googleCode = System.Web.HttpUtility.ParseQueryString(signInPage[signInPage.IndexOf('?')..])["otp"];
        await AssertDisabled("Google", () => identity.SignIn(new() { Email = email, Otp = googleCode }, cancellationToken));

        const string newPassword = "new-Password-1";
        await AssertDisabled("password reset", () => identity.ResetPassword(new() { Email = email, Token = resetCode.Token, Password = newPassword, ConfirmPassword = newPassword }, cancellationToken));

        // An account whose first code was mailed or texted before it was disabled.
        var newEmail = MagicLinkSignInUtils.NewTestEmail();
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identity.SendOtp(new() { Email = newEmail }, null, cancellationToken));
        var confirmation = await server.WaitForCapturedEmail(newEmail, e => e.Kind is CapturedEmailKind.EmailToken, cancellationToken);
        await userManagement.Disable(await TestAccountUtils.ReadUserId(server, newEmail, cancellationToken), cancellationToken);
        await AssertDisabled("email confirmation", () => identity.ConfirmEmail(new() { Email = newEmail, Token = confirmation.Token }, cancellationToken));

        var phoneNumber = $"+1{Random.Shared.Next(200, 1000)}{Random.Shared.Next(200, 1000)}{Random.Shared.Next(1000, 9000)}";
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identity.SendOtp(new() { PhoneNumber = phoneNumber }, null, cancellationToken));
        var texted = await server.WaitForCapturedSms(phoneNumber, cancellationToken);
        await userManagement.Disable(await ReadUserIdByPhone(server, phoneNumber), cancellationToken);
        await AssertDisabled("phone confirmation", () => identity.ConfirmPhone(new() { PhoneNumber = phoneNumber, Token = Regex.Match(texted.MessageText, @"\d{6}").Value }, cancellationToken));

        Assert.AreEqual(0, await CountSessions(server, userId), "A refused sign-in opened a session.");

        // ---- The Users page lists them as disabled, and the activity log has it ----
        var listed = (await userManagement.WithQuery(new ODataQuery { Filter = $"Id eq {userId}" }.ToString()!).GetUsers(cancellationToken)).Items.Single();
        Assert.IsNotNull(listed.DisabledOn);
        Assert.AreSequenceEqual(new[] { AuditAction.Disabled }, await ReadActions(server, userId, adminId));

        // Doing it again changes nothing.
        await userManagement.Disable(userId, cancellationToken);
        Assert.HasCount(1, await ReadActions(server, userId, adminId));

        // ---- Enabled again, they sign in as before, with the password they had ----
        await userManagement.Enable(userId, cancellationToken);

        Assert.IsFalse(string.IsNullOrWhiteSpace((await identity.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken)).AccessToken));
        Assert.AreSequenceEqual(new[] { AuditAction.Disabled, AuditAction.Enabled }, await ReadActions(server, userId, adminId));
    }

    /// <summary>
    /// A global admin with two-factor on, disabled by another one: the second factor comes before the refusal, and the
    /// application they connected can neither renew its token nor exchange the code it was just given.
    /// </summary>
    [TestMethod]
    public async Task ADisabledUsersConnectedAppsAreCutOff()
    {
        var cancellationToken = TestContext.CancellationToken;
        var clientId = $"disabled-user-client-{Guid.NewGuid():N}";

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => Register(configuration, clientId)).Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (_, _, userManagement, adminGrant) = await SignInAsAdmin(adminClient);
        await using var _ = adminGrant;

        await using var userClient = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(userClient, cancellationToken);
        var sharedKey = await TestAccountUtils.EnableTwoFactorAndSignInWithIt(userClient, email, userId, cancellationToken);
        await using var __ = await TestAccountUtils.MakeGlobalAdmin(userClient, userId, cancellationToken);

        var oauth = userClient.GetController<IOAuthController>();
        var (verifier, challenge) = NewPkcePair();
        var approval = await oauth.Approve(Request(server, challenge, clientId: clientId), cancellationToken);
        var granted = await ExchangeCode(server, approval.RedirectUrl, verifier, cancellationToken, clientId: clientId);
        var renewed = JsonDocument.Parse((await Refresh(server, granted.GetProperty("refresh_token").GetString()!, cancellationToken, clientId)).Body).RootElement;
        var applicationRefreshToken = renewed.GetProperty("refresh_token").GetString()!;

        var (unusedVerifier, unusedChallenge) = NewPkcePair();
        var unusedApproval = await oauth.Approve(Request(server, unusedChallenge, clientId: clientId), cancellationToken);

        await userManagement.Disable(userId, cancellationToken);

        Assert.AreEqual(0, await CountSessions(server, userId), "Disabling a user leaves the applications they connected signed in as them.");

        AssertInvalidGrant("renewing the token", await Refresh(server, applicationRefreshToken, cancellationToken, clientId));
        AssertInvalidGrant("exchanging a code approved before", await PostToken(server, new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = QueryValueOf(unusedApproval.RedirectUrl, "code")!,
            ["client_id"] = clientId,
            ["redirect_uri"] = RedirectUri,
            ["code_verifier"] = unusedVerifier
        }, cancellationToken));

        await using var anonymous = server.CreateAppClient();
        var identity = anonymous.GetController<IIdentityController>();

        Assert.IsTrue((await identity.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken)).RequiresTwoFactor, "The password alone tells that the account is disabled.");
        await AssertDisabled("second factor", () => identity.SignIn(new() { Email = email, Password = TestAccountUtils.Password, TwoFactorCode = TestAccountUtils.AuthenticatorCode(sharedKey) }, cancellationToken));
    }

    /// <summary>
    /// Nobody disables themselves, only a global admin disables or enables a global admin, and both actions take
    /// Users_Manage and the step-up.
    /// </summary>
    [TestMethod]
    public async Task OnlyAnotherAdminDisablesAUser()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        // Signed in with a password, which gives no step-up, as the mailed code's sign-in would.
        await using var adminClient = server.CreateAppClient();
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await TestAccountUtils.SetPassword(server, adminId, cancellationToken);
        await adminClient.AuthManager.SignIn(new() { Email = adminEmail, Password = TestAccountUtils.Password }, cancellationToken);
        await using var _ = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);
        var userManagement = adminClient.GetController<IUserManagementController>();

        await using var managerClient = server.CreateAppClient();
        var (managerEmail, managerId) = await TestAccountUtils.CreateAndSignIn(managerClient, cancellationToken);
        var managersUserManagement = managerClient.GetController<IUserManagementController>();

        foreach (var action in new[] { userManagement.Disable, userManagement.Enable })
        {
            await Assert.ThrowsAsync<ForbiddenException>(() => action(managerId, cancellationToken), "The step-up isn't asked for.");
        }

        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);
        var themselves = await Assert.ThrowsExactlyAsync<BadRequestException>(() => userManagement.Disable(adminId, cancellationToken));
        Assert.AreEqual(AppStrings.UserCantDisableItselfErrorMessage, themselves.Message);

        // Elevated, and a member of the tenant both are in, but without Users_Manage.
        //#if (multitenant == true)
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.TenantMemberships.AddRangeAsync([.. new[] { adminId, managerId }.Select(userId => new TenantMembership { TenantId = TenantConfiguration.FallbackTenantId, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow })], cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        Assert.IsTrue(await managerClient.AuthManager.SwitchTenant(TenantConfiguration.FallbackTenantId, cancellationToken));
        //#endif
        await TestAccountUtils.Elevate(managerClient, managerEmail, cancellationToken);

        foreach (var action in new[] { managersUserManagement.Disable, managersUserManagement.Enable })
        {
            await Assert.ThrowsAsync<ForbiddenException>(() => action(adminId, cancellationToken), "Users_Manage isn't asked for.");
        }

        // With Users_Manage, yet no global admin.
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.UserClaims.AddAsync(new()
            {
                UserId = managerId,
                ClaimType = AppClaimTypes.FEATURES,
                ClaimValue = AppFeatures.Management.Users_Manage,
                //#if (multitenant == true)
                TenantId = TenantConfiguration.FallbackTenantId
                //#endif
            }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await managerClient.AuthManager.RefreshToken(requestedBy: nameof(OnlyAnotherAdminDisablesAUser));

        foreach (var action in new[] { managersUserManagement.Disable, managersUserManagement.Enable })
        {
            var globalAdmin = await Assert.ThrowsExactlyAsync<BadRequestException>(() => action(adminId, cancellationToken));
            Assert.AreEqual(AppStrings.UserCantDisableGlobalAdminErrorMessage, globalAdmin.Message);
        }

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            Assert.IsFalse(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AnyAsync(u => (u.Id == adminId || u.Id == managerId) && u.DisabledOn != null, cancellationToken),
                "A refused call disabled someone.");
        }
    }

    private async Task<(string Email, Guid UserId, IUserManagementController UserManagement, TestAccountUtils.GlobalAdminGrant Grant)> SignInAsAdmin(AppClient client)
    {
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);
        var grant = await TestAccountUtils.MakeGlobalAdmin(client, userId, TestContext.CancellationToken);
        await TestAccountUtils.Elevate(client, email, TestContext.CancellationToken);

        return (email, userId, client.GetController<IUserManagementController>(), grant);
    }

    private static async Task AssertDisabled(string wayIn, Func<Task> signIn)
    {
        var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(signIn, $"The {wayIn} signs a disabled user in.");
        Assert.AreEqual(AppStrings.UserDisabled, refused.Message, $"The {wayIn} doesn't say that the account is disabled.");
    }

    private static void AssertInvalidGrant(string what, (HttpStatusCode Status, string Body) response)
    {
        Assert.AreEqual(HttpStatusCode.BadRequest, response.Status, $"{what}: {response.Body}");
        Assert.AreEqual("invalid_grant", JsonDocument.Parse(response.Body).RootElement.GetProperty("error").GetString(), what);
    }

    private async Task<Guid> ReadUserIdByPhone(AppTestServer server, string phoneNumber)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(user => user.PhoneNumber == phoneNumber).Select(user => user.Id).SingleAsync(TestContext.CancellationToken);
    }

    private async Task<int> CountSessions(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.CountAsync(session => session.UserId == userId, TestContext.CancellationToken);
    }

    private async Task<AuditAction[]> ReadActions(AppTestServer server, Guid userId, Guid adminId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.IgnoreQueryFilters()
            .Where(entry => entry.AboutUserId == userId && entry.UserId == adminId && (entry.Action == AuditAction.Disabled || entry.Action == AuditAction.Enabled))
            .OrderBy(entry => entry.At)
            .Select(entry => entry.Action)
            .ToArrayAsync(TestContext.CancellationToken);
    }
}
