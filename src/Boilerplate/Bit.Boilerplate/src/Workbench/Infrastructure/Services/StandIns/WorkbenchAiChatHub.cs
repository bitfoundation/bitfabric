//+:cnd:noEmit
using System.Runtime.CompilerServices;
using Boilerplate.Shared.Features.Chatbot;
//#if (module == "Sales")
//#if (database == "PostgreSQL" || database == "SqlServer")
using Boilerplate.Shared.Features.Products;
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;
//#endif
//#endif
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// Where the app's AI chat panel streams its answers from in a view, as it does from the app's AppHub: a sample answer,
/// written out the way a model writes, in the panel's language. The suggestions under it bring the other kinds of answer
/// the app's server gives: a failed one, a refused one, and the cards its tools show.
/// </summary>
public class WorkbenchAiChatHub(IStringLocalizer<WorkbenchStrings> localizer, IStringLocalizer<AppStrings> appLocalizer, BitAiApprovalBroker approvalBroker) : BitAiHub
{
    protected override async IAsyncEnumerable<BitAiEvent> StreamAsync(BitAiRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var culture = CultureOf(request) ?? CultureInfo.CurrentUICulture;
        await using var answer = Answer(request, cancellationToken).GetAsyncEnumerator(cancellationToken);

        while (true)
        {
            // Each yield gives the culture back to the hub's caller, so every step of the answer takes it again.
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;

            if (await answer.MoveNextAsync() is false) yield break;

            yield return answer.Current;
        }
    }

    private async IAsyncEnumerable<BitAiEvent> Answer(BitAiRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var question = request.Messages is [.., { Role.IsUser: true } last] ? last.GetText().Trim() : null;

        bool Asks(string key) => question == localizer[key].Value;

        if (Asks(nameof(WorkbenchStrings.AiChatAskTooFast)))
        {
            yield return new BitAiErrorEvent(new BitAiError(appLocalizer[nameof(AppStrings.AiChatTooManyRequests)]) { Kind = BitAiErrorKind.RateLimit, IsRetryable = true, RetryAfter = TimeSpan.FromSeconds(20) });
            yield break;
        }

        var isLeftArriving = Asks(nameof(WorkbenchStrings.AiChatAskArriving));
        var answer = localizer[isLeftArriving || Asks(nameof(WorkbenchStrings.AiChatAskLong)) ? nameof(WorkbenchStrings.AiChatLongAnswer) : nameof(WorkbenchStrings.AiChatSampleAnswer)].Value;
        if (isLeftArriving) answer = answer[..(answer.Length / 2)];

        // Three, as many as the app's server shows (See AppChatbot.ShowFollowUpSuggestions): the ones after the question, so each kind of answer is a few taps away.
        var asked = Array.FindIndex(AllQuestions, Asks);
        var followUps = Enumerable.Range(asked + 1, 3).Select(index => localizer[AllQuestions[index % AllQuestions.Length]].Value).ToArray();

        yield return new BitAiMessageStartedEvent();

        if (Asks(nameof(WorkbenchStrings.AiChatAskFailure)))
        {
            yield return new BitAiErrorEvent(new BitAiError(appLocalizer[nameof(AppStrings.AiChatPanelVoiceCallAssistantFailed)]) { IsRetryable = true });
            yield break;
        }

        var callId = BitAiId.New("call");

        if (Asks(nameof(WorkbenchStrings.AiChatAskPerson)))
        {
            yield return new BitAiToolCallStartedEvent(callId, AiChatProtocol.Tools.RequestHumanFollowUp) { Arguments = JsonSerializer.SerializeToElement(new { conversationSummary = question }) };
            yield return new BitAiToolResultEvent(callId, BitAiToolOutcome.FromText("The contact form was shown to the user in the chat."));
        }
        else if (Asks(nameof(WorkbenchStrings.AiChatAskApproval)))
        {
            yield return new BitAiToolCallStartedEvent(callId, AiChatProtocol.Tools.ClearAppFiles) { Arguments = JsonSerializer.SerializeToElement(new { }) };
            yield return new BitAiToolApprovalRequestedEvent(callId) { Reason = appLocalizer[nameof(AppStrings.AiChatApprovalClearAppFilesDescription)], AllowApproveAlways = false };
            var decision = await approvalBroker.WaitAsync(callId, cancellationToken);
            // Approved, a view has no files to clear; the text is what the server tells its model (See AppChatbot.ClearAppFiles).
            yield return new BitAiToolResultEvent(callId, BitAiToolOutcome.FromText(decision is BitAiApprovalDecision.Rejected
                ? "The user declined, so nothing was cleared. Carry on another way, and don't offer it again unless they bring it up."
                : "The user approved, and the app files are being cleared: the app signs out, deletes this conversation and restarts."));
        }
        else if (Asks(nameof(WorkbenchStrings.AiChatAskSteps)))
        {
            // As the server's (See AppChatbot.AnswerSteps): a step's id is its call's.
            yield return new BitAiAgentRunStartedEvent(callId);

            foreach (var tool in new[] { AiChatProtocol.Tools.SetApplicationTheme, AiChatProtocol.Tools.NavigateToPage })
            {
                var stepId = BitAiId.New("call");
                yield return new BitAiAgentStepStartedEvent(callId, stepId, appLocalizer[AiChatProtocol.Tools.TitleKey(tool)!]);
                yield return new BitAiToolCallStartedEvent(stepId, tool);
                await Task.Delay(700, cancellationToken);
                yield return new BitAiToolResultEvent(stepId, BitAiToolOutcome.FromText("Done"));
                yield return new BitAiAgentStepCompletedEvent(callId, stepId, BitAiAgentStepStatus.Completed);
            }

            yield return new BitAiAgentRunCompletedEvent(callId);
        }
        //#if (module == "Sales")
        //#if (database == "PostgreSQL" || database == "SqlServer")
        else if (Asks(nameof(WorkbenchStrings.AiChatAskProducts)))
        {
            var shown = new ShownProductsDto { Products = [.. SampleCatalog.Products().Take(3).Select(product => new ProductRecommendationDto { Product = product, Highlights = [.. product.Highlights.Take(2)] })] };

            yield return new BitAiToolCallStartedEvent(callId, AiChatProtocol.Tools.ShowProducts) { Arguments = JsonSerializer.SerializeToElement(new { }) };
            yield return new BitAiToolResultEvent(callId, BitAiToolOutcome.Success(JsonSerializer.SerializeToElement(shown, AppJsonContext.Default.Options)));
        }
        //#endif
        //#endif

        await foreach (var piece in WorkbenchSampleAnswer.Stream(answer, cancellationToken))
        {
            yield return piece;
        }

        // Half of the answer stays on its way, until the chat's stop button or the view's end cancels it.
        if (isLeftArriving) await Task.Delay(Timeout.Infinite, cancellationToken);

        yield return new BitAiFollowUpsEvent(followUps);
        yield return new BitAiMessageCompletedEvent(BitAiFinishReason.Stop);
    }

    /// <summary>What the suggestions ask, each for a kind of answer of its own.</summary>
    private static readonly string[] AllQuestions =
    [
        //#if (module == "Sales")
        //#if (database == "PostgreSQL" || database == "SqlServer")
        nameof(WorkbenchStrings.AiChatAskProducts),
        //#endif
        //#endif
        nameof(WorkbenchStrings.AiChatAskPerson),
        nameof(WorkbenchStrings.AiChatAskApproval),
        nameof(WorkbenchStrings.AiChatAskFailure),
        nameof(WorkbenchStrings.AiChatAskTooFast),
        nameof(WorkbenchStrings.AiChatAskLong),
        nameof(WorkbenchStrings.AiChatAskSteps),
        nameof(WorkbenchStrings.AiChatAskArriving)
    ];

    private static CultureInfo? CultureOf(BitAiRequest request)
    {
        var lcid = request.Options?.Extra?.GetValueOrDefault(AiChatProtocol.CultureId) switch
        {
            string text => text,
            JsonElement { ValueKind: JsonValueKind.String } json => json.GetString(),
            JsonElement { ValueKind: JsonValueKind.Number } json => json.GetRawText(),
            _ => null
        };

        return int.TryParse(lcid, out var cultureId) ? CultureInfoManager.SupportedCultures.Select(c => c.Culture).FirstOrDefault(c => c.LCID == cultureId) : null;
    }
}
