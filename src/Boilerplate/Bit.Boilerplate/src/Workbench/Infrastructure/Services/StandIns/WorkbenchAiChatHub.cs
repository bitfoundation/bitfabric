using System.Runtime.CompilerServices;
using Boilerplate.Shared.Features.Chatbot;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// Where the app's AI chat panel streams its answers from in a view, as it does from the app's AppHub: a sample answer,
/// written out the way a model writes, in the panel's language, with suggestions to ask next.
/// </summary>
public class WorkbenchAiChatHub(IStringLocalizer<WorkbenchStrings> localizer, IStringLocalizer<AppStrings> appLocalizer) : BitAiHub
{
    protected override async IAsyncEnumerable<BitAiEvent> StreamAsync(BitAiRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Read before the first yield, which gives the culture back to the hub's caller.
        if (CultureOf(request) is { } culture)
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
        }

        var answer = localizer[nameof(WorkbenchStrings.AiChatSampleAnswer)].Value;
        string[] followUps = [appLocalizer[nameof(AppStrings.AiChatPanelPrompt2)], appLocalizer[nameof(AppStrings.AiChatPanelPrompt3)]];

        yield return new BitAiMessageStartedEvent();

        await Task.Delay(700, cancellationToken);

        for (var index = 0; index < answer.Length;)
        {
            var length = Math.Min(answer.Length - index, Random.Shared.Next(2, 7));
            yield return new BitAiTextDeltaEvent(answer.Substring(index, length));
            index += length;
            await Task.Delay(Random.Shared.Next(10, 28), cancellationToken);
        }

        yield return new BitAiFollowUpsEvent(followUps);
        yield return new BitAiMessageCompletedEvent(BitAiFinishReason.Stop);
    }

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
