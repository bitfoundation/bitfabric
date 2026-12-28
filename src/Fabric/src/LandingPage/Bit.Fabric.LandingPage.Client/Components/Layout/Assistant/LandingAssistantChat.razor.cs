// [mirror] the AI chat - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/Layout/AiChat/AppAiChat.razor.cs
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace Bit.Fabric.LandingPage.Client.Components.Layout.Assistant;

/// <summary>
/// bit Fabric's assistant on the site, on Bit.BlazorUI.AI's BitAiChat. Each answer streams from the api's <c>AppHub</c>, the
/// app's own assistant, over a SignalR connection of its own, through Bit.BlazorUI.AI.SignalR's transport. A visitor gets
/// images, dictation, reading aloud and a voice call as the app's users do, each while its feature switch lets everyone
/// use it (See <see cref="LandingChatFeatures"/>).
/// <para>
/// LandingAssistantPanel renders it only once the lazily loaded assemblies are, so none of their types appears in a public
/// member here.
/// </para>
/// </summary>
public partial class LandingAssistantChat : ILandingAssistantChat
{
    /// <summary>The largest image the composer takes; the server refuses anything larger.</summary>
    private const long MaxImageSize = 10 * 1024 * 1024;

    /// <summary>The model is shown three pictures of the conversation at most.</summary>
    private const int MaxImagesPerMessage = 3;

    /// <summary>The largest recording the speech endpoint accepts.</summary>
    private const long MaxRecordingSize = 2 * 1024 * 1024;

    /// <summary>The voice reads slowly at 1; browsers keep its pitch.</summary>
    private const double ReadAloudPlaybackRate = 1.25;

    /// <summary>The image types the api takes (the app's ImageUploadContentTypes.Accept).</summary>
    private const string ImageAccept = "image/jpeg,image/png,image/webp,image/gif,image/avif,image/bmp";

    private const int StartTries = 2;

    /// <summary>One try at opening the hub connection, well short of the 20 seconds Firefox can wait on a socket that never opens.</summary>
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(8);

    /// <summary>The evaluation the chat starts with as it opens (See <see cref="Evaluate"/>).</summary>
    [Parameter] public string? InitialPrompt { get; set; }

    /// <summary>Puts the caret in the message box once the chat has started; not on a phone, whose keyboard would cover the chat.</summary>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>The panel's, which shows with the panel closed too.</summary>
    [Parameter] public BitSnackBar? SnackBar { get; set; }

    /// <summary>For the floating button to show while the panel is closed.</summary>
    [Parameter] public EventCallback<LandingAssistantStatus> OnStatusChanged { get; set; }

    /// <summary>
    /// Whether this conversation evaluates bit Fabric for the visitor's business, opened from the home page's fact-check band:
    /// every question then says so, until the chat starts over.
    /// </summary>
    private bool isEvaluation;

    [AutoInject] private UserAgent userAgent = default!;
    [AutoInject] private LandingAddresses addresses = default!;
    [Inject(Key = LandingApi.HttpClientKey)] private HttpClient Api { get; set; } = default!;
    [AutoInject] private ILogger<LandingAssistantChat> logger = default!;

    private BitAiChat? chat;
    private BitAiReadAloud? tunedReadAloud;
    private HubConnection? hubConnection;
    private BitAiChatSession? session;
    private LandingAiStrings strings = default!;
    private BitAiUiOptions uiOptions = default!;
    private IBitComponentParams[] parameters = [];
    private string[] suggestions = [];
    private LandingChatFeatures features = LandingChatFeatures.Defaults;
    private bool hasFailed;
    private bool hasFocused;

    /// <summary>The evaluation asked for before the chat's session is there to send it.</summary>
    private string? waitingPrompt;

    /// <summary>The visitor's time zone and browser: on a first visit this runs on the server, whose own they would otherwise be.</summary>
    private (string? TimeZone, string? Device) visitor;

    private LandingAssistantStatus status = new();

    protected override async Task OnInitAsync()
    {
        strings = new LandingAiStrings(Localizer);
        waitingPrompt = InitialPrompt;

        // What the server does for an answer - reading the site's pages, keeping an evaluation's concerns - is its own business
        uiOptions = BitAiUiOptions.Default with { Strings = strings, ToolCallDisplay = _ => BitAiToolCallDisplay.Hidden };

        parameters =
        [
            // The app keeps its users' feedback; a visitor's has nowhere to go
            new BitAiMessageActionsParams { ShowFeedback = false },
            // Accept only narrows the file dialog; the composer checks a drop and a paste against it too
            new BitAiPromptInputParams { Accept = ImageAccept, MaxAttachments = MaxImagesPerMessage },
            new BitAiVoiceInputParams { MaxRecordingSize = MaxRecordingSize }
        ];

        suggestions =
        [
            Localizer[nameof(LandingStrings.AiChatPanelPrompt1)],
            Localizer[nameof(LandingStrings.AiChatPanelPrompt2)],
            Localizer[nameof(LandingStrings.AiChatPanelPrompt3)]
        ];

        // The app's address as the origin: the pages the assistant opens are the app's, and the api reads the site's own
        // from the landing page it is configured with
        hubConnection = new HubConnectionBuilder()
            .WithUrl(new Uri(Api.BaseAddress!, $"app-hub?origin={Uri.EscapeDataString(AppOrigin)}"), options =>
            {
                // No negotiate request, so no sticky sessions behind the Redis backplane
                options.SkipNegotiation = true;
                options.Transports = HttpTransportType.WebSockets;
                // [mirror] the server's hub connection to the api - keep in sync with:
                // - src/Client/Bit.Fabric.Client.Core/Infrastructure/Services/AppHubConnection.cs
                // On the server, the WebSocket's upgrade tells the api who the visitor is, as the api's client does (See the
                // landing server's Program.Services.cs); a browser can't set headers on a WebSocket.
                if (OperatingSystem.IsBrowser() is false)
                {
                    foreach (var header in Api.DefaultRequestHeaders.NonValidated)
                    {
                        options.Headers[header.Key] = header.Value.ToString();
                    }
                }
            })
            .WithAutomaticReconnect()
            .Build();

        // What a voice call's tools show arrives over this connection (See LandingAssistantChat.razor.Voice.cs)
        hubConnection.On<string[], string?>(ShowAiChatEvents, ShowVoiceCallEvents);

        await Start();

        await base.OnInitAsync();
    }

    /// <summary>Opens the hub connection and the chat on it, or the Try again of a connection that wouldn't open.</summary>
    private async Task Start()
    {
        hasFailed = false;

        var reading = ReadFeatures();

        if (await Connect() is false)
        {
            hasFailed = true;
            return;
        }

        features = await reading;

        var browser = await userAgent.Extract();
        visitor = (await JSRuntime.InvokeAsync<string?>("landing.timeZone"), string.Join(' ', [browser.Manufacturer, browser.OsName, browser.Name, "browser"]));

        session = new BitAiChatSession(new LandingAiHistoryWindow(new BitAiSignalRTransport(hubConnection)), null, new()
        {
            Strings = strings,
            RequestOptions = new() { Extra = RequestContext() },
            AutoTitle = false,
            // The server runs every tool: the chat only shows the answer
            ExecuteTools = false,
            // A message sent while an answer is still coming stops that answer and is answered instead
            InterruptOnSubmit = true
        });

        session.StateChanged += OnSessionStateChanged;

        await InitializeVoiceCall();

        if (string.IsNullOrWhiteSpace(waitingPrompt) is false)
        {
            // Not awaited, so the chat renders while the answer streams; what goes wrong is still handled, as an awaited one's would be
            _ = WrapHandled<string>(Evaluate)(waitingPrompt);
            waitingPrompt = null;
        }
    }

    private async Task<bool> Connect()
    {
        for (var tries = 1; ; tries++)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(CurrentCancellationToken);
            timeout.CancelAfter(StartTimeout);

            try
            {
                await hubConnection!.StartAsync(timeout.Token);

                return true;
            }
            catch (Exception exp) when (CurrentCancellationToken.IsCancellationRequested is false)
            {
                logger.LogWarning(exp, "The assistant's hub connection did not open, on try {Tries}.", tries);

                if (tries == StartTries) return false;
            }
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The chat makes a new reader whenever reading aloud comes back - after a voice call - so each one is set up as it appears
        if (chat?.ReadAloud is { } readAloud && readAloud != tunedReadAloud)
        {
            readAloud.PlaybackRate = ReadAloudPlaybackRate;
            tunedReadAloud = readAloud;
        }

        if (AutoFocus && hasFocused is false && chat is not null)
        {
            hasFocused = true;
            await chat.FocusComposerAsync();
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    /// <summary>Sends <paramref name="prompt"/> as the visitor's next message. Into the call, during one.</summary>
    private async Task SendPrompt(string prompt)
    {
        if (isInVoiceCall)
        {
            await SendVoiceCallMessage(prompt);
            return;
        }

        session!.Options = session.Options with { RequestOptions = new() { Extra = RequestContext() } };

        await session!.SubmitAsync(prompt);
    }

    /// <summary>Asks <paramref name="prompt"/> as an evaluation of bit Fabric for the visitor's business.</summary>
    public async Task Evaluate(string prompt)
    {
        if (session is null)
        {
            // Sent once the connection is open (See Start)
            waitingPrompt = prompt;
            return;
        }

        isEvaluation = true;

        await SendPrompt(prompt);
    }

    /// <summary>Starts over: stops the answer, the reading and the call, and forgets the conversation.</summary>
    public async Task Clear()
    {
        if (session is null) return;

        isEvaluation = false;

        session.Stop();

        await EndVoiceCall();

        if (chat?.ReadAloud is { } readAloud)
        {
            await readAloud.StopAsync();
        }

        session.Conversation.Clear();
    }

    /// <summary>The panel closed: what's read aloud stops, while a voice call and an answer go on.</summary>
    public async Task OnPanelClosed()
    {
        if (chat?.ReadAloud is { } readAloud)
        {
            await readAloud.StopAsync();
        }
    }

    private async Task Submit(BitAiPromptSubmission submission)
    {
        try
        {
            if (isInVoiceCall)
            {
                if (await SendVoiceCallMessage(submission.Text) is false)
                {
                    submission.Reject();
                }

                return;
            }

            session!.Options = session.Options with { RequestOptions = new() { Extra = RequestContext() } };

            // The images went up as they were picked (See UploadImage), so the message carries only their ids
            if (await session.SubmitAsync(submission.Text, submission.Attachments) is null)
            {
                submission.Reject();
            }
        }
        catch
        {
            // What was typed and picked goes back in the box, so sending again is a retry
            submission.Reject();
            throw;
        }
    }

    /// <summary>What the server needs besides the conversation (See AiChatProtocol in the app's Shared project), sent with every question.</summary>
    private Dictionary<string, object?> RequestContext() => new()
    {
        [CultureIdKey] = CurrentCulture.LCID.ToString(CultureInfo.InvariantCulture),
        ["timeZoneId"] = visitor.TimeZone,
        ["deviceInfo"] = visitor.Device,
        ["evaluation"] = isEvaluation ? "true" : null,
        ["onSite"] = "true"
    };

    /// <summary>
    /// Uploads an image the moment it's picked, dropped or pasted, so sending the message waits for nothing: the message
    /// carries the id it was stored under, and the conversation holds its address rather than its bytes.
    /// </summary>
    private async Task<BitAiAttachment> UploadImage(BitAiAttachment image, IProgress<double> progress, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await image.OpenReadAsync(cancellationToken);

            var content = new StreamContent(stream);
            content.Headers.ContentType = new(string.IsNullOrWhiteSpace(image.ContentType) ? "application/octet-stream" : image.ContentType);

            using MultipartFormDataContent form = new() { { content, "file", image.Name } };

            using var response = await SendToApi(new(HttpMethod.Post, "api/v1/Attachment/UploadAiChatImage") { Content = form }, cancellationToken);

            var attachmentId = Guid.Parse((await response.Content.ReadAsStringAsync(cancellationToken)).Trim('"'));
            var url = new Uri(addresses.Api, $"api/v1/Attachment/GetAttachment/{attachmentId}/AiChatImage").ToString();

            progress.Report(1);

            return image with
            {
                Url = url,
                ThumbnailUrl = url,
                Data = null,
                ContentFactory = null,
                Status = BitAiAttachmentStatus.Ready,
                Metadata = new Dictionary<string, object?> { [AttachmentIdKey] = attachmentId.ToString() }
            };
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            logger.LogWarning(exp, "An image of the assistant could not be uploaded.");

            return image with { Status = BitAiAttachmentStatus.Failed, Error = exp is LandingApiException { Title: { } title } ? title : Localizer[nameof(LandingStrings.AiChatPanelAttachmentFailed)] };
        }
    }

    /// <summary>What a recording of the composer's microphone said.</summary>
    private async Task<string?> Transcribe(Stream recording, string contentType, CancellationToken cancellationToken)
    {
        var audio = new StreamContent(recording);
        // MediaRecorder reports codecs beside the media type ("audio/webm; codecs=opus"), which not every server parses
        audio.Headers.ContentType = new(string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType.Split(';')[0]);

        using MultipartFormDataContent form = new() { { audio, "file", "recording" } };

        using var response = await SendToApi(new(HttpMethod.Post, "api/v1/Chatbot/TranscribeSpeech") { Content = form }, cancellationToken);

        return (await response.Content.ReadFromJsonAsync(LandingApiJsonContext.Default.TranscribeSpeechResponseDto, cancellationToken))?.Text;
    }

    /// <summary>
    /// The audio of an answer, synthesized on the server - which only speaks words its assistant wrote, so it's handed the
    /// answer's signature. An unsigned message - the greeting, a voice call's transcript - has nothing to read.
    /// </summary>
    private async Task<BitAiSpeechAudio?> Synthesize(BitAiMessage reply, CancellationToken cancellationToken)
    {
        if (ExtraValue(reply, AnswerKey) is not { Length: > 0 } answer || ExtraValue(reply, SignatureKey) is not { } signature)
            return null;

        using var response = await SendToApi(new(HttpMethod.Post, "api/v1/Chatbot/SynthesizeSpeech")
        {
            Content = JsonContent.Create(new SynthesizeSpeechRequestDto { Text = answer, Signature = signature }, LandingApiJsonContext.Default.SynthesizeSpeechRequestDto)
        }, cancellationToken);

        // Nothing but a code block or a picture leaves no words once the server has stripped the markdown
        if (response.StatusCode is HttpStatusCode.NoContent) return null;

        return BitAiSpeechAudio.FromBytes(await response.Content.ReadAsByteArrayAsync(cancellationToken),
                                          response.Content.Headers.ContentType?.MediaType ?? "audio/mpeg");
    }

    /// <summary>
    /// Which of the chat's features the switches give a visitor, from the values saved on the app's App settings page.
    /// Unread, the defaults stand: the server refuses what a switch turns off either way.
    /// </summary>
    private async Task<LandingChatFeatures> ReadFeatures()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(CurrentCancellationToken);
        timeout.CancelAfter(StartTimeout);

        try
        {
            var saved = await Api.GetFromJsonAsync("api/v1/AppSettings/GetClientValues", LandingApiJsonContext.Default.DictionaryStringString, timeout.Token);

            return LandingChatFeatures.From(saved ?? []);
        }
        catch (Exception exp) when (CurrentCancellationToken.IsCancellationRequested is false)
        {
            logger.LogWarning(exp, "The assistant's feature switches could not be read.");

            return LandingChatFeatures.Defaults;
        }
    }

    /// <summary>
    /// A request of the chat to the api, as from the app's address, so what it writes - a call's links - is the app's. A
    /// refusal is thrown with the api's own words for it, such as a feature turned off or a burst throttled.
    /// </summary>
    private async Task<HttpResponseMessage> SendToApi(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using (request)
        {
            request.Headers.Add("X-Origin", AppOrigin);
            // The page's language, which the api hears, speaks and answers in, rather than the browser's
            request.Headers.AcceptLanguage.ParseAdd(CurrentCulture.Name);

            var response = await Api.SendAsync(request, cancellationToken);

            if (response.IsSuccessStatusCode) return response;

            using (response)
            {
                throw new LandingApiException(await ProblemTitle(response, cancellationToken), response.StatusCode);
            }
        }
    }

    /// <summary>The title of the api's problem details, which it writes in the visitor's language.</summary>
    private static async Task<string?> ProblemTitle(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

            return problem.RootElement.ValueKind is JsonValueKind.Object && problem.RootElement.TryGetProperty("title", out var title) && title.ValueKind is JsonValueKind.String
                ? title.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private string AppOrigin => addresses.App.GetLeftPart(UriPartial.Authority);

    /// <summary>A value the server wrote on an answer (See AiChatProtocol in the app's Shared project).</summary>
    private static string? ExtraValue(BitAiMessage message, string key) => message.Metadata?.Extra?.GetValueOrDefault(key) switch
    {
        string text => text,
        JsonElement { ValueKind: JsonValueKind.String } json => json.GetString(),
        _ => null
    };

    // The app's AiChatProtocol keys
    private const string CultureIdKey = "cultureId";
    private const string AnswerKey = "answer";
    private const string SignatureKey = "signature";
    private const string ReplayKey = "replay";
    private const string ReplaySignatureKey = "replaySignature";
    private const string AttachmentIdKey = "attachmentId";

    private void OnSessionStateChanged() => _ = InvokeAsync(RaiseStatusChanged);

    /// <summary>Tells the panel when what the floating button shows has changed, and only then: this runs on every streamed event.</summary>
    private void RaiseStatusChanged()
    {
        var current = new LandingAssistantStatus(IsAnswering: session?.IsGenerating is true,
                                                 VoiceCallTime: isInVoiceCall ? TimeSpan.FromSeconds((int)voiceCallTime.TotalSeconds) : null,
                                                 IsVoiceHeard: isVoiceCallSpeaking || isVoiceCallUserSpeaking);

        if (current == status) return;

        status = current;

        _ = OnStatusChanged.InvokeAsync(current);
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        await EndVoiceCall();

        if (session is not null)
        {
            session.StateChanged -= OnSessionStateChanged;
            await session.DisposeAsync();
        }

        if (hubConnection is not null)
        {
            await hubConnection.DisposeAsync();
        }

        await base.DisposeAsync(disposing);
    }
}

/// <summary>A request the api refused, with its own words for why when it gave them.</summary>
internal sealed class LandingApiException(string? title, HttpStatusCode statusCode)
    : Exception(title ?? $"The api answered {(int)statusCode}.")
{
    /// <summary>The api's words for the refusal, in the visitor's language; null when it gave none.</summary>
    public string? Title { get; } = title;

    public HttpStatusCode StatusCode { get; } = statusCode;
}

/// <summary>What the floating button shows of the assistant while its panel is closed (See LandingAssistantChat.OnStatusChanged).</summary>
/// <param name="VoiceCallTime">How long the voice call has been going on, in whole seconds, or null outside a call.</param>
/// <param name="IsVoiceHeard">The visitor or the assistant is speaking in the voice call.</param>
public sealed record LandingAssistantStatus(bool IsAnswering = false, TimeSpan? VoiceCallTime = null, bool IsVoiceHeard = false)
{
    public bool IsInVoiceCall => VoiceCallTime is not null;
}
