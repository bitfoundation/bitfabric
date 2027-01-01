//+:cnd:noEmit
using System.Linq.Expressions;
using System.Collections.Concurrent;
using Bunit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Boilerplate.Client.Core.Components;

namespace Boilerplate.Tests.Features.SignalR;

[TestClass]
public class AppHubConnectionTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A sign-in while the connection is reconnecting asks it to start (See AppClientCoordinator), and HubConnection starts
    /// only a disconnected one: the start waits for the reconnect instead, and says it didn't open the connection, so the
    /// caller tells the hub about the sign-in over it.
    /// </summary>
    [TestMethod]
    public async Task AStartWhileReconnecting_Should_WaitForTheReconnect()
    {
        var cancellationToken = TestContext.CancellationToken;
        var outage = new HubOutage();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.AddSingleton<IStartupFilter>(outage)).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var hubConnection = client.Services.GetRequiredService<AppHubConnection>();

        Assert.IsTrue(await hubConnection.StartAsync(cancellationToken), "The first start didn't open the connection.");

        var reconnecting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        hubConnection.Reconnecting += _ =>
        {
            reconnecting.TrySetResult();
            return Task.CompletedTask;
        };

        outage.Begin();
        await reconnecting.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);

        var start = hubConnection.StartAsync(cancellationToken);
        outage.End();

        Assert.IsFalse(await start.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken), "The start took the reconnect for a connection it opened.");
        Assert.IsTrue(hubConnection.IsConnected, "The start returned before the reconnect.");
    }

    //#if (framework == 'net11.0')
    /// <summary>
    /// The server closes the connection as its access token expires, so the refresh the app makes a minute before that has
    /// to bring a renewed token: with the current one sent again, an open tab lost its connection, and the AI chat its
    /// answer, every time the token expired.
    /// </summary>
    [TestMethod]
    public async Task ARefreshOfTheConnection_Should_SendARenewedToken()
    {
        var cancellationToken = TestContext.CancellationToken;
        var requests = new HubRequests();

        await using var server = new AppTestServer();
        await server.Build(
            configureTestServices: services => services.AddSingleton<IStartupFilter>(requests),
            // The connection refreshes a token this short halfway: 40 seconds in.
            configureTestConfiguration: configuration => configuration["Identity:BearerTokenExpiration"] = TimeSpan.FromSeconds(80).ToString()).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        Assert.IsTrue(await client.Services.GetRequiredService<AppHubConnection>().StartAsync(cancellationToken), "The connection didn't open.");

        var refreshToken = await requests.Refresh.WaitAsync(TimeSpan.FromSeconds(60), cancellationToken);

        Assert.IsGreaterThan(ExpirationOf(requests.ConnectionToken), ExpirationOf(refreshToken), "The refresh sent the token the connection already had.");
    }

    private static long ExpirationOf(string? accessToken)
    {
        return long.Parse(IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).FindFirst("exp")!.Value, CultureInfo.InvariantCulture);
    }
    //#endif

    /// <summary>
    /// Some networks let no WebSocket through. The connection opens over long polling there, comes back over it after an
    /// outage, and follows a sign-in and a sign-out.
    /// </summary>
    [TestMethod]
    public async Task WhereNoWebSocketGetsThrough_Should_ConnectOverLongPolling()
    {
        var cancellationToken = TestContext.CancellationToken;
        var network = new HubOutage { RefusesWebSockets = true };

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.AddSingleton<IStartupFilter>(network)).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var hubConnection = client.Services.GetRequiredService<AppHubConnection>();

        Assert.IsTrue(await hubConnection.StartAsync(cancellationToken), "The connection didn't open.");
        await AssertUser(null);

        await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var accessToken = await client.Services.GetRequiredService<IAuthTokenProvider>().GetAccessToken();
        var sessionId = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetSessionId();

        await ChangeUser(accessToken);
        await AssertUser(sessionId);

        var reconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        hubConnection.Reconnected += _ =>
        {
            reconnected.TrySetResult();
            return Task.CompletedTask;
        };

        network.Begin();
        await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        network.End();
        await reconnected.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        await AssertUser(sessionId);

        await client.AuthManager.SignOut(cancellationToken);
        await ChangeUser(null);
        await AssertUser(null);

        // What AppClientCoordinator does. The server refuses the poll of another user, and the connection opens again as that user.
        async Task ChangeUser(string? token)
        {
            try
            {
                await hubConnection.InvokeAsync(SharedAppMessages.ChangeAuthenticationState, token, cancellationToken);
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested is false) { }
        }

        // Three answers in a row, as the first one ends the poll it waits on, and the next poll names the user again.
        async Task AssertUser(Guid? userSessionId)
        {
            var expected = userSessionId is null ? "IsAuthenticated: false" : $"UserSessionId: {userSessionId}";
            var report = "";

            for (var (answers, start) = (0, Stopwatch.GetTimestamp()); answers < 3;)
            {
                Assert.IsLessThan(30, Stopwatch.GetElapsedTime(start).TotalSeconds, $"Expected {expected}, but got: {report}");

                try
                {
                    report = string.Join(Environment.NewLine, await hubConnection.InvokeAsync<string[]>(SharedAppMessages.GetDiagnosticReport, cancellationToken));
                    answers = report.Contains(expected, StringComparison.Ordinal) ? answers + 1 : 0;
                }
                catch (Exception exp) when (cancellationToken.IsCancellationRequested is false)
                {
                    report = exp.Message;
                    answers = 0;
                    await Task.Delay(200, cancellationToken);
                }
            }
        }
    }

    /// <summary>The browser sends the cookie for a WebSocket a page of another sub-domain opens too, so without the token the connection is nobody's.</summary>
    [TestMethod]
    public async Task TheCookieAlone_Should_OpenNobodysConnection()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var accessToken = await client.Services.GetRequiredService<IAuthTokenProvider>().GetAccessToken();

        await using var hubConnection = new HubConnectionBuilder()
            .WithUrl(new Uri(server.ApiAppAddress, "app-hub"), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.Headers["Cookie"] = $"access_token={accessToken}";
            })
            .Build();
        await hubConnection.StartAsync(cancellationToken);

        var report = string.Join(Environment.NewLine, await hubConnection.InvokeAsync<string[]>(SharedAppMessages.GetDiagnosticReport, cancellationToken));

        Assert.Contains("IsAuthenticated: false", report, "The hub signed the connection in by its cookie.");
    }

    /// <summary>
    /// The app starts the connection a few seconds in. When that try meets an outage, the connection is started again as soon
    /// as the app reaches its server, and by itself while the user does nothing that calls it.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AFirstStartThatFails_Should_BeTriedAgainOnceTheAppIsBackOnline(bool callsTheServer)
    {
        var cancellationToken = TestContext.CancellationToken;
        var outage = new HubOutage();
        outage.Begin();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.AddSingleton<IStartupFilter>(outage)).Start(cancellationToken);

        await using var ctx = server.CreateBunitContext();
        ctx.JSInterop.Setup<Bit.Butil.UserAgentProperties>().SetResult(new()); // The app doesn't start without it.
        var hubConnection = ctx.Services.GetRequiredService<AppHubConnection>();

        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ctx.Services.GetRequiredService<PubSubService>().Subscribe(ClientAppMessages.IS_ONLINE_CHANGED, async isOnline =>
        {
            if (isOnline is false)
            {
                failed.TrySetResult();
            }
        });

        ctx.Render<AppClientCoordinator>(parameters => parameters.AddCascadingValue(Task.FromResult(new AuthenticationState(IAuthTokenProvider.Anonymous()))));

        await failed.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        outage.End();

        if (callsTheServer)
        {
            await ctx.Services.GetRequiredService<SavedAppSettingsService>().Refresh(cancellationToken); // Any call to the server
        }

        for (var start = Stopwatch.GetTimestamp(); hubConnection.IsConnected is false;)
        {
            Assert.IsLessThan(30, Stopwatch.GetElapsedTime(start).TotalSeconds, "The app is online, and its connection wasn't started again.");
            await Task.Delay(100, cancellationToken);
        }
    }

    /// <summary>
    /// A hub method of one argument gets the call's token as its token: bound to the two-argument overload, the token went
    /// to the hub as a second argument, and the call failed there.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void AOneArgumentCall_Should_KeepTheTokenOutOfTheArguments()
    {
        Expression<Func<AppHubConnection, Task<string>>> invoke = c => c.InvokeAsync<string>("Method", "argument", CancellationToken.None);
        Expression<Func<AppHubConnection, IAsyncEnumerable<string>>> stream = c => c.StreamAsync<string>("Method", "argument", CancellationToken.None);

        foreach (LambdaExpression call in new LambdaExpression[] { invoke, stream })
        {
            var method = ((MethodCallExpression)call.Body).Method;

            Assert.AreEqual(typeof(CancellationToken), method.GetParameters()[2].ParameterType, $"{method.Name} sends the token to the hub as an argument.");
        }
    }

    //#if (framework == 'net11.0')
    /// <summary>The access tokens the hub gets: the one the connection opens with, and the one its first refresh brings.</summary>
    private sealed class HubRequests : IStartupFilter
    {
        private readonly TaskCompletionSource<string?> refresh = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string? ConnectionToken { get; private set; }

        public Task<string?> Refresh => refresh.Task;

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                if (context.Request.Path.StartsWithSegments("/app-hub", out var rest))
                {
                    var token = context.Request.Headers.Authorization.ToString() is { Length: > 0 } header ? header["Bearer ".Length..] : context.Request.Query["access_token"].ToString();

                    if (rest.StartsWithSegments("/refresh"))
                    {
                        refresh.TrySetResult(token);
                    }
                    else
                    {
                        ConnectionToken ??= token;
                    }
                }

                await nextMiddleware();
            });

            next(app);
        };
    }
    //#endif

    /// <summary>
    /// The hub out of reach: its open connections drop, and new ones are refused until it ends. Or only its WebSockets are.
    /// </summary>
    private sealed class HubOutage : IStartupFilter
    {
        private readonly ConcurrentDictionary<HttpContext, byte> open = [];
        private volatile bool down;

        public bool RefusesWebSockets { get; init; }

        public void Begin()
        {
            down = true;

            foreach (var context in open.Keys)
            {
                context.Abort();
            }
        }

        public void End() => down = false;

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                if (context.Request.Path.StartsWithSegments("/app-hub") is false)
                {
                    await nextMiddleware();
                    return;
                }

                if (RefusesWebSockets && context.Request.Headers.Upgrade == "websocket")
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }

                if (down)
                {
                    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                    return;
                }

                open.TryAdd(context, 0);

                try
                {
                    await nextMiddleware();
                }
                finally
                {
                    open.TryRemove(context, out _);
                }
            });

            next(app);
        };
    }
}
