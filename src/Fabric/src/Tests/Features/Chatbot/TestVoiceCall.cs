using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Bit.Fabric.Server.Api.Features.Chatbot.VoiceCall;
using Bit.Fabric.Shared.Features.Chatbot;
using Bit.Fabric.Shared.Infrastructure.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace Bit.Fabric.Tests.Features.Chatbot;

/// <summary>
/// A voice call as far as the server is concerned. The audio goes between the browser and the provider and never touches
/// the server; what does - the call's opening, the conversation it carries on, the tools the model calls and the
/// hang-up - goes through <see cref="TestRealtimeCallClient"/>, which stands in for the provider, and only the provider.
/// </summary>
public static class TestVoiceCall
{
    public const string OfferSdp = "v=0\r\no=- offer";

    /// <summary>Server.Api's services build VoiceCallRunner, so the provider is replaced there.</summary>
    public static void ReplaceTheProvider(IServiceCollection services, TestRealtimeCallClient realtime)
    {
        services.AddSingleton<OpenAIRealtimeCallClient>(realtime);
        services.AddSingleton<VoiceCallRunner>();
    }

    /// <summary>What the panel sends to start a call, through the app's own HttpClient: an error answer is the exception the app gets.</summary>
    public static async Task<StartVoiceCallResponseDto> Start(AppClient client, CancellationToken cancellationToken, List<AiChatMessage>? history = null, string? signalRConnectionId = null)
    {
        var jsonOptions = client.Services.GetRequiredService<JsonSerializerOptions>();

        using var response = await client.HttpClient.PostAsJsonAsync("api/v1/Chatbot/StartVoiceCall",
                                                                     new StartVoiceCallRequestDto { Sdp = OfferSdp, TimeZoneId = "UTC", ChatMessagesHistory = history ?? [], SignalRConnectionId = signalRConnectionId },
                                                                     jsonOptions.GetTypeInfo<StartVoiceCallRequestDto>(),
                                                                     cancellationToken);

        return (await response.Content.ReadFromJsonAsync(jsonOptions.GetTypeInfo<StartVoiceCallResponseDto>(), cancellationToken))!;
    }

    /// <summary>The signed-in user's tab, answering a theme change as the app does.</summary>
    public static async Task<HubConnection> ConnectTab(AppClient client, CancellationToken cancellationToken)
    {
        var accessToken = await client.Services.GetRequiredService<IAuthTokenProvider>().GetAccessToken();

        var tab = new HubConnectionBuilder()
            .WithUrl(new Uri(client.Server.ApiAppAddress, "app-hub"), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.AccessTokenProvider = () => Task.FromResult<string?>(accessToken);
            })
            .Build();

        tab.On<string, bool>(SharedAppMessages.CHANGE_THEME, _ => true);

        await tab.StartAsync(cancellationToken);

        // Dispatched only once OnConnectedAsync has stored this connection id on the session.
        await tab.InvokeAsync(SharedAppMessages.ChangeAuthenticationState, accessToken, cancellationToken);

        return tab;
    }

    /// <summary>A visitor's tab, which has no session to name its connection, answering a theme change as the site's does.</summary>
    public static async Task<HubConnection> ConnectVisitorTab(AppClient client, CancellationToken cancellationToken)
    {
        var tab = new HubConnectionBuilder()
            .WithUrl(new Uri(client.Server.ApiAppAddress, "app-hub"), options =>
            {
                options.SkipNegotiation = true; // As the apps connect.
                options.Transports = HttpTransportType.WebSockets;
            })
            .Build();

        tab.On<string, bool>(SharedAppMessages.CHANGE_THEME, _ => true);

        await tab.StartAsync(cancellationToken);

        return tab;
    }

    /// <summary>The provider's report that a response is done, with what the model said and the tools it called in it.</summary>
    public static JsonObject ResponseDone(params JsonObject[] output) => new()
    {
        ["type"] = "response.done",
        ["response"] = new JsonObject
        {
            ["output"] = new JsonArray([.. output])
        }
    };

    public static JsonObject FunctionCall(string callId, string name, string arguments) => new()
    {
        ["type"] = "function_call",
        ["call_id"] = callId,
        ["name"] = name,
        ["arguments"] = arguments
    };
}

/// <summary>The provider's side of a call: each call the server opens, what it was opened with, and its event channel.</summary>
public sealed class TestRealtimeCallClient() : OpenAIRealtimeCallClient(Microsoft.Extensions.Options.Options.Create(new Server.Api.ServerApiSettings()), null!)
{
    public const string AnswerSdp = "v=0\r\no=- answer";

    private int callCount;
    private readonly ConcurrentQueue<TestRealtimeCall> calls = [];

    /// <summary>Every call the server opened, oldest first.</summary>
    public IReadOnlyCollection<TestRealtimeCall> Calls => calls;

    public override Task<RealtimeCall> CreateCall(string offerSdp, JsonObject session, string safetyIdentifier, CancellationToken cancellationToken)
    {
        var call = new TestRealtimeCall($"rtc_test_{Interlocked.Increment(ref callCount)}", offerSdp, session);
        calls.Enqueue(call);

        return Task.FromResult(new RealtimeCall(AnswerSdp, call.CallId));
    }

    public override Task<IRealtimeSideband> ConnectSideband(string callId, CancellationToken cancellationToken) => Task.FromResult<IRealtimeSideband>(Call(callId).Sideband);

    public override Task HangUp(string callId, CancellationToken cancellationToken)
    {
        Call(callId).HungUp.TrySetResult();
        return Task.CompletedTask;
    }

    private TestRealtimeCall Call(string callId) => calls.Single(call => call.CallId == callId);
}

public sealed class TestRealtimeCall(string callId, string offerSdp, JsonObject session)
{
    public string CallId => callId;

    public string OfferSdp => offerSdp;

    /// <summary>What the server opened the call with: its instructions and tools.</summary>
    public JsonObject Session => session;

    public TestSideband Sideband { get; } = new();

    /// <summary>Done once the server hung the call up, which is when the provider stops billing it.</summary>
    public TaskCompletionSource HungUp { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}

/// <summary>The call's event channel: what the provider tells the server, and what the server sends into the call.</summary>
public sealed class TestSideband : IRealtimeSideband
{
    private readonly Channel<JsonObject> serverEvents = Channel.CreateUnbounded<JsonObject>();
    private readonly Channel<JsonObject> clientEvents = Channel.CreateUnbounded<JsonObject>();

    public ValueTask Receive(JsonObject serverEvent) => serverEvents.Writer.WriteAsync(serverEvent);

    /// <summary>The provider ends the call.</summary>
    public void End() => serverEvents.Writer.TryComplete();

    public Task Send(JsonObject clientEvent, CancellationToken cancellationToken) => clientEvents.Writer.WriteAsync(clientEvent, cancellationToken).AsTask();

    public async IAsyncEnumerable<JsonObject> ReadEvents([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var serverEvent in serverEvents.Reader.ReadAllAsync(cancellationToken))
        {
            yield return serverEvent;
        }
    }

    /// <summary>Everything sent so far and not yet read.</summary>
    public List<JsonObject> Sent()
    {
        List<JsonObject> sent = [];

        while (clientEvents.Reader.TryRead(out var clientEvent))
        {
            sent.Add(clientEvent);
        }

        return sent;
    }

    /// <summary>
    /// The next thing the server sends. A minute at most, so an unanswered tool fails rather than hangs: each round of
    /// calls reads the session's connection from the database first, which has taken over 10 seconds on a loaded runner.
    /// </summary>
    public async Task<JsonObject> NextSent(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(1));

        return await clientEvents.Reader.ReadAsync(timeout.Token);
    }

    /// <summary>The next tool result the server sends into the call, skipping the responses it starts in between.</summary>
    public async Task<JsonObject> NextToolResult(CancellationToken cancellationToken)
    {
        while (true)
        {
            var sent = await NextSent(cancellationToken);

            if ((string?)sent["item"]?["type"] is "function_call_output")
                return sent;
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
