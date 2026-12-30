using Bit.Fabric.Server.Api.Features.AppSettings;
using Bit.Fabric.Shared.Features.AppSettings;
using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.Audit.Dtos;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Tests.Features.DevMcp;

namespace Bit.Fabric.Tests.Features.Audit;

/// <summary>
/// The activity log and the New sign-in message (See bitfabric-internal/specs/audit-log.md), through the app's own clients.
/// <c>DoNotParallelize</c>: a setting's whole-app value reaches every server the tests start meanwhile.
/// </summary>
[TestClass, DoNotParallelize]
public class ActivityLogTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task SignInsAndFailedSignInsReachTheAccountsOwnerOnly()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);
        var other = await TestUser.Create(server, cancellationToken);

        await using (var stranger = server.CreateAppClient())
        {
            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => stranger.AuthManager.SignIn(new() { Email = user.Email, Password = $"wrong-{user.Password}" }, cancellationToken));
        }

        await using var owner = server.CreateAppClient();
        Assert.IsFalse(await owner.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken), "The user is asked for a second factor.");

        var mine = (await owner.GetController<IAuditController>().WithQuery(new ODataQuery { OrderBy = "At desc" }.ToString()!).GetMine(cancellationToken)).Items!;

        var signIn = mine.First(row => row.Action is AuditAction.SignedIn);
        Assert.AreEqual("Password", Change(signIn, "Method").After, "The sign-in row doesn't say a password was used.");
        Assert.AreEqual(user.Id, signIn.UserId);

        var failed = mine.Single(row => row.Action is AuditAction.SignInFailed);
        Assert.AreEqual("WrongPassword", Change(failed, "Reason").After, "The failed sign-in doesn't say why it failed.");
        Assert.IsNull(failed.UserId, "A failed sign-in is credited to someone.");
        Assert.AreEqual(user.Id, failed.AboutUserId);
        Assert.IsNotNull(failed.Ip, "The owner doesn't see where a failed sign-in on their account came from.");

        Assert.IsTrue(mine.All(row => row.UserId == user.Id || row.AboutUserId == user.Id), "The user sees a row about someone else.");
        Assert.DoesNotContain(row => row.AboutUserId == other.Id, mine, "The user sees another user's activity.");
    }

    [TestMethod]
    [DataRow("Web", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36 OPR/125.0.0.0", DisplayName = "a browser")]
    [DataRow("Android", "Google Android 16", DisplayName = "the Android app")]
    public async Task ASessionAndItsSignInRowNameTheDeviceAlike(string platform, string userAgent)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);
        var jsonOptions = server.WebApp.Services.GetRequiredService<JsonSerializerOptions>();

        // A raw client, as the app's own HttpClient sends the test host's platform and no User-Agent.
        using var httpClient = server.CreateRawHttpClient();
        httpClient.DefaultRequestHeaders.Add("X-App-Platform", platform);
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);

        using var signInResponse = await httpClient.PostAsync("api/v1/Identity/SignIn",
            JsonContent.Create(new SignInRequestDto { Email = user.Email, Password = user.Password }, jsonOptions.GetTypeInfo<SignInRequestDto>()), cancellationToken);
        signInResponse.EnsureSuccessStatusCode();
        var accessToken = (await signInResponse.Content.ReadFromJsonAsync(jsonOptions.GetTypeInfo<SignInResponseDto>(), cancellationToken))!.AccessToken!;

        // What the app sends right after it signs in.
        using (var updateSession = new HttpRequestMessage(HttpMethod.Post, "api/v1/User/UpdateSession")
        {
            Content = JsonContent.Create(new UpdateUserSessionRequestDto { PlatformType = Enum.Parse<AppPlatformType>(platform) }, jsonOptions.GetTypeInfo<UpdateUserSessionRequestDto>())
        })
        {
            updateSession.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            (await httpClient.SendAsync(updateSession, cancellationToken)).EnsureSuccessStatusCode();
        }

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sessionId = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetSessionId();

        var session = await dbContext.UserSessions.IgnoreQueryFilters().SingleAsync(session => session.Id == sessionId, cancellationToken);
        var signIn = await dbContext.AuditEntries.IgnoreQueryFilters().Where(e => e.UserId == user.Id && e.Action == AuditAction.SignedIn)
            .OrderByDescending(e => e.At).FirstAsync(cancellationToken);

        Assert.IsFalse(string.IsNullOrEmpty(session.DeviceInfo), "The session names no device, so the check below proves nothing.");
        Assert.AreEqual(session.DeviceInfo, signIn.Device, "The activity log names the device otherwise than the sessions list.");
    }

    [TestMethod]
    public async Task ASignInFromANewIpSendsOneNewSignInMessage()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);

        // The account's earlier sign-ins came from elsewhere.
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries
                .Where(e => e.UserId == user.Id && e.Action == AuditAction.SignedIn)
                .ExecuteUpdateAsync(setters => setters.SetProperty(e => e.Ip, "203.0.113.7"), cancellationToken);
        }

        await using (var client = server.CreateAppClient())
        {
            await client.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken);
        }

        await server.WaitForCapturedEmail(user.Email, captured => captured.Kind is CapturedEmailKind.NewSignIn, cancellationToken);

        await using (var client = server.CreateAppClient())
        {
            await client.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken);

            var signIns = (await client.GetController<IAuditController>().WithQuery(new ODataQuery { OrderBy = "At desc" }.ToString()!).GetMine(cancellationToken)).Items!
                .Where(row => row.Action is AuditAction.SignedIn).ToArray();

            Assert.IsFalse(signIns[0].Alerted, "Signing in again from the same IP sent another New sign-in message.");
            Assert.IsTrue(signIns[1].Alerted, "The sign-in from the new IP doesn't say it sent a New sign-in message.");
        }

        var alerts = server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured.Count(captured => captured.Kind is CapturedEmailKind.NewSignIn && captured.IsTo(user.Email));
        Assert.AreEqual(1, alerts, "A sign-in from a new IP sends one New sign-in email, and the next one from it none.");
    }

    [TestMethod]
    public async Task AUserGroupsHistoryStartsWithItsCreation()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        var roles = adminClient.GetController<IRoleManagementController>();

        // Without an id, as the User groups page sends it, so the database would make one.
        var group = await roles.Create(new() { Name = $"history-{Guid.NewGuid():N}" }, cancellationToken);

        try
        {
            group.Name = $"renamed-{Guid.NewGuid():N}";
            await roles.Update(group, cancellationToken);

            var history = (await adminClient.GetController<IAuditController>().GetItemHistory(AuditItemType.UserGroup, group.Id.ToString(), cancellationToken)).Items!;

            Assert.Contains(row => row.Action is AuditAction.Updated, history, "The control: renaming the group wrote no row of it.");
            Assert.Contains(row => row.Action is AuditAction.Created, history, "The user group's history doesn't start with its creation.");
        }
        finally
        {
            await roles.Delete(group.Id, CancellationToken.None);
        }
    }

    [TestMethod]
    public async Task ANotificationToAUserGroupIsInItsHistory()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        var roles = adminClient.GetController<IRoleManagementController>();

        var group = await roles.Create(new() { Name = $"notified-{Guid.NewGuid():N}" }, cancellationToken);

        try
        {
            await roles.SendNotification(new() { RoleId = group.Id, Message = "We open at noon.", PageUrl = PageUrls.About }, cancellationToken);

            var history = (await adminClient.GetController<IAuditController>().GetItemHistory(AuditItemType.UserGroup, group.Id.ToString(), cancellationToken)).Items!;

            var row = history.Single(row => row.Action is AuditAction.NotificationSent);
            Assert.AreEqual(adminId, row.UserId);
            Assert.AreEqual(group.Name, row.ItemTitle);
            Assert.AreSequenceEqual(new[] { "We open at noon.", PageUrls.About }, row.Changes.Select(change => change.After));
        }
        finally
        {
            await roles.Delete(group.Id, CancellationToken.None);
        }
    }

    [TestMethod]
    public async Task YourActivityNamesWhoEndedYourSessionWithoutTheirEmailDeviceOrIp()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);

        await using var endedDevice = server.CreateAppClient();
        await endedDevice.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken);

        await using var ownDevice = server.CreateAppClient();
        await ownDevice.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminId, globalAdminGrant) = await SignInGlobalAdmin(adminClient);
        await using var _ = globalAdminGrant;

        var adminName = $"Admin {Guid.NewGuid():N}";
        await adminClient.GetController<IUserController>().Update(new() { FullName = adminName }, cancellationToken);

        await adminClient.GetController<IUserManagementController>().RevokeUserSession(await SessionIdOf(endedDevice), cancellationToken);

        var mine = (await ownDevice.GetController<IAuditController>().GetMine(cancellationToken)).Items!;

        var ended = mine.Single(row => row.Action is AuditAction.SessionRevoked);
        Assert.AreEqual(adminId, ended.UserId, "The row doesn't say who ended her session.");
        Assert.AreEqual(adminName, ended.UserName, "The row doesn't name who ended her session.");
        Assert.AreEqual(user.Id, ended.AboutUserId);
        Assert.IsNull(ended.UserEmail, "She sees the admin's email.");
        Assert.IsNull(ended.Device, "She sees the admin's device.");
        Assert.IsNull(ended.Ip, "She sees the admin's IP.");

        Assert.Contains(row => row.UserId == user.Id && row.Ip is not null, mine, "Her own rows lost their IP along with the admin's.");

        var asTheAdminSeesIt = (await adminClient.GetController<IAuditController>().WithQuery(new ODataQuery { Filter = $"Id eq {ended.Id}" }.ToString()!).GetLog(cancellationToken)).Items!.Single();
        Assert.IsNotNull(asTheAdminSeesIt.Ip, "The control: the row has no IP to keep from her.");
    }

    [TestMethod]
    public async Task APasswordChangeIsRecordedWithoutThePassword()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);

        await using var client = server.CreateAppClient();
        await client.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken);

        var newPassword = $"Pw-{Guid.NewGuid():N}";
        await client.GetController<IUserController>().ChangePassword(new() { OldPassword = user.Password, NewPassword = newPassword, ConfirmPassword = newPassword }, cancellationToken);

        string passwordHash;
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            passwordHash = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(u => u.Id == user.Id).Select(u => u.PasswordHash!).SingleAsync(cancellationToken);
        }

        var mine = (await client.GetController<IAuditController>().GetMine(cancellationToken)).Items!;

        var changed = mine.Single(row => row.Action is AuditAction.PasswordChanged);
        Assert.AreEqual(AuditItemType.Account, changed.ItemType);
        Assert.AreEqual(user.Id, changed.UserId, "The password change isn't credited to the user who made it.");
        Assert.AreEqual(user.Id, changed.AboutUserId);

        string[] secrets = [user.Password, newPassword, passwordHash];
        Assert.DoesNotContain(row => row.Changes.Any(change => secrets.Any(secret => $"{change.Before} {change.After}".Contains(secret, StringComparison.Ordinal))), mine,
            "A row of the activity log holds a password or its hash.");
    }

    [TestMethod]
    public async Task SavingAndResettingASettingRecordItsValueBeforeAndAfter()
    {
        const string passwordLength = "Identity:Password:RequiredLength";

        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminId, globalAdminGrant) = await SignInGlobalAdmin(adminClient);
        await using var _ = globalAdminGrant;

        var appSettings = adminClient.GetController<IAppSettingsController>();

        try
        {
            var saved = await appSettings.Save(new() { Key = passwordLength, Value = "12" }, cancellationToken);
            saved = await appSettings.Save(new() { Key = passwordLength, Value = "14", Version = saved.Version }, cancellationToken);
            await appSettings.Reset(saved, cancellationToken);
        }
        finally
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().AppSettings
                .Where(row => row.TenantId == null)
                .Where(row => row.Key == passwordLength)
                .ExecuteDeleteAsync(CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<AppSettingsStore>().Reload(CancellationToken.None);
        }

        var history = (await adminClient.GetController<IAuditController>().WithQuery(new ODataQuery { Filter = $"UserId eq {adminId}" }.ToString()!)
            .GetItemHistory(AuditItemType.Setting, passwordLength, cancellationToken)).Items!;

        var saving = Change(history.Single(row => row.Action is AuditAction.Created), "Value");
        Assert.AreEqual((null, "12"), (saving.Before, saving.After), "The first save doesn't record the value it set.");

        var changing = Change(history.Single(row => row.Action is AuditAction.Updated), "Value");
        Assert.AreEqual(("12", "14"), (changing.Before, changing.After), "Changing the value doesn't record it before and after.");

        var resetting = Change(history.Single(row => row.Action is AuditAction.Deleted), "Value");
        Assert.AreEqual(("14", null), (resetting.Before, resetting.After), "The reset doesn't record the value it took away.");
    }

    [TestMethod]
    public async Task AWrongPasswordWhenAskingForTheSecondFactorIsAFailedSignInItsOwnerSees()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var owner = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(owner, cancellationToken);
        await DevMcpTestUtils.EnableTwoFactorAndSignInWithIt(owner, email, userId, cancellationToken);

        await using (var stranger = server.CreateAppClient())
        {
            await Assert.ThrowsExactlyAsync<BadRequestException>(() => stranger.GetController<IIdentityController>().SendTwoFactorToken(new() { Email = email, Password = "wrong-P@ssw0rd" }, cancellationToken));
        }

        var mine = (await owner.GetController<IAuditController>().GetMine(cancellationToken)).Items!;

        var failed = mine.Single(row => row.Action is AuditAction.SignInFailed);
        Assert.AreEqual("WrongPassword", Change(failed, "Reason").After, "The failed sign-in doesn't say why it failed.");
        Assert.IsNull(failed.UserId, "A failed sign-in is credited to someone.");
        Assert.AreEqual(userId, failed.AboutUserId);
        Assert.IsNotNull(failed.Ip, "The owner doesn't see where the attempt came from.");
    }

    [TestMethod]
    public async Task AGlobalAdminSeesAnotherTenantsRowsOnlyOnceSwitchedIntoIt()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (ownerEmail, _) = await TestAccountUtils.CreateAndSignIn(ownerClient, cancellationToken);
        await TestAccountUtils.Elevate(ownerClient, ownerEmail, cancellationToken);
        var tenant = await ownerClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);

        Guid[] tenantsRows;
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            tenantsRows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.Where(e => e.TenantId == tenant.Id).Select(e => e.Id).ToArrayAsync(cancellationToken);
        }

        Assert.IsNotEmpty(tenantsRows, "The control: creating the tenant wrote no row of it.");

        // Signed into the seeded tenant (See MakeGlobalAdmin).
        await using var adminClient = server.CreateAppClient();
        var (_, globalAdminGrant) = await SignInGlobalAdmin(adminClient);
        await using var __ = globalAdminGrant;

        var audit = adminClient.GetController<IAuditController>();
        var theTenantsRows = new ODataQuery { Filter = $"Id in ({string.Join(", ", tenantsRows)})" }.ToString()!;

        Assert.IsEmpty((await audit.WithQuery(theTenantsRows).GetLog(cancellationToken)).Items!, "A global admin signed into one tenant sees another tenant's rows.");

        Assert.IsTrue(await adminClient.AuthManager.SwitchTenant(tenant.Id, cancellationToken));

        Assert.HasCount(tenantsRows.Length, (await audit.WithQuery(theTenantsRows).GetLog(cancellationToken)).Items!, "Switched into the tenant, the global admin doesn't see its rows.");
    }

    /// <summary>A new account made a global admin, with a stepped-up session. Dispose the grant.</summary>
    private async Task<(Guid UserId, TestAccountUtils.GlobalAdminGrant Grant)> SignInGlobalAdmin(AppClient client)
    {
        var cancellationToken = TestContext.CancellationToken;

        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var grant = await TestAccountUtils.MakeGlobalAdmin(client, userId, cancellationToken);

        try
        {
            await TestAccountUtils.Elevate(client, email, cancellationToken);
        }
        catch
        {
            await grant.DisposeAsync();
            throw;
        }

        return (userId, grant);
    }

    private static async Task<Guid> SessionIdOf(AppClient client)
    {
        var accessToken = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");

        return IAuthTokenProvider.ParseAccessToken(accessToken!, validateExpiry: false).GetSessionId();
    }

    private static AuditChangeDto Change(AuditEntryDto row, string field) => row.Changes.Single(change => change.Field == field);
}
