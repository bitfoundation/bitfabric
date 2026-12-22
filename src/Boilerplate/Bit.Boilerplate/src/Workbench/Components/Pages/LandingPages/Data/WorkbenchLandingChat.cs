using System.Runtime.CompilerServices;
using Microsoft.Extensions.Localization;
using Boilerplate.LandingPage.Client.Infrastructure.Services;

namespace Boilerplate.Workbench.Components.Pages.LandingPages.Data;

/// <summary>Where the landing page's chat streams its answers from in a view: a sample answer instead of its server's AI model.</summary>
public partial class WorkbenchLandingChat : ILandingChatBackend
{
    [AutoInject] private IStringLocalizer<WorkbenchStrings> localizer = default!;

    public async IAsyncEnumerable<string> StreamAsync(string request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        yield return BitAiWireSerializer.Serialize(new BitAiMessageStartedEvent());

        await foreach (var piece in WorkbenchSampleAnswer.Stream(localizer[nameof(WorkbenchStrings.LandingChatSampleAnswer)], cancellationToken))
        {
            yield return BitAiWireSerializer.Serialize(piece);
        }

        yield return BitAiWireSerializer.Serialize(new BitAiMessageCompletedEvent(BitAiFinishReason.Stop));
    }
}
