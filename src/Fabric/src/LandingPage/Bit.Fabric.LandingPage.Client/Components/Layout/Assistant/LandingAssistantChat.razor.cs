// [mirror] the AI chat - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/Layout/AiChat/AppAiChat.razor.cs
using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace Bit.Fabric.LandingPage.Client.Components.Layout.Assistant;

/// <summary>
/// bit Fabric's assistant on the site, on Bit.BlazorUI.AI's BitAiChat. Each answer streams from the api's <c>AppHub</c>, the
/// app's own assistant, over a SignalR connection of its own, through Bit.BlazorUI.AI.SignalR's transport. A visitor of the
/// site isn't signed in, so it offers none of what needs an account in the app: images, dictation, reading aloud, a voice call.
/// <para>
/// LandingAssistantPanel renders it only once the lazily loaded assemblies are, so none of their types appears in a public
/// member here.
/// </para>
/// </summary>
public partial class LandingAssistantChat
{
    /// <summary>A question of the site's own the chat sends as it opens (See LandingAssistantPanel).</summary>
    [Parameter] public string? InitialPrompt { get; set; }

    /// <summary>Whether <see cref="InitialPrompt"/> starts an evaluation (See <see cref="Evaluate"/>).</summary>
    [Parameter] public bool InitialEvaluation { get; set; }

    /// <summary>
    /// Whether this conversation evaluates bit Fabric for the visitor's business, opened from the home page's fact-check band:
    /// every question then says so, until the chat starts over.
    /// </summary>
    private bool isEvaluation;

    [AutoInject] private LandingAddresses addresses = default!;

    private HubConnection? hubConnection;
    private BitAiChatSession? session;
    private BitAiUiOptions uiOptions = default!;
    private IBitComponentParams[] parameters = [];
    private string[] suggestions = [];

    protected override async Task OnInitAsync()
    {
        var strings = new LandingAiStrings(Localizer);

        // What the server does for an answer - reading the site's pages, keeping an evaluation's concerns - is its own business
        uiOptions = BitAiUiOptions.Default with { Strings = strings, ToolCallDisplay = _ => BitAiToolCallDisplay.Hidden };

        // The app keeps its users' feedback; a visitor's has nowhere to go
        parameters = [new BitAiMessageActionsParams { ShowFeedback = false }];

        suggestions =
        [
            Localizer[nameof(LandingStrings.AiChatPanelPrompt1)],
            Localizer[nameof(LandingStrings.AiChatPanelPrompt2)],
            Localizer[nameof(LandingStrings.AiChatPanelPrompt3)]
        ];

        // The app's address as the origin: the pages the assistant opens are the app's, and the api reads the site's own
        // from the landing page it is configured with
        hubConnection = new HubConnectionBuilder()
            .WithUrl(new Uri(addresses.Api, $"app-hub?origin={Uri.EscapeDataString(addresses.App.GetLeftPart(UriPartial.Authority))}"), options =>
            {
                // No negotiate request, so no sticky sessions behind the Redis backplane
                options.SkipNegotiation = true;
                options.Transports = HttpTransportType.WebSockets;
            })
            .WithAutomaticReconnect()
            .Build();

        await hubConnection.StartAsync(CurrentCancellationToken);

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

        if (string.IsNullOrWhiteSpace(InitialPrompt) is false)
        {
            isEvaluation = InitialEvaluation;

            // Not awaited, so the chat renders while the answer streams; what goes wrong is still handled, as an awaited one's would be
            _ = WrapHandled<string>(SendPrompt)(InitialPrompt);
        }

        await base.OnInitAsync();
    }

    /// <summary>Sends <paramref name="prompt"/> as the visitor's next message.</summary>
    public async Task SendPrompt(string prompt)
    {
        if (session is null) return;

        session.Options = session.Options with { RequestOptions = new() { Extra = RequestContext() } };

        await session.SubmitAsync(prompt);
    }

    /// <summary>Asks <paramref name="prompt"/> as an evaluation of bit Fabric for the visitor's business.</summary>
    public async Task Evaluate(string prompt)
    {
        isEvaluation = true;

        await SendPrompt(prompt);
    }

    /// <summary>Starts over: stops the answer and forgets the conversation.</summary>
    public void Clear()
    {
        if (session is null) return;

        isEvaluation = false;

        session.Stop();
        session.Conversation.Clear();
    }

    /// <summary>What the server needs besides the conversation (See AiChatProtocol in the app's Shared project), sent with every question.</summary>
    private Dictionary<string, object?> RequestContext() => new()
    {
        ["cultureId"] = CurrentCulture.LCID.ToString(CultureInfo.InvariantCulture),
        ["timeZoneId"] = TimeZoneInfo.Local.Id,
        ["deviceInfo"] = RuntimeInformation.OSDescription,
        ["evaluation"] = isEvaluation ? "true" : null
    };

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (session is not null)
        {
            await session.DisposeAsync();
        }

        if (hubConnection is not null)
        {
            await hubConnection.DisposeAsync();
        }

        await base.DisposeAsync(disposing);
    }
}
