using System.Linq.Expressions;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Boilerplate.Tests.Features.SignalR;

[TestClass]
public class AppHubConnectionTests
{
    public TestContext TestContext { get; set; } = default!;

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

    /// <summary>
    /// The hub out of reach: its open connections drop, and new ones are refused until it ends.
    /// </summary>
    private sealed class HubOutage : IStartupFilter
    {
        private readonly ConcurrentDictionary<HttpContext, byte> open = [];
        private volatile bool down;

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
