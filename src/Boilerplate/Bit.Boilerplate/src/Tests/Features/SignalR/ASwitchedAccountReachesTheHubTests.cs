using System.Buffers.Text;
using System.Text.Json.Nodes;
using Bunit;
using Boilerplate.Client.Core.Components;
using Boilerplate.Shared.Features.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Boilerplate.Tests.Features.SignalR;

/// <summary>
/// Until the hub knows the account the app runs as, no message and no sign-out from another device reaches it. An account
/// switched to after a while brings an access token that has expired, and its renewal can take longer than the app's rebuild.
/// </summary>
[TestClass]
public class ASwitchedAccountReachesTheHubTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ASwitchToAnAccountWhoseTokenRanOut_Should_ReachTheHub()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.AddSingleton<IStartupFilter, SlowRenewals>()).Start(TestContext.CancellationToken);

        await using var ctx = server.CreateBunitContext();
        ctx.JSInterop.Setup<Bit.Butil.UserAgentProperties>().SetResult(new()); // The app doesn't start without it.
        var authManager = ctx.Services.GetRequiredService<AuthManager>();

        var keptUserId = await SignIn(server, authManager);
        await authManager.RefreshToken(requestedBy: "an account in use for a while"); // The next renewal then changes no claim but the expiry.
        await LetTheTokenRunOut(ctx.Services.GetRequiredService<IStorageService>());
        var activeUserId = await SignIn(server, authManager);

        var app = ctx.Render<Routes>();
        await WaitForTheHub(server, activeUserId);

        await app.InvokeAsync(() => authManager.SwitchAccount(keptUserId));

        await WaitForTheHub(server, keptUserId);
    }

    private async Task<Guid> SignIn(AppTestServer server, AuthManager authManager)
    {
        await using var otherDevice = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(otherDevice, TestContext.CancellationToken);
        await TestAccountUtils.SetPassword(server, userId, TestContext.CancellationToken);

        await authManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password, RememberMe = true }, TestContext.CancellationToken);

        return userId;
    }

    /// <summary>Its signature no longer fits, as only the client reads it.</summary>
    private static async Task LetTheTokenRunOut(IStorageService storage)
    {
        var parts = (await storage.GetItem("access_token"))!.Split('.');
        var claims = JsonNode.Parse(Base64Url.DecodeFromChars(parts[1]))!.AsObject();
        claims["exp"] = DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeSeconds();
        parts[1] = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(claims));

        await storage.SetItem("access_token", string.Join('.', parts), await storage.IsPersistent("access_token"));
    }

    private async Task WaitForTheHub(AppTestServer server, Guid userId)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();

            if (await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.IgnoreQueryFilters()
                .AnyAsync(session => session.UserId == userId && session.SignalRConnectionId != null, TestContext.CancellationToken)) return;

            Assert.IsLessThan(deadline, DateTimeOffset.UtcNow, "The hub doesn't know the account the app runs as.");
            await Task.Delay(200, TestContext.CancellationToken);
        }
    }

    private sealed class SlowRenewals : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                if (context.Request.Path.Value!.EndsWith(nameof(IIdentityController.Refresh), StringComparison.Ordinal))
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), context.RequestAborted);
                }

                await nextMiddleware();
            });

            next(app);
        };
    }
}
