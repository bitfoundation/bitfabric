//+:cnd:noEmit
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace Boilerplate.Client.Core.Infrastructure.Services;

/// <summary>
/// The app's SignalR connection. In the browser SignalR's assemblies are lazy loaded, so the connection is built the first time it starts.
/// </summary>
public partial class AppHubConnection : IAsyncDisposable
{
    // The BlazorWebAssemblyLazyLoad items of Client.Web. SignalR.Client.Core is not one: the router reads every type of this project at startup, IRetryPolicy included.
    private static readonly string[] assemblies =
    [
        "Microsoft.AspNetCore.SignalR.Client.wasm",
        "Microsoft.AspNetCore.SignalR.Common.wasm",
        "Microsoft.AspNetCore.SignalR.Protocols.Json.wasm",
        "Microsoft.AspNetCore.Http.Connections.Client.wasm",
        "Microsoft.AspNetCore.Http.Connections.Common.wasm",
        "Microsoft.AspNetCore.Connections.Abstractions.wasm",
        "Microsoft.Extensions.Features.wasm",
        "System.Net.WebSockets.Client.wasm",
        "System.Net.WebSockets.wasm",
        "System.Net.ServerSentEvents.wasm"
    ];

    [AutoInject] private IServiceProvider serviceProvider = default!;
    [AutoInject] private LazyAssemblyLoader lazyAssemblyLoader = default!;

    private Connection? connection;
    private Task? starting;
    private bool reopening;
    private bool mayBePolling;
    private readonly Task startupDelay = Task.Delay(TimeSpan.FromSeconds(5));
    private readonly List<Handler> handlers = [];

    public event Func<Exception?, Task>? Closed;
    public event Func<Exception?, Task>? Reconnecting;
    public event Func<string?, Task>? Reconnected;

    public bool IsConnected => connection?.IsConnected is true;

    public string? ConnectionId => connection?.ConnectionId;

    public bool IsHubException(Exception exception) => connection?.IsHubException(exception) is true;

    // Never connects sooner than 5 seconds after the app started, so SignalR stays out of the app's startup.
    // False when the connection was already up, or being opened by another call or by a reconnect, which it waits for, so it may carry an older access token.
    public async Task<bool> StartAsync(CancellationToken cancellationToken = default)
    {
        await startupDelay.WaitAsync(cancellationToken);

        if (starting is { IsCompleted: false } || connection?.IsDisconnected is false)
        {
            await Connect().WaitAsync(cancellationToken);
            await connection!.WaitWhileOpening(cancellationToken);
            return false;
        }

        await Connect().WaitAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Tells the hub who uses the app now, after a sign-in, a sign-out or a switch of tenant. A connection over long polling
    /// is opened again instead: each of its requests names its user, and the server refuses another one's.
    /// </summary>
    public async Task ChangeAuthenticationState(string? accessToken, CancellationToken cancellationToken = default)
    {
        await GetStartedConnection(cancellationToken);

        if (mayBePolling is false)
        {
            await InvokeAsync(SharedAppMessages.ChangeAuthenticationState, accessToken, cancellationToken);
            return;
        }

        reopening = true;

        try
        {
            await connection!.StopAsync(cancellationToken);
            await Connect().WaitAsync(cancellationToken);
        }
        finally
        {
            reopening = false;
        }
    }

    public async Task InvokeAsync(string methodName, CancellationToken cancellationToken = default)
    {
        await (await GetStartedConnection(cancellationToken)).InvokeAsync<object?>(methodName, [], cancellationToken);
    }

    public async Task InvokeAsync(string methodName, object? arg1, CancellationToken cancellationToken = default)
    {
        await (await GetStartedConnection(cancellationToken)).InvokeAsync<object?>(methodName, [arg1], cancellationToken);
    }

    public async Task<TResult> InvokeAsync<TResult>(string methodName, CancellationToken cancellationToken = default)
    {
        return await (await GetStartedConnection(cancellationToken)).InvokeAsync<TResult>(methodName, [], cancellationToken);
    }

    public async Task<TResult> InvokeAsync<TResult>(string methodName, object? arg1, CancellationToken cancellationToken = default)
    {
        return await (await GetStartedConnection(cancellationToken)).InvokeAsync<TResult>(methodName, [arg1], cancellationToken);
    }

    public async IAsyncEnumerable<TResult> StreamAsync<TResult>(string methodName, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var item in (await GetStartedConnection(cancellationToken)).StreamAsync<TResult>(methodName, [], cancellationToken))
        {
            yield return item;
        }
    }

    public async IAsyncEnumerable<TResult> StreamAsync<TResult>(string methodName, object? arg1, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var item in (await GetStartedConnection(cancellationToken)).StreamAsync<TResult>(methodName, [arg1], cancellationToken))
        {
            yield return item;
        }
    }

    public async IAsyncEnumerable<TResult> StreamAsync<TResult>(string methodName, object? arg1, object? arg2, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var item in (await GetStartedConnection(cancellationToken)).StreamAsync<TResult>(methodName, [arg1, arg2], cancellationToken))
        {
            yield return item;
        }
    }

    /// <summary>
    /// The connection itself, for a library that takes a HubConnection of its own: the AI chat's transport streams over it
    /// (See AppAiChat). Started if it can be; one that can't start yet is handed over all the same, since that transport
    /// starts it, or waits for it to reconnect, as each answer is asked for. Typed object, as every SignalR type stays in
    /// <see cref="Connection"/>.
    /// </summary>
    internal async Task<object> GetHubConnection(CancellationToken cancellationToken = default)
    {
        try
        {
            await GetStartedConnection(cancellationToken);
        }
        catch (Exception) when (connection is not null && cancellationToken.IsCancellationRequested is false)
        {
            // Built, but not connected: offline, or the server is restarting.
        }

        return connection!.HubConnection;
    }

    public IDisposable On<T1>(string methodName, Func<T1, Task> handler) => Add(methodName, c => c.On(methodName, handler));

    public IDisposable On<TResult>(string methodName, Func<Task<TResult>> handler) => Add(methodName, c => c.On(methodName, handler));

    public IDisposable On<T1, TResult>(string methodName, Func<T1, Task<TResult>> handler) => Add(methodName, c => c.On(methodName, handler));

    public IDisposable On<T1, T2, TResult>(string methodName, Func<T1, T2, Task<TResult>> handler) => Add(methodName, c => c.On(methodName, handler));

    public void Remove(string methodName)
    {
        handlers.RemoveAll(h => h.MethodName == methodName);
        connection?.Remove(methodName);
    }

    public async ValueTask DisposeAsync()
    {
        if (connection is not null)
        {
            await connection.DisposeAsync();
        }
    }

    private Task Connect() => starting is { IsCompleted: false } ? starting : starting = Start();

    private async Task Start()
    {
        if (connection is null)
        {
            if (AppPlatform.IsBrowser && AppPlatform.IsAot is false)
            {
                await lazyAssemblyLoader.LoadAssembliesAsync(assemblies);
            }

            connection = Connection.Create(this);
        }

        // HubConnection starts only a disconnected connection: a start or a reconnect under way is left to finish.
        if (connection.IsDisconnected)
        {
            await connection.StartAsync(CancellationToken.None);
        }
    }

    private async Task<Connection> GetStartedConnection(CancellationToken cancellationToken)
    {
        // A call that needs the connection starts it at once, without StartAsync's 5 seconds.
        if (connection is null || starting is { IsCompleted: false })
        {
            await Connect().WaitAsync(cancellationToken);
        }

        return connection!;
    }

    private IDisposable Add(string methodName, Func<Connection, IDisposable> register)
    {
        var handler = new Handler(this, methodName, register);
        handlers.Add(handler);

        if (connection is not null)
        {
            handler.Register(connection);
        }

        return handler;
    }

    // A handler added before the connection is built gets registered on it once it is.
    private sealed class Handler(AppHubConnection owner, string methodName, Func<Connection, IDisposable> register) : IDisposable
    {
        private IDisposable? registration;

        public string MethodName => methodName;

        public void Register(Connection connection) => registration = register(connection);

        public void Dispose()
        {
            owner.handlers.Remove(this);
            registration?.Dispose();
        }
    }

    // Every SignalR type stays in here: one in a field or a signature of AppHubConnection would be loaded before the lazy assemblies are.
    // So would one in a field of this class, except for those of SignalR.Client.Core, such as HubConnection.
    private sealed class Connection(HubConnection hubConnection, Action<bool> setLongPolling)
    {
        public static Connection Create(AppHubConnection owner)
        {
            var sp = owner.serviceProvider;
            var authManager = sp.GetRequiredService<AuthManager>();
            // On Server.Web, the one Program.Services.cs builds for each visitor: it calls the api at ServerSideHttpClientBaseAddress
            // and tells it who the visitor is.
            var httpClient = sp.GetRequiredService<HttpClient>();

            // The X-Origin is already has been set while Client.Web, Client.Maui, Client.Windows, Client.Linux and Server.Web
            var xOrigin = httpClient.DefaultRequestHeaders.Single(h => h.Key is "X-Origin").Value.Single();

            Action<bool> setLongPolling = default!;

            var hubConnection = new HubConnectionBuilder()
                .WithStatefulReconnect()
                .AddJsonProtocol(options =>
                {
                    foreach (var chain in sp.GetRequiredService<JsonSerializerOptions>().TypeInfoResolverChain)
                    {
                        options.PayloadSerializerOptions.TypeInfoResolverChain.Add(chain);
                    }
                })
                .WithAutomaticReconnect(new TransportRetryPolicy(sp.GetRequiredService<IRetryPolicy>(), longPolling => setLongPolling(longPolling)))
                //#if (framework == 'net11.0')
                .WithAuthenticationRefresh(options =>
                {
                    options.EnableAutoRefresh = true;
                    options.RefreshBeforeExpiration = TimeSpan.FromMinutes(1);
                })
                //#endif
                .WithUrl(new Uri(httpClient.BaseAddress!, "app-hub?origin=" + Uri.EscapeDataString(xOrigin)), options =>
                {
                    //#if (redis == true)
                    // A WebSocket goes first, with no negotiate request, so several servers behind the Redis backplane need no sticky
                    // sessions. The attempt after a failed one negotiates, which lets SignalR fall back to long polling: some networks
                    // let no WebSocket through. Long polling costs a request per message, so a WebSocket the servers or the CDN turn
                    // off is worth turning on, and with several servers it does need sticky sessions.
                    //#else
                    // A WebSocket goes first. The attempt after a failed one lets SignalR fall back to long polling: some networks let
                    // no WebSocket through. Long polling costs a request per message, so a WebSocket the servers or the CDN turn off
                    // is worth turning on.
                    //#endif
                    setLongPolling = longPolling =>
                    {
                        owner.mayBePolling = longPolling;
                        //#if (redis == true)
                        options.SkipNegotiation = longPolling is false;
                        //#else
                        options.SkipNegotiation = false; // Required for Azure SignalR.
                        //#endif
                        options.Transports = longPolling ? HttpTransportType.WebSockets | HttpTransportType.LongPolling : HttpTransportType.WebSockets;
                    };
                    setLongPolling(false);
                    options.HttpMessageHandlerFactory = httpClientHandler => sp.GetRequiredService<HttpMessageHandlersChainFactory>().Invoke(httpClientHandler);
                    // The WebSocket's upgrade doesn't go through those handlers: it carries the headers the HttpClient adds to every
                    // call here, which a browser can't set on a WebSocket.
                    if (AppPlatform.IsBrowser is false)
                    {
                        foreach (var header in httpClient.DefaultRequestHeaders.NonValidated)
                        {
                            options.Headers[header.Key] = header.Value.ToString();
                        }
                    }
                    options.AccessTokenProvider = async () =>
                    {
                        return await authManager.GetFreshAccessToken(requestedBy: nameof(HubConnection),
                            //#if (framework == 'net11.0')
                            // The refresh a minute before the token expires has to bring a renewed one, or the server closes the connection.
                            // The other minute is for a device whose clock is behind.
                            minimumLifetime: TimeSpan.FromMinutes(2),
                            //#endif
                            ignoreTransientException: true); // ignoreTransientException: If the client is disconnected and the access token is expired, this code will execute repeatedly every few seconds, causing an annoying error message to be displayed to the user.
                    };
                })
                .Build();

            hubConnection.Closed += exception => owner.reopening ? Task.CompletedTask : owner.Closed?.Invoke(exception) ?? Task.CompletedTask;
            hubConnection.Reconnecting += exception => owner.Reconnecting?.Invoke(exception) ?? Task.CompletedTask;
            hubConnection.Reconnected += connectionId => owner.Reconnected?.Invoke(connectionId) ?? Task.CompletedTask;

            var connection = new Connection(hubConnection, setLongPolling);

            foreach (var handler in owner.handlers)
            {
                handler.Register(connection);
            }

            return connection;
        }

        public HubConnection HubConnection => hubConnection;

        public bool IsConnected => hubConnection.State is HubConnectionState.Connected;

        public bool IsDisconnected => hubConnection.State is HubConnectionState.Disconnected;

        public string? ConnectionId => IsConnected ? hubConnection.ConnectionId : null;

        // HubException is in a lazy assembly. Mono never retries a reference it failed to resolve, and inlining this before the load would resolve it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool IsHubException(Exception exception) => exception is HubException;

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            setLongPolling(false);

            try
            {
                await hubConnection.StartAsync(cancellationToken);
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested is false)
            {
                setLongPolling(true);

                await hubConnection.StartAsync(cancellationToken);
            }
        }

        public Task StopAsync(CancellationToken cancellationToken) => hubConnection.StopAsync(cancellationToken);

        // A start the AI chat's transport runs raises no event when it succeeds, so the state is polled.
        public async Task WaitWhileOpening(CancellationToken cancellationToken)
        {
            while (hubConnection.State is HubConnectionState.Connecting or HubConnectionState.Reconnecting)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
            }
        }

        public Task<TResult> InvokeAsync<TResult>(string methodName, object?[] args, CancellationToken cancellationToken) => hubConnection.InvokeCoreAsync<TResult>(methodName, args, cancellationToken);

        public IAsyncEnumerable<TResult> StreamAsync<TResult>(string methodName, object?[] args, CancellationToken cancellationToken) => hubConnection.StreamAsyncCore<TResult>(methodName, args, cancellationToken);

        public IDisposable On<T1>(string methodName, Func<T1, Task> handler) => hubConnection.On(methodName, handler);

        public IDisposable On<TResult>(string methodName, Func<Task<TResult>> handler) => hubConnection.On(methodName, handler);

        public IDisposable On<T1, TResult>(string methodName, Func<T1, Task<TResult>> handler) => hubConnection.On(methodName, handler);

        public IDisposable On<T1, T2, TResult>(string methodName, Func<T1, T2, Task<TResult>> handler) => hubConnection.On(methodName, handler);

        public void Remove(string methodName) => hubConnection.Remove(methodName);

        public ValueTask DisposeAsync() => hubConnection.DisposeAsync();
    }

    // The attempts of a reconnect take turns, as those of a start do (See Connection.StartAsync).
    private sealed class TransportRetryPolicy(IRetryPolicy retryPolicy, Action<bool> setLongPolling) : IRetryPolicy
    {
        public TimeSpan? NextRetryDelay(RetryContext retryContext)
        {
            setLongPolling(retryContext.PreviousRetryCount % 2 is 1);

            return retryPolicy.NextRetryDelay(retryContext);
        }
    }
}
