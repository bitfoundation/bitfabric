using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;
using Boilerplate.Server.Api.Features.Identity.OAuth.Models;
using Boilerplate.Tests.Features.DevMcp;
using static Boilerplate.Tests.Features.Identity.OAuth.OAuthTestClient;

namespace Boilerplate.Tests.Features.Identity.OAuth;

[TestClass]
public class OAuthClientRevocationTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// An application a user authorized shows in her sessions under its own name and scope, so she can revoke it, and is
    /// never taken for one of her devices: it gets none of her codes by push, doesn't make her count as online, and stays
    /// when her devices are signed out. The operator sees every client that holds a grant - those that describe themselves
    /// with a metadata document and are stored nowhere included - and revoking one ends its access for every user.
    /// <para>
    /// Not parallelized: it reads the deployment-wide count of online users.
    /// </para>
    /// </summary>
    [TestMethod, DoNotParallelize]
    public async Task OAuthClientRevocation()
    {
        var cancellationToken = TestContext.CancellationToken;

        // Of this test alone: the operator's screen reports across every user of the shared database.
        var clientId = $"managed-test-client-{Guid.NewGuid():N}";

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => Register(configuration, clientId)).Start(cancellationToken);

        await using var userClient = server.CreateAppClient();
        var (email, globalAdminGrant) = await DevMcpTestUtils.SignInAsGlobalAdmin(userClient, cancellationToken);
        await using var _ = globalAdminGrant;

        var (verifier, challenge) = NewPkcePair();
        var approval = await userClient.GetController<IOAuthController>().Approve(Request(server, challenge, clientId: clientId), cancellationToken);
        var granted = await ExchangeCode(server, approval.RedirectUrl, verifier, cancellationToken, clientId: clientId);
        var applicationSessionId = SessionIdOf(granted.GetProperty("access_token").GetString()!);

        // ---- The user finds the application in her sessions, named, with what it may do ----
        var grantedSession = (await userClient.GetController<IUserController>().GetUserSessions(cancellationToken))
            .SingleOrDefault(session => session.OAuthClientId is not null);

        Assert.IsNotNull(grantedSession, "The grant should show up as a session of hers, marked as an application.");
        Assert.AreEqual(clientId, grantedSession.OAuthClientId);
        Assert.AreEqual(ClientName, grantedSession.OAuthClientName, "Its own name, so the row reads as something she recognises.");
        Assert.AreEqual(OAuthScopes.DevMcp, grantedSession.OAuthScope, "She judges whether to revoke it by what it may do.");
        Assert.IsNull(grantedSession.DeviceInfo, "An application isn't a device; the sessions list guessed an operating system from its name.");

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var trusted = await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions
                .Where(session => session.Id == applicationSessionId)
                .Select(session => session.Trusted)
                .SingleAsync(cancellationToken);

            Assert.IsFalse(trusted, "Somebody else's application must never be where her step-up code, second factor or reset token is pushed to.");
        }

        // ---- An application refreshing its token doesn't make its user count as online ----
        await using var adminClient = server.CreateAppClient();
        var (adminEmail, adminUserId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var __ = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminUserId, cancellationToken);

        var userId = await TestAccountUtils.ReadUserId(server, email, cancellationToken);
        var userManagement = adminClient.GetController<IUserManagementController>();

        await SetDeviceSessionsLastSeen(server, userId, TimeSpan.FromDays(1));
        var onlineWithTheApplicationAlone = await userManagement.GetOnlineUsersCount(cancellationToken);

        await SetDeviceSessionsLastSeen(server, userId, TimeSpan.Zero);
        var onlineWithADevice = await userManagement.GetOnlineUsersCount(cancellationToken);

        Assert.AreEqual(onlineWithTheApplicationAlone + 1, onlineWithADevice,
            "She is online on a device of hers, not because an application she authorized keeps refreshing its token.");

        // ---- Revoking all of her sessions takes her devices and leaves the applications, revoked one by one ----
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        await userClient.GetController<IUserController>().RevokeOtherSessions(cancellationToken);
        Assert.Contains(session => session.Id == applicationSessionId, await userManagement.GetUserSessions(userId, cancellationToken),
            "Signing out of all her other devices took the application too.");

        Assert.Contains(session => session.OAuthClientId is null, await userManagement.GetUserSessions(userId, cancellationToken),
            "The control: her own device is there for Revoke all sessions to take.");

        await userManagement.RevokeAllUserSessions(userId, cancellationToken);

        Assert.AreEqual(applicationSessionId, (await userManagement.GetUserSessions(userId, cancellationToken)).Single().Id);

        // ---- The operator sees every client holding a grant, one stored nowhere included ----
        // A metadata-document client's grant, on the operator's own session: its client id matches nothing stored.
        var selfDescribedClientId = $"https://example.test/{Guid.NewGuid():N}/client.json";

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await dbContext.OAuthGrants.AddAsync(new OAuthGrant
            {
                UserSessionId = IAuthTokenProvider.ParseAccessToken(await DevMcpTestUtils.AccessToken(adminClient), validateExpiry: false).GetSessionId(),
                ClientId = selfDescribedClientId,
                Scope = OAuthScopes.DevMcp,
                Resource = "https://example.test/dev-mcp",
                RefreshTokenId = Guid.CreateVersion7()
            }, cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var management = adminClient.GetController<IOAuthClientManagementController>();
        var clients = await management.GetAllClients(cancellationToken);

        var selfDescribed = clients.SingleOrDefault(client => client.ClientId == selfDescribedClientId);

        Assert.IsNotNull(selfDescribed, "Every modern client describes itself with a metadata document and is stored nowhere, so the operator could never revoke one.");
        Assert.AreEqual(OAuthClientKind.MetadataDocument, selfDescribed.Kind);
        Assert.AreEqual("example.test", selfDescribed.Origin, "The origin is the part such a client can't forge.");
        Assert.AreEqual(1, selfDescribed.ActiveGrants);

        var configured = clients.SingleOrDefault(client => client.ClientId == clientId);

        Assert.IsNotNull(configured);
        Assert.AreEqual(OAuthClientKind.Configured, configured.Kind, "A client the operator declared is marked as the only vouched-for kind.");
        Assert.AreEqual(1, configured.ActiveGrants);

        // ---- Revoking the client ends its access for every user ----
        Assert.AreEqual(1, await management.RevokeGrants(new() { ClientId = clientId }, cancellationToken));

        var (status, body) = await Refresh(server, granted.GetProperty("refresh_token").GetString()!, cancellationToken, clientId);

        Assert.AreEqual(HttpStatusCode.BadRequest, status, $"The refresh token issued to a revoked client still works: {body}");
        Assert.AreEqual(0, (await management.GetAllClients(cancellationToken)).Single(client => client.ClientId == clientId).ActiveGrants);
    }

    private async Task SetDeviceSessionsLastSeen(AppTestServer server, Guid userId, TimeSpan ago)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var lastSeen = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().Subtract(ago).ToUnixTimeSeconds();
        var grantedSessionIds = dbContext.OAuthGrants.Select(grant => grant.UserSessionId);

        await dbContext.UserSessions
            .Where(session => session.UserId == userId && !grantedSessionIds.Contains(session.Id))
            .ExecuteUpdateAsync(session => session.SetProperty(s => s.StartedOn, lastSeen).SetProperty(s => s.RenewedOn, lastSeen), TestContext.CancellationToken);
    }
}
