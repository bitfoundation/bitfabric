namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// The agents heard from on the review. Kept in memory only: an agent that is still there calls again within a minute of a
/// restart, and a sign of life written into the document for each call would make it grow for as long as one waits.
/// </summary>
public sealed class WorkbenchReviewPresence
{
    // Several chats share their agent's name, so each is told apart by the pages it hears too.
    private readonly ConcurrentDictionary<(string Name, string? Pages), WorkbenchReviewAgentInfo> agents = [];

    /// <summary>Raised when an agent comes or does something, not when one goes: that is a matter of time, which the session watches.</summary>
    public event Action? Changed;

    /// <summary>The agents that are online.</summary>
    public WorkbenchReviewAgentInfo[] Agents => [.. agents.Values.Where(agent => agent.IsActive).OrderBy(agent => agent.Name, StringComparer.Ordinal)];

    /// <summary>An agent waits for the comments of these pages, or of every page; the comment it works on meanwhile stays.</summary>
    public void Listens(string name, IReadOnlySet<string>? pages)
    {
        var seen = agents.GetValueOrDefault(KeyOf(name, pages));

        agents[KeyOf(name, pages)] = new(name, pages, seen?.ThreadId, DateTimeOffset.UtcNow);

        // A comment it took was recorded under that comment's page alone, and work on it often takes longer than an agent counts as online.
        foreach (var (key, agent) in agents)
        {
            if (agent.ThreadId is not null && agent.Name == name && agent.Pages?.All(page => pages?.Contains(page) is not false) is true)
            {
                agents[key] = agent with { At = DateTimeOffset.UtcNow };
            }
        }

        if (seen is not { IsActive: true })
        {
            Changed?.Invoke();
        }
    }

    /// <summary>An agent did something, like taking a comment or finishing it.</summary>
    public void Record(WorkbenchReviewAgentInfo agent)
    {
        agents[KeyOf(agent.Name, agent.Pages)] = agent;
        Changed?.Invoke();
    }

    private static (string, string?) KeyOf(string name, IReadOnlySet<string>? pages) => (name, pages is null ? null : string.Join(',', pages.Order(StringComparer.Ordinal)));
}
