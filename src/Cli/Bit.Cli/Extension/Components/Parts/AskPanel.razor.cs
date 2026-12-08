using Bit.Cli.Infrastructure;

namespace Bit.Cli.Extension.Components.Parts;

public partial class AskPanel
{
    private int index;

    private AgentIdea Shown => AskIdeas.All[index];

    private string ShownPrompt => L[AskIdeas.PromptOf(Shown)];

    private string AiName => Ai?.Name ?? L["Your AI"];

    private string HowAskWorks => Ai switch
    {
        { CanFill: true } ai => L["Ask puts the words in a new {0} chat, and nothing is sent until you press Enter.", ai.Name],
        { } ai => L["Ask copies the words and opens {0}: paste them with {1} and press Enter.", ai.Name, State.PasteKeys],
        _ => L["Pick your AI above, and Ask puts the words in its chat for you. Until then, Copy puts them on the clipboard for your AI's chat."]
    };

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
