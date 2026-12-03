namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>Where the Workbench's public link stands, from the user asking for it to the agent stopping its bit share.</summary>
public enum WorkbenchShareStatus
{
    /// <summary>Asked for, and no agent has taken it yet.</summary>
    Requested,
    /// <summary>An agent took it and is starting bit share.</summary>
    Preparing,
    Ready,
    Failed,
    /// <summary>The user stopped it, and the agent that made it stops its bit share.</summary>
    Stopping
}
