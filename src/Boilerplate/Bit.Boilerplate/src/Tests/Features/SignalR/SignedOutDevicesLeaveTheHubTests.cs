using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.Http.Connections;
using Boilerplate.Shared.Infrastructure.Services;

namespace Boilerplate.Tests.Features.SignalR;

[TestClass]
public class SignedOutDevicesLeaveTheHubTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A signed-out device's access token is still a valid jwt for minutes, so the hub itself turns it away: it neither
    /// connects with it, nor switches an open connection to it. A connection belongs to the last session that claimed it
    /// only, or the previous user's codes and messages reach whoever uses it now. And signing one device out signs out that
    /// device, and no other.
    /// </summary>
    [TestMethod]
    public async Task SignedOutDevicesLeaveTheHub()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        // ---- A connection belongs only to the last session that claimed it ----
        await using (var firstClient = server.CreateAppClient())
        await using (var secondClient = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(firstClient, cancellationToken);
            await TestAccountUtils.CreateAndSignIn(secondClient, cancellationToken);

            var firstAccessToken = await AccessToken(firstClient);
            var secondAccessToken = await AccessToken(secondClient);
            var firstSessionId = IAuthTokenProvider.ParseAccessToken(firstAccessToken, validateExpiry: false).GetSessionId();
            var secondSessionId = IAuthTokenProvider.ParseAccessToken(secondAccessToken, validateExpiry: false).GetSessionId();

            await using var hubConnection = CreateHubConnection(server, firstAccessToken);

            await hubConnection.StartAsync(cancellationToken);
            await hubConnection.InvokeAsync(SharedAppMessages.ChangeAuthenticationState, firstAccessToken, cancellationToken);

            Assert.AreEqual(hubConnection.ConnectionId, await ConnectionIdOf(server, firstSessionId));

            await hubConnection.InvokeAsync(SharedAppMessages.ChangeAuthenticationState, secondAccessToken, cancellationToken);

            Assert.IsNull(await ConnectionIdOf(server, firstSessionId),
                "The first user's codes and session messages would reach whoever uses the connection now.");
            Assert.AreEqual(hubConnection.ConnectionId, await ConnectionIdOf(server, secondSessionId));
        }

        // ---- A revocation signs out the session it names, and no other ----
        await using (var client = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

            var storageService = client.Services.GetRequiredService<IStorageService>();
            var pubSubService = client.Services.GetRequiredService<PubSubService>();
            var sessionId = IAuthTokenProvider.ParseAccessToken(await AccessToken(client), validateExpiry: false).GetSessionId();

            pubSubService.Publish(SharedAppMessages.SESSION_REVOKED, JsonSerializer.SerializeToElement(Guid.NewGuid()));

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);

            Assert.IsNotNull(await storageService.GetItem("refresh_token"), "Another session's revocation signed this one out.");

            pubSubService.Publish(SharedAppMessages.SESSION_REVOKED, JsonSerializer.SerializeToElement(sessionId));

            await WaitUntilSignedOut(storageService, cancellationToken);
        }

        // ---- The device of a session that ended says so ----
        await using (var client = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

            var sessionId = IAuthTokenProvider.ParseAccessToken(await AccessToken(client), validateExpiry: false).GetSessionId();

            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.Where(session => session.Id == sessionId).ExecuteDeleteAsync(cancellationToken);
            }

            Assert.AreEqual(AppStrings.SessionNoLongerValidMessage, await MessageOnceRevoked(client, sessionId, cancellationToken));
            await WaitUntilSignedOut(client.Services.GetRequiredService<IStorageService>(), cancellationToken); // The message comes first.
        }

        // ---- A signed-out device's token connects to the hub no more, nor does an open connection switch to it ----
        await using var signedOutClient = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(signedOutClient, cancellationToken);
        var signedOutToken = await AccessToken(signedOutClient);

        await using (var liveConnection = CreateHubConnection(server, signedOutToken))
        {
            await liveConnection.StartAsync(cancellationToken);
            await liveConnection.InvokeAsync(SharedAppMessages.ChangeAuthenticationState, signedOutToken, cancellationToken);
        }

        await signedOutClient.AuthManager.SignOut(cancellationToken);

        await using (var revokedConnection = CreateHubConnection(server, signedOutToken))
        {
            var closedWith = await StartAndWaitForClose(revokedConnection);

            Assert.IsNotNull(closedWith, "The hub let in a signed-out session's token.");
            Assert.EndsWith(nameof(AppStrings.UnauthorizedException), closedWith.Message, $"Closed with: {closedWith}");
        }

        await using var anonymousConnection = CreateHubConnection(server, accessToken: null);

        var closed = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        anonymousConnection.Closed += exception =>
        {
            closed.TrySetResult(exception);
            return Task.CompletedTask;
        };

        await anonymousConnection.StartAsync(cancellationToken);

        await Assert.ThrowsAsync<Exception>(() => anonymousConnection.InvokeAsync(SharedAppMessages.ChangeAuthenticationState, signedOutToken, cancellationToken));

        await closed.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);

        Assert.AreEqual(HubConnectionState.Disconnected, anonymousConnection.State, "An open connection switched to a signed-out session's token.");
    }

    private static async Task WaitUntilSignedOut(IStorageService storageService, CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(15);

        while (await storageService.GetItem("refresh_token") is not null)
        {
            Assert.IsLessThan(deadline, DateTimeOffset.UtcNow, "The revocation of this very session didn't sign it out.");

            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
        }
    }

    /// <summary>What the app on <paramref name="client"/> shows once it hears that its session ended.</summary>
    internal static async Task<string> MessageOnceRevoked(AppClient client, Guid sessionId, CancellationToken cancellationToken)
    {
        var pubSubService = client.Services.GetRequiredService<PubSubService>();
        var shown = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        Func<object?, Task> onSnack = payload =>
        {
            shown.TrySetResult((((string Title, string Body, Bit.BlazorUI.BitColor Color))payload!).Body);
            return Task.CompletedTask;
        };
        var unsubscribe = pubSubService.Subscribe(ClientAppMessages.SHOW_SNACK, onSnack);

        try
        {
            pubSubService.Publish(SharedAppMessages.SESSION_REVOKED, JsonSerializer.SerializeToElement(sessionId));

            return await shown.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
        }
        finally
        {
            unsubscribe();
            GC.KeepAlive(onSnack);
        }
    }

    /// <summary>
    /// She has the app open in two tabs, and both sign out the moment another device revokes their session: the older tab
    /// would otherwise keep showing her account until its next refresh. A tab that moved on to another account stays in it.
    /// </summary>
    [TestMethod]
    public async Task ARevocation_Should_ReachEveryTabOfItsSession()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var device = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(device, cancellationToken);
        await TestAccountUtils.SetPassword(server, userId, cancellationToken);
        var accessToken = await AccessToken(device);
        var sessionId = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetSessionId();

        await using var someoneElse = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(someoneElse, cancellationToken);

        await using var olderTab = await OpenTab(server, accessToken);
        await using var newerTab = await OpenTab(server, accessToken);
        await using var movedOnTab = await OpenTab(server, accessToken);
        await movedOnTab.InvokeAsync(SharedAppMessages.ChangeAuthenticationState, await AccessToken(someoneElse), cancellationToken);

        var (olderIsTold, newerIsTold, movedOnIsTold) = (WhenRevoked(olderTab), WhenRevoked(newerTab), WhenRevoked(movedOnTab));

        await using var otherDevice = server.CreateAppClient();
        await otherDevice.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken);
        await TestAccountUtils.Elevate(otherDevice, email, cancellationToken);
        await otherDevice.GetController<IUserController>().RevokeSession(sessionId, cancellationToken);

        var told = Task.WhenAll(olderIsTold, newerIsTold);
        await Task.WhenAny(told, Task.Delay(TimeSpan.FromSeconds(10), cancellationToken));

        Assert.AreEqual((true, true), (olderIsTold.IsCompletedSuccessfully, newerIsTold.IsCompletedSuccessfully), "(older tab, newer tab) is told its session was revoked.");
        Assert.AreEqual(sessionId, await olderIsTold);
        Assert.IsFalse(movedOnIsTold.IsCompleted, "The tab that moved on to another account is told as well.");
    }

    private async Task<HubConnection> OpenTab(AppTestServer server, string accessToken)
    {
        var tab = CreateHubConnection(server, accessToken);

        await tab.StartAsync(TestContext.CancellationToken);
        await tab.InvokeAsync(SharedAppMessages.ChangeAuthenticationState, accessToken, TestContext.CancellationToken);

        return tab;
    }

    /// <summary>The session named by the first <see cref="SharedAppMessages.SESSION_REVOKED"/> that reaches the connection.</summary>
    private static Task<Guid> WhenRevoked(HubConnection hubConnection)
    {
        var revoked = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);

        hubConnection.On<string, JsonElement?>(SharedAppMessages.PUBLISH_MESSAGE, (message, payload) =>
        {
            if (message is SharedAppMessages.SESSION_REVOKED)
            {
                revoked.TrySetResult(payload!.Value.GetGuid());
            }
        });

        return revoked.Task;
    }

    private static async Task<string> AccessToken(AppClient client)
    {
        var accessToken = await client.Services.GetRequiredService<IAuthTokenProvider>().GetAccessToken();

        Assert.IsFalse(string.IsNullOrWhiteSpace(accessToken), "The client has to be signed in.");

        return accessToken!;
    }

    internal static HubConnection CreateHubConnection(AppTestServer server, string? accessToken) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(server.ApiAppAddress, "app-hub"), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.AccessTokenProvider = () => Task.FromResult(accessToken);
            })
            .Build();

    private async Task<Exception?> StartAndWaitForClose(HubConnection hubConnection)
    {
        var closed = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        hubConnection.Closed += exception =>
        {
            closed.TrySetResult(exception);
            return Task.CompletedTask;
        };

        try
        {
            await hubConnection.StartAsync(TestContext.CancellationToken);
        }
        catch (Exception exception)
        {
            closed.TrySetResult(exception);
        }

        var completed = await Task.WhenAny(closed.Task, Task.Delay(TimeSpan.FromSeconds(30), TestContext.CancellationToken));

        return completed == closed.Task ? await closed.Task : null;
    }

    private async Task<string?> ConnectionIdOf(AppTestServer server, Guid sessionId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions
            .Where(session => session.Id == sessionId)
            .Select(session => session.SignalRConnectionId)
            .SingleAsync(TestContext.CancellationToken);
    }
}
