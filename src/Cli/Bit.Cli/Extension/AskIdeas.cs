using Bit.Cli.Infrastructure;

namespace Bit.Cli.Extension;

/// <summary>
/// What the pages offer to ask the AI: the conversations bit CLI shows while it works (<see cref="AgentIdeas"/>), each with
/// its first words as the prompt.
/// </summary>
internal static class AskIdeas
{
    public static IReadOnlyList<AgentIdea> All => AgentIdeas.All;

    public static AgentIdea Run => All[0];

    public static string PromptOf(AgentIdea idea) => idea.Beats.OfType<YouSay>().First().Text;

    /// <summary>Every idea but running the app names a site, a server or a folder of its own, to change before it is sent.</summary>
    public static bool IsExample(AgentIdea idea) => idea != Run;

    public const string StartWorkbench = "Bring up the Workbench";
}
