namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>Leaves the prompt to the browser, as the web app does: a view runs in one.</summary>
public class WorkbenchPermissionService : IPermissionService
{
    public Task<bool> RequestMicrophonePermission() => Task.FromResult(true);
}
