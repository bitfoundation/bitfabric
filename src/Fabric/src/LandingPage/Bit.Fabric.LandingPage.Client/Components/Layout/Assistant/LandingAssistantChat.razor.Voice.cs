// [mirror] the AI chat's voice call - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/Layout/AiChat/AppAiChat.razor.Voice.cs
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.SignalR.Client;

namespace Bit.Fabric.LandingPage.Client.Components.Layout.Assistant;

// Voice call: audio goes to the provider over WebRTC, while the key, prompt and tools stay on the api (See the api's
// ChatbotController.StartVoiceCall). Both sides' words land in the conversation as they're spoken, and what the tools show
// lands there too, over this chat's own SignalR connection, which the call names. Messages typed during the call go into it.
public partial class LandingAssistantChat
{
    /// <summary>The app's SharedAppMessages.SHOW_AI_CHAT_EVENTS.</summary>
    private const string ShowAiChatEvents = "SHOW_AI_CHAT_EVENTS";

    /// <summary>The app's SharedAppMessages.GetConnectionId.</summary>
    private const string GetConnectionId = "GetConnectionId";

    /// <summary>The app's AiChatProtocol.MaxHistory.</summary>
    private const int MaxHistory = 40;

    [AutoInject] private WebRtc webRtc = default!;
    [AutoInject] private MediaDevices mediaDevices = default!;

    private bool isVoiceCallSupported;
    private bool isVoiceCallConnecting;
    private bool isInVoiceCall;
    private ElementReference voiceCallAudioRef;
    private MediaStreamHandle? voiceCallMicrophone;
    private PeerConnectionHandle? voiceCallConnection;
    private RtcDataChannelHandle? voiceCallEvents;

    /// <summary>The call's own: dialing, then its countdown.</summary>
    private CancellationTokenSource? voiceCallCts;

    /// <summary>Completes when the model's current response is done; null while it isn't responding.</summary>
    private TaskCompletionSource? voiceCallResponse;

    /// <summary>The model's audio is still playing, which can outlast its response.</summary>
    private bool isVoiceCallSpeaking;

    private bool isVoiceCallUserSpeaking;
    private TimeSpan voiceCallTime;

    /// <summary>Transcript messages, keyed by the provider's item id (user) or response id (assistant).</summary>
    private readonly Dictionary<string, BitAiMessage> voiceCallMessages = [];

    /// <summary>How much of its max duration the call has used.</summary>
    private double speechPercent;
    private TimeSpan speechTimeLeft;

    /// <summary>Primary, then warning for the last 30% and error for the last 10%.</summary>
    private BitColor SpeechTimerColor => speechPercent >= 90 ? BitColor.Error : speechPercent >= 70 ? BitColor.Warning : BitColor.Primary;

    private async Task InitializeVoiceCall()
    {
        // Both are asked about because they are separate globals that go missing separately: only navigator.mediaDevices
        // needs a secure context.
        isVoiceCallSupported = await webRtc.IsSupported() && await mediaDevices.IsSupported();
    }

    private async Task ToggleVoiceCall()
    {
        if (isInVoiceCall || isVoiceCallConnecting)
        {
            await EndVoiceCall();
            return;
        }

        isVoiceCallConnecting = true;
        StateHasChanged();

        // Hanging up cancels it, dialing included; made before the microphone prompt, which waits on the visitor.
        var callCts = voiceCallCts = CancellationTokenSource.CreateLinkedTokenSource(CurrentCancellationToken);

        // A hang-up during an await below can't let go of what that await brings, such as the live microphone; this does.
        async Task<bool> HungUp()
        {
            if (callCts.IsCancellationRequested is false) return false;

            await EndVoiceCall();
            return true;
        }

        try
        {
            var microphone = voiceCallMicrophone = await mediaDevices.GetUserMedia(audio: true, video: false);

            if (await HungUp()) return;

            if (microphone is null)
            {
                await ShowError(Localizer[nameof(LandingStrings.AiChatPanelMicrophoneBlocked)]);
                await EndVoiceCall();
                return;
            }

            // Only now, so a refused microphone costs neither. Talking and being read to at once would put the reading into the call
            session?.Stop();

            if (chat?.ReadAloud is { } readAloud)
            {
                await readAloud.StopAsync();
            }

            PeerConnectionHandle? connection = null;
            connection = voiceCallConnection = await webRtc.CreatePeerConnection(
                onConnectionState: state => _ = InvokeAsync(() => HandleVoiceCallState(connection, state)))
                ?? throw new InvalidOperationException("The browser could not create the call's connection.");

            if (await HungUp()) return;

            // Tracks and channel before the offer, which describes them.
            await connection.AddTracksFrom(microphone);
            voiceCallEvents = await connection.CreateDataChannel("oai-events");

            if (await HungUp()) return;

            // The provider hanging up closes the channel at once; the connection only reports it much later, if ever.
            voiceCallEvents!.Listen(onMessage: message => _ = InvokeAsync(() => HandleVoiceCallEvent(message)),
                                    onClose: () => _ = InvokeAsync(() => VoiceCallEnded(connection)));

            await connection.AttachRemoteMedia(voiceCallAudioRef);

            var offer = await connection.CreateOffer();

            if (offer?.Sdp is null)
                throw new InvalidOperationException($"The browser could not describe the call: {offer?.Error ?? "Unknown error"}");

            await connection.SetLocalDescription(offer);

            if (await HungUp()) return;

            StartVoiceCallResponseDto? answer;

            try
            {
                using var response = await SendToApi(new(HttpMethod.Post, "api/v1/Chatbot/StartVoiceCall")
                {
                    Content = JsonContent.Create(new StartVoiceCallRequestDto
                    {
                        Sdp = offer.Sdp,
                        CultureId = CurrentCulture.LCID,
                        TimeZoneId = visitor.TimeZone,
                        DeviceInfo = visitor.Device,
                        ChatMessagesHistory = VoiceCallHistory(),
                        SignalRConnectionId = hubConnection is { State: HubConnectionState.Connected } ? await hubConnection.InvokeAsync<string>(GetConnectionId, callCts.Token) : null,
                        OnSite = true
                    }, LandingApiJsonContext.Default.StartVoiceCallRequestDto)
                }, callCts.Token);

                answer = await response.Content.ReadFromJsonAsync(LandingApiJsonContext.Default.StartVoiceCallResponseDto, callCts.Token);
            }
            catch (LandingApiException exp)
            {
                // The api's own words where it gave them: the calls turned off, or too many of them
                await ShowError(exp.Title ?? Localizer[nameof(LandingStrings.AiChatPanelVoiceCallAssistantFailed)]);
                await EndVoiceCall();
                return;
            }

            // Hung up while the server was answering.
            if (ReferenceEquals(voiceCallConnection, connection) is false) return;

            await connection.SetRemoteDescription(new RtcSessionDescription("answer", answer!.Sdp, null));

            if (await HungUp()) return;

            isInVoiceCall = true;
            RaiseStatusChanged();

            _ = CountDownVoiceCall(answer.MaxDuration, connection, callCts.Token);
        }
        catch when (callCts.IsCancellationRequested)
        {
            // Hung up while dialing
            await EndVoiceCall();
        }
        catch
        {
            await ShowError(Localizer[nameof(LandingStrings.AiChatPanelVoiceCallAssistantFailed)]);
            await EndVoiceCall();
            throw;
        }
        finally
        {
            isVoiceCallConnecting = false;
            StateHasChanged();
        }
    }

    /// <summary>
    /// The conversation so far, for the call to carry on from: what the assistant wrote, as the server signed it, and
    /// everything else as it reads. The server trusts no more of it than it trusts of the text chat's.
    /// </summary>
    private List<AiChatMessage> VoiceCallHistory()
    {
        return [.. session!.Conversation.Messages
            .Where(message => message.Status is not (BitAiMessageStatus.Cancelled or BitAiMessageStatus.Failed) && (message.Role.IsUser || message.Role.IsAssistant))
            .TakeLast(MaxHistory)
            .Select(message => message.Role.IsAssistant && ExtraValue(message, ReplayKey) is { } replay
                ? new AiChatMessage { Role = AiChatMessageRole.Assistant, Content = replay, Signature = ExtraValue(message, ReplaySignatureKey) }
                : message.Role.IsAssistant && ExtraValue(message, AnswerKey) is { } answer
                    ? new AiChatMessage { Role = AiChatMessageRole.Assistant, Content = answer, Signature = ExtraValue(message, SignatureKey) }
                    : new AiChatMessage { Role = message.Role.IsUser ? AiChatMessageRole.User : AiChatMessageRole.Assistant, Content = message.GetText() })
            .Where(message => string.IsNullOrWhiteSpace(message.Content) is false)];
    }

    private async Task HandleVoiceCallState(PeerConnectionHandle? connection, string state)
    {
        if (state is not ("failed" or "closed")) return;

        await VoiceCallEnded(connection);
    }

    /// <summary>The server hangs up on time; this ends the call here too, should the browser not notice.</summary>
    private async Task CountDownVoiceCall(TimeSpan maxDuration, PeerConnectionHandle connection, CancellationToken cancellationToken)
    {
        var startedAt = TimeProvider.System.GetUtcNow();
        speechTimeLeft = maxDuration;
        speechPercent = 0;

        try
        {
            using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(500));

            do
            {
                var elapsed = TimeProvider.System.GetUtcNow() - startedAt;

                if (elapsed >= maxDuration)
                {
                    await InvokeAsync(() => VoiceCallEnded(connection));
                    return;
                }

                await InvokeAsync(() =>
                {
                    // Already reset by whoever cancelled.
                    if (cancellationToken.IsCancellationRequested) return;

                    voiceCallTime = elapsed;
                    speechTimeLeft = maxDuration - elapsed;
                    speechPercent = elapsed / maxDuration * 100;
                    RaiseStatusChanged();
                    StateHasChanged();
                });
            }
            while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Ended by the provider, the network or the time limit, rather than by the visitor.</summary>
    private async Task VoiceCallEnded(PeerConnectionHandle? connection)
    {
        // Hanging up ends it too, and closes a call that a newer one has replaced.
        if (isInVoiceCall is false || ReferenceEquals(voiceCallConnection, connection) is false) return;

        await EndVoiceCall();

        if (SnackBar is not null)
        {
            await SnackBar.Info(Localizer[nameof(LandingStrings.AiChatPanelVoiceCallEnded)]);
        }

        StateHasChanged();
    }

    /// <summary>Writes both sides' words into the conversation as they're spoken; the tools run on the server.</summary>
    private async Task HandleVoiceCallEvent(ButilMessage message)
    {
        if (message.IsBinary || message.Json is null) return;

        // A text frame arrives as a json string wrapping the provider's json event.
        var eventJson = message.Json.StartsWith('"')
            ? JsonSerializer.Deserialize(message.Json, LandingApiJsonContext.Default.String)
            : message.Json;

        if (string.IsNullOrWhiteSpace(eventJson)) return;

        using var document = JsonDocument.Parse(eventJson);
        var root = document.RootElement;

        switch (ReadString(root, "type"))
        {
            case "response.created":
                voiceCallResponse ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
                break;

            case "response.done":
                voiceCallResponse?.TrySetResult();
                voiceCallResponse = null;
                await WarnOfFailedVoiceCallResponse(root);
                break;

            case "output_audio_buffer.started":
                isVoiceCallSpeaking = true;
                RaiseStatusChanged();
                break;

            case "output_audio_buffer.stopped" or "output_audio_buffer.cleared":
                isVoiceCallSpeaking = false;
                RaiseStatusChanged();
                break;

            case "input_audio_buffer.speech_started":
                isVoiceCallUserSpeaking = true;
                RaiseStatusChanged();
                break;

            case "input_audio_buffer.speech_stopped":
                isVoiceCallUserSpeaking = false;
                RaiseStatusChanged();
                break;

            case "conversation.item.input_audio_transcription.delta" when ReadString(root, "item_id") is { } itemId:
                Speak(VoiceCallMessage(itemId, BitAiRole.User), ReadString(root, "delta"));
                break;

            case "conversation.item.input_audio_transcription.completed" when ReadString(root, "item_id") is { } itemId:
                CompleteVoiceCallMessage(VoiceCallMessage(itemId, BitAiRole.User), ReadString(root, "transcript"));
                break;

            case "response.output_audio_transcript.delta" when ReadString(root, "response_id") is { } responseId:
                Speak(VoiceCallMessage(responseId, BitAiRole.Assistant), ReadString(root, "delta"));
                break;

            case "response.output_audio_transcript.done" when ReadString(root, "response_id") is { } responseId:
                CompleteVoiceCallMessage(VoiceCallMessage(responseId, BitAiRole.Assistant), ReadString(root, "transcript"));
                break;

            case "error":
                logger.LogWarning("The voice call reported {VoiceCallError}.",
                                  root.TryGetProperty("error", out var error) ? ReadString(error, "message") : null);
                break;
        }
    }

    /// <summary>
    /// A message typed during a call goes into the call and cuts the model short, as speaking over it would. Images don't
    /// go into a call. False when it could not be sent, so the composer gives it back.
    /// </summary>
    private async Task<bool> SendVoiceCallMessage(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return true;

        if (voiceCallEvents is { } interrupted)
        {
            if (voiceCallResponse is not null)
            {
                await interrupted.SendText("""{"type":"response.cancel"}""");
            }

            if (voiceCallResponse is not null || isVoiceCallSpeaking)
            {
                await interrupted.SendText("""{"type":"output_audio_buffer.clear"}""");
            }
        }

        // The provider refuses a new response while another is active.
        if (voiceCallResponse is { } responding)
        {
            await responding.Task;
        }

        var content = JsonSerializer.Serialize(text, LandingApiJsonContext.Default.String);

        // voiceCallEvents is null once hung up while waiting.
        var sent = voiceCallEvents is { } events
            && await events.SendText($$$"""{"type":"conversation.item.create","item":{"type":"message","role":"user","content":[{"type":"input_text","text":{{{content}}}}]}}""")
            && await events.SendText("""{"type":"response.create"}""");

        if (sent is false)
        {
            await ShowError(Localizer[nameof(LandingStrings.AiChatPanelVoiceCallMessageNotSent)]);
            return false;
        }

        session!.Conversation.AddMessage(BitAiRole.User, text);

        return true;
    }

    /// <summary>The message a speaker's words of one turn go into, added the first time they're heard.</summary>
    private BitAiMessage VoiceCallMessage(string key, BitAiRole role)
    {
        if (voiceCallMessages.TryGetValue(key, out var message)) return message;

        message = new BitAiMessage(role) { CreatedAt = TimeProvider.System.GetUtcNow() };
        message.SetStatus(BitAiMessageStatus.Streaming);

        voiceCallMessages[key] = message;
        session!.Conversation.AddMessage(message);

        return message;
    }

    private void Speak(BitAiMessage message, string? delta)
    {
        if (string.IsNullOrEmpty(delta)) return;

        session!.Processor.Apply(new BitAiTextDeltaEvent(delta) { MessageId = message.MessageId });
    }

    /// <summary>
    /// Settles what was said with the provider's final transcript. Unsigned, so a spoken answer isn't read aloud, and the
    /// server replays it as the visitor's words.
    /// </summary>
    private void CompleteVoiceCallMessage(BitAiMessage message, string? transcript)
    {
        if (transcript is not null)
        {
            if (message.PartsOf<BitAiTextPart>().FirstOrDefault() is { } text)
            {
                text.SetText(transcript);
            }
            else
            {
                message.AddPart(new BitAiTextPart(transcript));
            }
        }

        message.CompleteOpenParts();

        if (string.IsNullOrWhiteSpace(message.GetText()))
        {
            session!.Conversation.RemoveMessage(message.MessageId);
            return;
        }

        message.SetStatus(BitAiMessageStatus.Complete);
    }

    /// <summary>
    /// What a tool shows during a call (See the api's AppChatbot.VoiceCallUi): the events a text answer would have streamed,
    /// applied to the assistant's message being spoken, or to one of their own.
    /// </summary>
    private async Task<string?> ShowVoiceCallEvents(string[] events)
    {
        var shown = false;

        await InvokeAsync(() =>
        {
            if (session is null) return;

            var message = VoiceCallToolsMessage();

            foreach (var json in events)
            {
                if (BitAiWireSerializer.Deserialize(json) is { } evt)
                {
                    session.Processor.Apply(evt with { MessageId = message.MessageId });
                }
            }

            shown = true;
        });

        return shown ? "shown" : null;
    }

    /// <summary>The assistant's message a tool's events of the call go into: the one being spoken, else a new one.</summary>
    private BitAiMessage VoiceCallToolsMessage()
    {
        if (session!.Conversation.LastMessage is { Role.IsAssistant: true } last && voiceCallMessages.ContainsValue(last))
            return last;

        var message = new BitAiMessage(BitAiRole.Assistant) { CreatedAt = TimeProvider.System.GetUtcNow() };
        session.Conversation.AddMessage(message);

        return message;
    }

    /// <summary>A failed response is otherwise silence. A rate limit's message says when to try again.</summary>
    private async Task WarnOfFailedVoiceCallResponse(JsonElement responseDone)
    {
        if (responseDone.TryGetProperty("response", out var response) is false || ReadString(response, "status") is not "failed") return;

        var message = response.TryGetProperty("status_details", out var details) && details.ValueKind is JsonValueKind.Object
                      && details.TryGetProperty("error", out var error) && error.ValueKind is JsonValueKind.Object
            ? ReadString(error, "message")
            : null;

        // Not the message itself: it names the provider's organization.
        if (message is not null && RetryAfterRegex().Match(message) is { Success: true } match)
        {
            var seconds = double.Parse(match.Groups["value"].Value, CultureInfo.InvariantCulture) / (match.Groups["unit"].Value is "ms" ? 1000 : 1);

            if (SnackBar is not null)
            {
                await SnackBar.Warning(Localizer[nameof(LandingStrings.AiChatPanelVoiceCall)], Localizer[nameof(LandingStrings.AiChatPanelVoiceCallAssistantBusy), Math.Ceiling(seconds)]);
            }
        }
        else
        {
            await ShowError(Localizer[nameof(LandingStrings.AiChatPanelVoiceCallAssistantFailed)]);
        }
    }

    private async Task ShowError(string message)
    {
        if (SnackBar is not null)
        {
            await SnackBar.Error(Localizer[nameof(LandingStrings.AiChatPanelVoiceCall)], message);
        }
    }

    [GeneratedRegex(@"try again in (?<value>\d+(\.\d+)?)(?<unit>ms|s)")]
    private static partial Regex RetryAfterRegex();

    private static string? ReadString(JsonElement element, string propertyName)
        => element.TryGetProperty(propertyName, out var value) && value.ValueKind is JsonValueKind.String ? value.GetString() : null;

    /// <summary>Closing the connection ends the call at the provider, and the server's side with it.</summary>
    private async Task EndVoiceCall()
    {
        isInVoiceCall = false;
        isVoiceCallSpeaking = false;
        isVoiceCallUserSpeaking = false;
        voiceCallTime = TimeSpan.Zero;
        speechPercent = 0;

        foreach (var spoken in voiceCallMessages.Values.Where(message => message.IsBusy))
        {
            spoken.CompleteOpenParts();
            spoken.SetStatus(BitAiMessageStatus.Complete);
        }

        voiceCallMessages.Clear();

        // Releases a message waiting for a response that will never finish.
        voiceCallResponse?.TrySetResult();
        voiceCallResponse = null;

        if (voiceCallCts is not null)
        {
            var callCts = voiceCallCts;
            voiceCallCts = null;

            try
            {
                await callCts.CancelAsync();
            }
            catch (ObjectDisposedException)
            {
            }

            callCts.Dispose();
        }

        var events = voiceCallEvents;
        var connection = voiceCallConnection;
        var microphone = voiceCallMicrophone;

        voiceCallEvents = null;
        voiceCallConnection = null;
        voiceCallMicrophone = null;

        if (events is not null)
        {
            await events.DisposeAsync();
        }

        if (connection is not null)
        {
            await connection.DisposeAsync();
        }

        if (microphone is not null)
        {
            await microphone.DisposeAsync();
        }

        RaiseStatusChanged();
    }
}
