//+:cnd:noEmit
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;
using static Boilerplate.Tests.Features.Identity.OAuth.OAuthTestClient;

namespace Boilerplate.Tests.Features.DevMcp;

// DoNotParallelize: the authorization policies of every server the tests run read one clock.
[TestClass, DoNotParallelize]
public class DevMcpTakesARecentConfirmationTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// /dev-mcp takes the app's own session for 30 minutes after its user confirmed it's them, as the Users page does, and
    /// so does the approval of an application for it. The application's own token is never asked, nor the one it renews it
    /// with, and an application approved for another resource needs no confirmation.
    /// </summary>
    [TestMethod]
    public async Task DevMcpTakesARecentConfirmation()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => Register(configuration)).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        await using var globalAdminGrant = (await DevMcpTestUtils.SignInAsGlobalAdmin(client, cancellationToken)).Grant;
        var sessionToken = await DevMcpTestUtils.AccessToken(client);

        // ---- Confirmed just now, by the second factor the session signed in with ----
        await AssertLetsIn(server, sessionToken, "a session confirmed just now");

        var (verifier, challenge) = NewPkcePair();
        var devMcpRequest = Request(server, challenge);

        Assert.IsTrue((await Review(server, devMcpRequest, sessionToken)).ElevatedAccessRequired, "The consent page isn't told to ask for the confirmation.");

        using var approved = await Answer(server, nameof(IOAuthController.Approve), devMcpRequest, sessionToken);
        Assert.AreEqual(HttpStatusCode.OK, approved.StatusCode);

        var connected = await ExchangeCode(server, (await approved.Content.ReadFromJsonAsync(JsonOptions(server).GetTypeInfo<OAuthApprovalDto>(), cancellationToken))!.RedirectUrl!, verifier, cancellationToken);
        var connectedToken = connected.GetProperty("access_token").GetString()!;

        await AssertLetsIn(server, connectedToken, "a connected application's token");

        TimeProviderExtensions.Instance = new FakeTimeProvider(DateTimeOffset.UtcNow.AddMinutes(31));
        try
        {
            // ---- Its 30 minutes are over ----
            Assert.AreEqual(HttpStatusCode.Forbidden, await DevMcpTestUtils.ProbeInitialize(server, "dev-mcp", sessionToken, cancellationToken));

            using (var refused = await Answer(server, nameof(IOAuthController.Approve), devMcpRequest, sessionToken))
            {
                Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode, "An application is approved for /dev-mcp without a recent confirmation.");
            }

            // The page still shows what is asked for, and collects the confirmation on Authorize.
            Assert.IsTrue((await Review(server, devMcpRequest, sessionToken)).ElevatedAccessRequired);

            using (var denied = await Answer(server, nameof(IOAuthController.Deny), devMcpRequest, sessionToken))
            {
                Assert.AreEqual(HttpStatusCode.OK, denied.StatusCode, "Turning an application down needs a confirmation.");
            }

            // ---- The connected application is asked for nothing, now or when it renews its token ----
            await AssertLetsIn(server, connectedToken, "a connected application's token, after the approving session's 30 minutes");

            var (refreshStatus, refreshBody) = await Refresh(server, connected.GetProperty("refresh_token").GetString()!, cancellationToken);
            Assert.AreEqual(HttpStatusCode.OK, refreshStatus, refreshBody);
            await AssertLetsIn(server, JsonDocument.Parse(refreshBody).RootElement.GetProperty("access_token").GetString()!, "a connected application's renewed token");

            // ---- Another resource ----
            var bitFabricRequest = Request(server, NewPkcePair().Challenge, OAuthScopes.BitFabric, "/bitfabric");

            Assert.IsFalse((await Review(server, bitFabricRequest, sessionToken)).ElevatedAccessRequired);

            using var approvedForAnother = await Answer(server, nameof(IOAuthController.Approve), bitFabricRequest, sessionToken);
            Assert.AreEqual(HttpStatusCode.OK, approvedForAnother.StatusCode);
        }
        finally
        {
            TimeProviderExtensions.Instance = TimeProvider.System;
        }
    }

    private async Task AssertLetsIn(AppTestServer server, string accessToken, string who)
    {
        await using var mcp = await DevMcpTestUtils.Connect(server, accessToken, "dev-mcp", TestContext.CancellationToken);

        Assert.IsNotEmpty(await mcp.ListToolsAsync(cancellationToken: TestContext.CancellationToken), $"/dev-mcp lists no tool for {who}.");
    }

    private async Task<OAuthConsentDto> Review(AppTestServer server, OAuthAuthorizeRequestDto request, string accessToken)
    {
        using var response = await Answer(server, nameof(IOAuthController.Review), request, accessToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.CancellationToken));

        return (await response.Content.ReadFromJsonAsync(JsonOptions(server).GetTypeInfo<OAuthConsentDto>(), TestContext.CancellationToken))!;
    }

    /// <summary>What the consent page sends, with the token it sends it with.</summary>
    private async Task<HttpResponseMessage> Answer(AppTestServer server, string action, OAuthAuthorizeRequestDto request, string accessToken)
    {
        using var httpClient = server.CreateRawHttpClient();
        using var message = new HttpRequestMessage(HttpMethod.Post, $"api/v1/OAuth/{action}") { Content = JsonContent.Create(request, JsonOptions(server).GetTypeInfo<OAuthAuthorizeRequestDto>()) };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return await httpClient.SendAsync(message, TestContext.CancellationToken);
    }

    private static JsonSerializerOptions JsonOptions(AppTestServer server) => server.WebApp.Services.GetRequiredService<JsonSerializerOptions>();
}
