namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>Updates nothing: a view is never an installed app that falls behind.</summary>
public class WorkbenchAppUpdateService : IAppUpdateService
{
    public Task ForceUpdate() => Task.CompletedTask;
}
