//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The app refreshes its token in the background, and the user acts meanwhile: switches tenant, signs out, types a
/// step-up code, signs in as someone else, switches account. Whatever lands first, the user's action isn't dropped, the
/// app doesn't hang, she isn't signed back in, and no request goes out as the wrong account.
/// <para>
/// The client's api controller wraps the real one, so a step can hold a refresh open, or answer it, while the user acts.
/// </para>
/// </summary>
[TestClass]
public class ConcurrentTokenRefreshTests
{
    private const string Pin = "12ab34cd";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ConcurrentTokenRefresh()
    {
        var cancellationToken = TestContext.CancellationToken;
        var timeout = TimeSpan.FromSeconds(30);

        // How the client's Refresh is answered in the step at hand; null sends it to the server.
        Func<IIdentityController, RefreshTokenRequestDto, Task<TokenResponseDto>>? answerRefresh = null;

        await using var server = new AppTestServer();
        await server.Build(configureTestWebAppServices: services =>
        {
            var original = services.Single(service => service.ServiceType == typeof(IIdentityController));
            services.Remove(original);
            services.AddTransient(sp =>
            {
                var real = (IIdentityController)ActivatorUtilities.CreateInstance(sp, original.ImplementationType!);
                var identityController = A.Fake<IIdentityController>(options => options.Wrapping(real));

                A.CallTo(() => identityController.Refresh(A<RefreshTokenRequestDto>._, A<CancellationToken>._))
                    .ReturnsLazily((RefreshTokenRequestDto request, CancellationToken token) => answerRefresh is { } answer ? answer(real, request) : real.Refresh(request, token));

                return identityController;
            });

            services.AddScoped<IStorageService, StorageThatCanFail>();
        }).Start(cancellationToken);

        //#if (multitenant == true)
        // A tenant switch while a plain refresh is on its way still reaches the server with its tenant, rather than being
        // answered by that refresh and told it worked.
        await using (var client = await ClientWithARefreshToken(server))
        {
            List<RefreshTokenRequestDto> requests = [];
            var releaseTheFirst = new TaskCompletionSource();
            answerRefresh = async (_, request) =>
            {
                requests.Add(request);
                if (requests.Count is 1)
                {
                    await releaseTheFirst.Task;
                }

                return new TokenResponseDto();
            };

            var tenantId = Guid.NewGuid();
            var plainRefresh = client.AuthManager.RefreshToken(requestedBy: nameof(ConcurrentTokenRefresh));
            var tenantSwitch = client.AuthManager.SwitchTenant(tenantId, cancellationToken);

            releaseTheFirst.SetResult();
            await Task.WhenAll(plainRefresh, tenantSwitch).WaitAsync(timeout, cancellationToken);

            Assert.HasCount(2, requests, "The tenant switch never reached the server.");
            Assert.AreEqual(tenantId, requests[1].RequestedTenantId);
        }
        //#endif

        // A refresh that fails inside, here on reading its token from storage, still answers everyone waiting on it, so
        // no request hangs until the app is reloaded, and the next refresh isn't blocked by it.
        answerRefresh = null;
        await using (var client = await ClientWithARefreshToken(server))
        {
            ((StorageThatCanFail)client.Services.GetRequiredService<IStorageService>()).CantReadTheRefreshToken = true;

            var results = await Task.WhenAll(client.AuthManager.RefreshToken(requestedBy: "first"), client.AuthManager.RefreshToken(requestedBy: "second")).WaitAsync(timeout, cancellationToken);
            Assert.IsNull(results[0]);
            Assert.IsNull(results[1]);
            Assert.IsNull(await client.AuthManager.RefreshToken(requestedBy: "after").WaitAsync(timeout, cancellationToken));
        }

        // A refresh the server did, whose answer got lost on the network, is sent once more while the server still takes its token.
        answerRefresh = null;
        await using (var client = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

            answerRefresh = async (real, request) =>
            {
                answerRefresh = null;
                await real.Refresh(request, cancellationToken);
                throw new TransientException("The answer got lost.");
            };

            Assert.IsNotNull(await client.AuthManager.RefreshToken(requestedBy: nameof(ConcurrentTokenRefresh)).WaitAsync(timeout, cancellationToken), "The refresh wasn't sent again.");
        }

        // A request whose token can't be renewed for now fails like any other without a connection. Sent without a token, it
        // would tell someone signed in to sign in.
        answerRefresh = (_, _) => throw new TransientException("The server can't be reached.");
        await using (var context = server.CreateBunitContext()) // Only an app that runs in a browser renews its token.
        {
            var storage = context.Services.GetRequiredService<IStorageService>();
            await storage.SetItem("refresh_token", "her-refresh-token");
            await storage.SetItem("access_token", FakeAccessToken(Guid.NewGuid(), "a token that ran out"));

            await Assert.ThrowsExactlyAsync<TransientException>(() => context.Services.GetRequiredService<IUserController>().GetCurrentUser(cancellationToken));
            Assert.IsNotNull(await storage.GetItem("refresh_token"));
        }

        // A refresh answered after she signed out doesn't sign her back in.
        await using (var client = await ClientWithARefreshToken(server))
        {
            var (started, release) = HoldRefresh(_ => new TokenResponseDto { AccessToken = "the-refreshed-access-token", RefreshToken = "the-refreshed-refresh-token" }, ref answerRefresh);
            var storage = client.Services.GetRequiredService<IStorageService>();

            var refresh = client.AuthManager.RefreshToken(requestedBy: nameof(ConcurrentTokenRefresh));
            await started.WaitAsync(timeout, cancellationToken);

            await storage.RemoveItem("refresh_token");
            await storage.RemoveItem("access_token");
            release();

            Assert.IsNull(await refresh.WaitAsync(timeout, cancellationToken));
            Assert.IsNull(await storage.GetItem("refresh_token"), "A refresh answered after the sign-out signed her back in.");
            Assert.IsNull(await storage.GetItem("access_token"));
        }

        // The step-up code she just typed isn't lost because another tab refreshed the same session meanwhile.
        await using (var client = await ClientWithARefreshToken(server))
        {
            var sessionId = Guid.NewGuid();
            var elevatedAccessToken = FakeAccessToken(sessionId, "this-tab");
            var (started, release) = HoldRefresh(_ => new TokenResponseDto { AccessToken = elevatedAccessToken, RefreshToken = "this-tabs-refresh-token" }, ref answerRefresh);
            var storage = client.Services.GetRequiredService<IStorageService>();
            await storage.SetItem("access_token", FakeAccessToken(sessionId, "before"));

            var elevation = client.AuthManager.RefreshToken(requestedBy: nameof(ConcurrentTokenRefresh), elevatedAccessToken: "a-step-up-code");
            await started.WaitAsync(timeout, cancellationToken);

            await storage.SetItem("refresh_token", "the-other-tabs-refresh-token");
            await storage.SetItem("access_token", FakeAccessToken(sessionId, "other-tab"));
            release();

            Assert.AreEqual(elevatedAccessToken, await elevation.WaitAsync(timeout, cancellationToken));
            Assert.AreEqual("this-tabs-refresh-token", await storage.GetItem("refresh_token"));
        }

        // After she signs in as someone else, a refresh answered for the previous session acts as nobody.
        await using (var client = await ClientWithARefreshToken(server))
        {
            var sessionId = Guid.NewGuid();
            var (started, release) = HoldRefresh(_ => new TokenResponseDto { AccessToken = FakeAccessToken(sessionId, "this-tab"), RefreshToken = "this-tabs-refresh-token" }, ref answerRefresh);
            var storage = client.Services.GetRequiredService<IStorageService>();
            await storage.SetItem("access_token", FakeAccessToken(sessionId, "before"));

            var refresh = client.AuthManager.RefreshToken(requestedBy: nameof(ConcurrentTokenRefresh));
            await started.WaitAsync(timeout, cancellationToken);

            var theOtherSessionsAccessToken = FakeAccessToken(Guid.NewGuid(), "other-tab");
            await storage.SetItem("refresh_token", "the-other-sessions-refresh-token");
            await storage.SetItem("access_token", theOtherSessionsAccessToken);
            release();

            Assert.IsNull(await refresh.WaitAsync(timeout, cancellationToken), "A request went out with another session's token.");
            Assert.AreEqual("the-other-sessions-refresh-token", await storage.GetItem("refresh_token"));
            Assert.AreEqual(theOtherSessionsAccessToken, await storage.GetItem("access_token"));
        }

        // A refresh answered after she switched to another account on the device isn't used by the account now active, and
        // isn't dropped either: the server already replaced that account's refresh token, so dropping the answer would
        // sign that account out. The same with a PIN on the account.
        foreach (var withPin in (bool[])[false, true])
        {
            answerRefresh = null;
            await using var client = server.CreateAppClient();

            var (_, firstUserId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
            var (_, secondUserId) = await TestAccountUtils.CreateAndAddAccount(client, cancellationToken);

            if (withPin)
            {
                await client.AuthManager.SetPin(Pin);
            }

            TokenResponseDto? heldAnswer = null;
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource();
            answerRefresh = async (real, request) =>
            {
                answerRefresh = null;
                started.SetResult();
                await release.Task;
                return heldAnswer = await real.Refresh(request, cancellationToken);
            };

            var refresh = client.AuthManager.RefreshToken(requestedBy: nameof(ConcurrentTokenRefresh));
            await started.Task.WaitAsync(timeout, cancellationToken);

            Assert.IsTrue(await client.AuthManager.SwitchAccount(firstUserId));
            release.SetResult();

            Assert.IsNull(await refresh.WaitAsync(timeout, cancellationToken));
            Assert.AreEqual(firstUserId, (await client.AuthManager.GetAuthenticationStateAsync()).User.GetUserId());

            Assert.IsTrue(await client.AuthManager.SwitchAccount(secondUserId, withPin ? Pin : null));
            Assert.AreEqual(heldAnswer!.RefreshToken, await client.Services.GetRequiredService<IStorageService>().GetItem("refresh_token"),
                $"With a PIN: {withPin}. The answer the server gave that account was dropped.");
        }
    }

    /// <summary>A client whose storage holds a refresh token, without which it never asks for a refresh.</summary>
    private static async Task<AppClient> ClientWithARefreshToken(AppTestServer server)
    {
        var client = server.CreateAppClient();

        await client.Services.GetRequiredService<IStorageService>().SetItem("refresh_token", "a-refresh-token");

        return client;
    }

    /// <summary>
    /// Answers the next refresh with <paramref name="answer"/> once released; the returned task completes when it starts.
    /// </summary>
    private static (Task Started, Action Release) HoldRefresh(Func<RefreshTokenRequestDto, TokenResponseDto> answer,
        ref Func<IIdentityController, RefreshTokenRequestDto, Task<TokenResponseDto>>? answerRefresh)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource();

        answerRefresh = async (_, request) =>
        {
            started.SetResult();
            await release.Task;
            return answer(request);
        };

        return (started.Task, release.SetResult);
    }

    /// <summary>An access token of <paramref name="sessionId"/>'s, which the client reads but never sends anywhere real.</summary>
    private static string FakeAccessToken(Guid sessionId, string issuedTo)
    {
        static string Encode(string json) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        return $$"""{{Encode("{}")}}.{{Encode($$"""{"{{AppClaimTypes.SESSION_ID}}":"{{sessionId}}","issued-to":"{{issuedTo}}"}""")}}.signature""";
    }

    /// <summary>
    /// The client's storage in memory, which can fail to read the refresh token, as the web client's JavaScript interop
    /// does while the circuit is torn down or a call times out.
    /// </summary>
    private sealed class StorageThatCanFail : IStorageService
    {
        private readonly TestStorageService inner = new();

        public bool CantReadTheRefreshToken { get; set; }

        public ValueTask<string?> GetItem(string key)
        {
            if (CantReadTheRefreshToken && key is "refresh_token")
                throw new InvalidOperationException("JavaScript interop calls cannot be issued at this time.");

            return inner.GetItem(key);
        }

        public ValueTask<bool> IsPersistent(string key) => inner.IsPersistent(key);
        public ValueTask RemoveItem(string key) => inner.RemoveItem(key);
        public ValueTask SetItem(string key, string? value, bool persistent = true) => inner.SetItem(key, value, persistent);
        public ValueTask Clear() => inner.Clear();
    }
}
