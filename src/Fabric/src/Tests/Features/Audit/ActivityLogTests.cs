using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.Audit.Dtos;
using Bit.Fabric.Shared.Features.Identity.Dtos;

namespace Bit.Fabric.Tests.Features.Audit;

/// <summary>The activity log's sign-in rows and the New sign-in message (See bitfabric-internal/specs/audit-log.md), through the app's own clients.</summary>
[TestClass]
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

    private static async Task<Guid> SessionIdOf(AppClient client)
    {
        var accessToken = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");

        return IAuthTokenProvider.ParseAccessToken(accessToken!, validateExpiry: false).GetSessionId();
    }

    private static AuditChangeDto Change(AuditEntryDto row, string field) => row.Changes.Single(change => change.Field == field);
}
