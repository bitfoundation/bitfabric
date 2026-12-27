// [mirror] the window of the conversation the server reads - keep in sync with:
// - src/Shared/Features/Chatbot/AiChatHistoryWindow.cs
namespace Bit.Fabric.LandingPage.Client.Components.Layout.Assistant;

/// <summary>
/// Sends the server the newest <see cref="MaxHistory"/> messages of the conversation only: all it reads, and what keeps a
/// long conversation within the hub's message size limit, as the whole of it goes up with every question. The panel goes
/// on showing every message. Leaves out of an answer the steps the server took for it, which the site doesn't show (See
/// LandingAssistantChat). Internal, like <see cref="LandingAiStrings"/>: the router reads every public type of this
/// assembly as the page starts, before Bit.BlazorUI.AI is loaded.
/// </summary>
internal sealed class LandingAiHistoryWindow(IBitAiTransport transport) : IBitAiTransport, IBitAiApprovalTransport
{
    /// <summary>The app's AiChatProtocol.MaxHistory.</summary>
    private const int MaxHistory = 40;

    public IAsyncEnumerable<BitAiEvent> StreamAsync(BitAiRequest request, CancellationToken cancellationToken)
    {
        return Stream(request, cancellationToken)
            .Where(evt => evt is not (BitAiAgentRunStartedEvent or BitAiAgentStepStartedEvent or BitAiAgentStepCompletedEvent or BitAiAgentRunCompletedEvent));
    }

    private IAsyncEnumerable<BitAiEvent> Stream(BitAiRequest request, CancellationToken cancellationToken)
    {
        if (request.Messages.Count <= MaxHistory)
            return transport.StreamAsync(request, cancellationToken);

        return transport.StreamAsync(new BitAiRequest([.. request.Messages.TakeLast(MaxHistory)])
        {
            ConversationId = request.ConversationId,
            Options = request.Options,
            Tools = request.Tools,
            Services = request.Services,
            Context = request.Context
        }, cancellationToken);
    }

    public ValueTask SendApprovalAsync(BitAiApprovalResponse response, CancellationToken cancellationToken)
    {
        return transport is IBitAiApprovalTransport approvals
            ? approvals.SendApprovalAsync(response, cancellationToken)
            : ValueTask.CompletedTask;
    }
}
