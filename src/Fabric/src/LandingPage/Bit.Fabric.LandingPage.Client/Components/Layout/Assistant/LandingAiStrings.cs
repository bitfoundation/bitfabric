// [mirror] the words of the AI chat - keep in sync with:
// - src/Shared/Features/Chatbot/AiChatStrings.cs
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.LandingPage.Client.Components.Layout.Assistant;

/// <summary>
/// The words of Bit.BlazorUI.AI the assistant shows, read from LandingStrings so they follow the page's language. Internal,
/// like every type here built on a type of the lazily loaded assemblies, since the router reads every public type of the
/// assembly as the page starts (See LandingAssistantPanel).
/// </summary>
internal sealed class LandingAiStrings(IStringLocalizer<LandingStrings> localizer) : BitAiStrings
{
    public override string PromptPlaceholder => localizer[nameof(LandingStrings.AiChatPanelPlaceholder)];

    public override string Send => localizer[nameof(LandingStrings.Send)];

    public override string Stop => localizer[nameof(LandingStrings.AiChatStop)];

    public override string Regenerate => localizer[nameof(LandingStrings.AiChatRegenerate)];

    public override string Retry => localizer[nameof(LandingStrings.AiChatRetry)];

    public override string RetryIn(TimeSpan wait) => localizer[nameof(LandingStrings.AiChatRetryIn), FormatDuration(wait)];

    public override string Commands => localizer[nameof(LandingStrings.AiChatCommands)];

    public override string Copy => localizer[nameof(LandingStrings.Copy)];

    public override string Copied => localizer[nameof(LandingStrings.Copied)];

    public override string Edit => localizer[nameof(LandingStrings.Edit)];

    public override string Save => localizer[nameof(LandingStrings.Send)];

    public override string Cancel => localizer[nameof(LandingStrings.Cancel)];

    public override string Dismiss => localizer[nameof(LandingStrings.Close)];

    public override string Remove => localizer[nameof(LandingStrings.Remove)];

    public override string GoodResponse => localizer[nameof(LandingStrings.AiChatGoodAnswer)];

    public override string BadResponse => localizer[nameof(LandingStrings.AiChatBadAnswer)];

    public override string FollowUps => localizer[nameof(LandingStrings.AiChatFollowUps)];

    public override string ScrollToLatest => localizer[nameof(LandingStrings.AiChatScrollToLatest)];

    public override string Thinking => localizer[nameof(LandingStrings.AiChatThinking)];

    public override string SomethingWentWrong => localizer[nameof(LandingStrings.AiChatPanelVoiceCallAssistantFailed)];

    public override string GenerationStopped => localizer[nameof(LandingStrings.Canceled)];

    public override string AttachFile => localizer[nameof(LandingStrings.AiChatPanelAttachImage)];

    public override string DropFiles => localizer[nameof(LandingStrings.AiChatDropImage)];

    public override string UploadFailed => localizer[nameof(LandingStrings.AiChatPanelAttachmentFailed)];

    public override string AttachmentTooLarge(string fileName, long maxSize) => localizer[nameof(LandingStrings.AiChatPanelImageTooLarge)];

    public override string AttachmentTypeNotAllowed(string fileName) => localizer[nameof(LandingStrings.AiChatPanelOnlyImagesAllowed)];

    public override string AttachmentTooMany(string fileName, int maxCount) => localizer[nameof(LandingStrings.AiChatTooManyImages), maxCount];

    public override string StartDictation => localizer[nameof(LandingStrings.AiChatPanelDictate)];

    public override string StopDictation => localizer[nameof(LandingStrings.AiChatPanelStopDictation)];

    public override string Listening => localizer[nameof(LandingStrings.AiChatListening)];

    public override string Transcribing => localizer[nameof(LandingStrings.AiChatPanelTranscribing)];

    public override string DictationFailed(string error) => localizer[nameof(LandingStrings.AiChatPanelDictationStopped), error];

    public override string RecordingStarted(TimeSpan remaining) => localizer[nameof(LandingStrings.AiChatRecordingStarted), RecordingDuration(remaining)];

    public override string RecordingTimeLeft(TimeSpan remaining) => localizer[nameof(LandingStrings.AiChatRecordingTimeLeft), RecordingDuration(remaining)];

    // The library's own says it in English. Abbreviated units, so no language needs a plural of its own.
    public override string RecordingDuration(TimeSpan duration)
    {
        var seconds = (int)Math.Ceiling(Math.Max(0, duration.TotalSeconds));
        var (minutes, rest) = (seconds / 60, seconds % 60);

        if (minutes is 0) return localizer[nameof(LandingStrings.AiChatDurationSeconds), rest];

        if (rest is 0) return localizer[nameof(LandingStrings.AiChatDurationMinutes), minutes];

        return $"{localizer[nameof(LandingStrings.AiChatDurationMinutes), minutes]} {localizer[nameof(LandingStrings.AiChatDurationSeconds), rest]}";
    }

    // How long the model reasoned, a step took or the user waits for a retry, in the same words as a recording's time
    public override string FormatDuration(TimeSpan duration) => RecordingDuration(duration);

    public override string Reasoning => localizer[nameof(LandingStrings.AiChatReasoning)];

    public override string ReasonedFor(TimeSpan duration) => localizer[nameof(LandingStrings.AiChatReasonedFor), FormatDuration(duration)];

    // An answer's steps (See AppChatbot.AnswerSteps): it has no plan, only what it did, and no name of its own
    public override string Plan => localizer[nameof(LandingStrings.AiChatSteps)];

    public override string AgentRunning => localizer[nameof(LandingStrings.AiChatInProgress)];

    public override string AgentCompleted => localizer[nameof(LandingStrings.AiChatDone)];

    public override string AgentFailed => localizer[nameof(LandingStrings.AiChatFailed)];

    public override string AgentCancelled => localizer[nameof(LandingStrings.Canceled)];

    public override string Elapsed => localizer[nameof(LandingStrings.AiChatElapsed)];

    public override string ToolCalls => localizer[nameof(LandingStrings.AiChatToolCalls)];

    public override string AgentStepStatus(BitAiAgentStepStatus status) => status switch
    {
        BitAiAgentStepStatus.Running => localizer[nameof(LandingStrings.AiChatInProgress)],
        BitAiAgentStepStatus.Blocked => localizer[nameof(LandingStrings.AiChatApprovalWaiting)],
        BitAiAgentStepStatus.Completed => localizer[nameof(LandingStrings.AiChatDone)],
        BitAiAgentStepStatus.Failed => localizer[nameof(LandingStrings.AiChatFailed)],
        BitAiAgentStepStatus.Skipped => localizer[nameof(LandingStrings.AiChatSkipped)],
        _ => localizer[nameof(LandingStrings.AiChatNotStarted)]
    };

    public override string ReadAloud => localizer[nameof(LandingStrings.AiChatPanelReadAloud)];

    public override string ReadAloudFailed(string error) => localizer[nameof(LandingStrings.AiChatReadAloudFailed)];

    public override string StopReadingAloud => localizer[nameof(LandingStrings.AiChatPanelStopReading)];

    // A tool's heading is the title the panel gives it (See AppAiChatTools), the same while it runs and once it's done:
    // the spinner beside it is what says which
    public override string CallingTool(string tool) => tool;

    public override string CalledTool(string tool) => tool;

    public override string ToolFailed(string tool) => localizer[nameof(LandingStrings.AiChatToolFailed), tool];

    public override string ToolRejected(string tool) => localizer[nameof(LandingStrings.AiChatToolDeclined), tool];

    public override string ToolCancelled(string tool) => localizer[nameof(LandingStrings.AiChatToolCancelled), tool];

    public override string ToolAwaitingApproval(string tool) => $"{tool}: {localizer[nameof(LandingStrings.AiChatApprovalWaiting)]}";

    public override string Approve => localizer[nameof(LandingStrings.AiChatApprovalApprove)];

    public override string Reject => localizer[nameof(LandingStrings.AiChatApprovalDecline)];
}
