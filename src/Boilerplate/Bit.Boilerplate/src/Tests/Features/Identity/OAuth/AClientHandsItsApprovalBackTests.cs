using System.Net;
using System.Text.Json;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Tests.Features.DevMcp;
using static Boilerplate.Tests.Features.Identity.OAuth.OAuthTestClient;

namespace Boilerplate.Tests.Features.Identity.OAuth;

[TestClass]
public class AClientHandsItsApprovalBackTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A client that no longer needs an approval hands one of its tokens back at the address the metadata names (RFC 7009),
    /// and the approval ends at once, with its row in the user's sessions.
    /// </summary>
    [TestMethod]
    public async Task ATokenHandedBack_Should_EndItsApproval()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => Register(configuration)).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (_, globalAdminGrant) = await DevMcpTestUtils.SignInAsGlobalAdmin(client, cancellationToken);
        await using var _ = globalAdminGrant;

        using var httpClient = server.CreateRawHttpClient();
        using var metadata = JsonDocument.Parse(await httpClient.GetStringAsync(".well-known/oauth-authorization-server", cancellationToken));
        Assert.AreEqual($"{Issuer(server)}/oauth/revoke", metadata.RootElement.GetProperty("revocation_endpoint").GetString());

        var first = await Approve();
        var refreshToken = first.GetProperty("refresh_token").GetString()!;

        Assert.AreEqual(HttpStatusCode.BadRequest, await Revoke(server, refreshToken, cancellationToken, clientId: "another-client"), "Another client's token isn't its to hand back.");
        Assert.AreEqual(HttpStatusCode.OK, await Revoke(server, "not-a-token", cancellationToken), "A token nobody knows is no error.");
        Assert.AreEqual(HttpStatusCode.OK, await Revoke(server, (await client.Services.GetRequiredService<IAuthTokenProvider>().GetAccessToken())!, cancellationToken), "Neither is the app's own.");
        Assert.AreEqual(1, await ApprovalsListed(), "The control: none of those ended it.");

        // A renewal the client asked for meanwhile replaced the token it hands back.
        Assert.AreEqual(HttpStatusCode.OK, (await Refresh(server, refreshToken, cancellationToken)).Status);
        Assert.AreEqual(HttpStatusCode.OK, await Revoke(server, refreshToken, cancellationToken));
        Assert.AreEqual(0, await ApprovalsListed());

        var second = await Approve();
        Assert.AreEqual(HttpStatusCode.OK, await Revoke(server, second.GetProperty("access_token").GetString()!, cancellationToken));
        Assert.AreEqual(0, await ApprovalsListed(), "An access token ends its approval too.");
        Assert.AreEqual(HttpStatusCode.BadRequest, (await Refresh(server, second.GetProperty("refresh_token").GetString()!, cancellationToken)).Status);

        async Task<JsonElement> Approve()
        {
            var (verifier, challenge) = NewPkcePair();
            var approval = await client.GetController<IOAuthController>().Approve(Request(server, challenge), cancellationToken);
            return await ExchangeCode(server, approval.RedirectUrl, verifier, cancellationToken);
        }

        async Task<int> ApprovalsListed()
            => (await client.GetController<IUserController>().GetUserSessions(cancellationToken)).Count(session => session.OAuthClientId is not null);
    }
}
