using System.Runtime.CompilerServices;
using Microsoft.Extensions.Localization;
using Boilerplate.LandingPage.Client.Resources;
using Boilerplate.LandingPage.Client.Infrastructure.Services;

namespace Boilerplate.Workbench.Components.Pages.LandingPages.Data;

/// <summary>Where the landing page's chat streams its answers from in a view: a sample answer instead of its server's AI model, which waits or fails as the data state says.</summary>
public partial class WorkbenchLandingChat : ILandingChatBackend
{
    [AutoInject] private WorkbenchScenarioState scenarioState = default!;
    [AutoInject] private IStringLocalizer<WorkbenchStrings> localizer = default!;
    [AutoInject] private IStringLocalizer<LandingStrings> landingLocalizer = default!;

    public async IAsyncEnumerable<string> StreamAsync(string request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        yield return BitAiWireSerializer.Serialize(new BitAiMessageStartedEvent());

        if (await Answers(cancellationToken) is false)
        {
            yield return BitAiWireSerializer.Serialize(new BitAiErrorEvent(new BitAiError(landingLocalizer[nameof(LandingStrings.ChatFailed)]) { IsRetryable = true }));
            yield break;
        }

        await foreach (var piece in WorkbenchSampleAnswer.Stream(localizer[nameof(WorkbenchStrings.LandingChatSampleAnswer)], cancellationToken))
        {
            yield return BitAiWireSerializer.Serialize(piece);
        }

        yield return BitAiWireSerializer.Serialize(new BitAiMessageCompletedEvent(BitAiFinishReason.Stop));
    }

    private async Task<bool> Answers(CancellationToken cancellationToken)
    {
        try
        {
            return await scenarioState.Load("landing-chat", () => true, () => true, cancellationToken);
        }
        catch (WorkbenchSimulatedException)
        {
            return false;
        }
    }
}
