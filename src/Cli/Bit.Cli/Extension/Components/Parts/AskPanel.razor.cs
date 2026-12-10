using Bit.Cli.Infrastructure;

namespace Bit.Cli.Extension.Components.Parts;

public partial class AskPanel
{
    private int index;

    private AgentIdea Shown => AskIdeas.All[index];

    private string ShownPrompt => L[AskIdeas.PromptOf(Shown)];

    private string AiName => Ai?.Name ?? L["Your AI"];

    private string HowAskWorks => Ai is { } ai
        ? L["Ask opens {0}'s chat, where you write in your own words: bit never sees or types into it.", ai.Name]
        : L["Pick your AI above, and Ask opens its chat for you to write in."];

    /// <summary>The conversation, with who speaks named only where the speaker changes, as bit CLI shows it.</summary>
    private IEnumerable<(IdeaBeat Beat, string? Speaker, bool IsNewSpeaker)> Conversation
    {
        get
        {
            string? previous = null;

            foreach (var beat in Shown.Beats)
            {
                var speaker = beat switch { YouSay => "you", AgentSays => "ai", _ => null };
                yield return (beat, speaker, speaker is not null && speaker != previous);

                if (speaker is not null)
                {
                    previous = speaker;
                }
            }
        }
    }

    private void Move(int step) => index = (index + step + AskIdeas.All.Count) % AskIdeas.All.Count;
}
