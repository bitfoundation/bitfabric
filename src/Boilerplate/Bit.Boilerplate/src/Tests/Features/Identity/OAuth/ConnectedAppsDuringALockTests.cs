using System.Text.Json;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Tests.Features.DevMcp;
using static Boilerplate.Tests.Features.Identity.OAuth.OAuthTestClient;

namespace Boilerplate.Tests.Features.Identity.OAuth;

/// <summary>
/// An app its user connected goes on renewing its access while the account is locked. A new password or ending its session
/// stops it at the next renewal, and so does disabling the user (See <see cref="ADisabledUserIsKeptOutTests"/>).
/// </summary>
[TestClass]
public class ConnectedAppsDuringALockTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AConnectedApp_Should_RenewDuringTheLock()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => Register(configuration)).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        await using var anotherDevice = server.CreateAppClient();
        var (email, globalAdminGrant) = await DevMcpTestUtils.SignInAsGlobalAdmin(client, cancellationToken);
        await using var _ = globalAdminGrant;

        var refreshToken = await ConnectAnApp(server, client, cancellationToken);
        var (verifier, challenge) = NewPkcePair();
        var newApproval = await client.GetController<IOAuthController>().Approve(Request(server, challenge), cancellationToken);

        for (var i = 0; i < 5; i++)
        {
            await Assert.ThrowsAsync<KnownException>(() => anotherDevice.GetController<IIdentityController>().SignIn(new() { Email = email, Password = $"An0ther-P@ssw0rd-{i}" }, cancellationToken));
        }

        // Twice, as the second renewal goes with what the first one gave.
        refreshToken = await Renew(server, refreshToken, cancellationToken);
        await Renew(server, refreshToken, cancellationToken);

        // An app that isn't connected yet waits until the lock is over.
        AssertInvalidGrant(await PostToken(server, new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = QueryValueOf(newApproval.RedirectUrl, "code")!,
            ["client_id"] = ClientId,
            ["redirect_uri"] = RedirectUri,
            ["code_verifier"] = verifier
        }, cancellationToken));
    }

    [TestMethod]
    [DataRow("a new password")]
    [DataRow("ending its session")]
    public async Task ItsUser_Should_EndAConnectedApp(string way)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => Register(configuration)).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        await using var _ = (await DevMcpTestUtils.SignInAsGlobalAdmin(client, cancellationToken)).Grant;
        var refreshToken = await Renew(server, await ConnectAnApp(server, client, cancellationToken), cancellationToken);
        var userController = client.GetController<IUserController>();

        if (way is "a new password")
        {
            await userController.ChangePassword(new() { OldPassword = TestAccountUtils.Password, NewPassword = "N3w-P@ssw0rd", ConfirmPassword = "N3w-P@ssw0rd" }, cancellationToken);
        }
        else
        {
            var approval = (await userController.GetUserSessions(cancellationToken)).Single(session => session.OAuthClientName == ClientName);
            await userController.RevokeSession(approval.Id, cancellationToken);
        }

        AssertInvalidGrant(await Refresh(server, refreshToken, cancellationToken));
    }

    /// <summary>Approves the test's client for the signed-in user, and returns its refresh token.</summary>
    private static async Task<string> ConnectAnApp(AppTestServer server, AppClient client, CancellationToken cancellationToken)
    {
        var (verifier, challenge) = NewPkcePair();
        var approval = await client.GetController<IOAuthController>().Approve(Request(server, challenge), cancellationToken);

        return (await ExchangeCode(server, approval.RedirectUrl, verifier, cancellationToken)).GetProperty("refresh_token").GetString()!;
    }

    private static async Task<string> Renew(AppTestServer server, string refreshToken, CancellationToken cancellationToken)
    {
        var (status, body) = await Refresh(server, refreshToken, cancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, status, $"The connected app couldn't renew its access: {body}");

        return JsonDocument.Parse(body).RootElement.GetProperty("refresh_token").GetString()!;
    }

    private static void AssertInvalidGrant((HttpStatusCode Status, string Body) answer)
    {
        Assert.AreEqual(HttpStatusCode.BadRequest, answer.Status, answer.Body);
        Assert.AreEqual("invalid_grant", JsonDocument.Parse(answer.Body).RootElement.GetProperty("error").GetString());
    }
}
