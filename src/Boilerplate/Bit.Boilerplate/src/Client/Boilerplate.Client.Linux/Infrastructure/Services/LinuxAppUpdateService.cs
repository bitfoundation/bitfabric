// [mirror] Velopack updates of the desktop apps - keep in sync with:
// - src/Client/Boilerplate.Client.Windows/Infrastructure/Services/WindowsAppUpdateService.cs

using Velopack;
using Boilerplate.Client.Maui;

namespace Boilerplate.Client.Linux.Infrastructure.Services;

public partial class LinuxAppUpdateService : IAppUpdateService
{
    [AutoInject] private ClientMauiSettings settings = default!;
    [AutoInject] private ILogger<LinuxAppUpdateService> logger = default!;
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;

    /// <summary>
    /// Velopack runs one update at a time and fails any other on its lock file, so a <see cref="ForceUpdate"/> during
    /// the update Program.cs starts at launch waits for it instead. Static, since the service is scoped.
    /// </summary>
    private static readonly SemaphoreSlim updateLock = new(1, 1);

    public async Task ForceUpdate()
    {
        var linuxUpdateSettings = settings.LinuxUpdate;
        if (string.IsNullOrWhiteSpace(linuxUpdateSettings?.FilesUrl))
            throw new DomainLogicException(localizer[nameof(AppStrings.AppUpdatesNotSetUp)]);
        linuxUpdateSettings.AutoReload = true; // Force update to reload the app after update
        await Update();
        // A newer release would have ended the app by now.
        throw new DomainLogicException(localizer[nameof(AppStrings.NoNewerAppVersion)]);
    }

    public async Task Update()
    {
        var linuxUpdateSettings = settings.LinuxUpdate;
        if (string.IsNullOrWhiteSpace(linuxUpdateSettings?.FilesUrl))
        {
            logger.LogWarning("No update feed is configured (LinuxUpdate.FilesUrl), so the update request did nothing.");
            return;
        }

        await updateLock.WaitAsync();

        try
        {
            var updateManager = new UpdateManager(linuxUpdateSettings.FilesUrl);
            var updateInfo = await updateManager.CheckForUpdatesAsync();
            if (updateInfo is null)
            {
                logger.LogInformation("No newer release is available at {FilesUrl}.", linuxUpdateSettings.FilesUrl);
                return;
            }

            await updateManager.DownloadUpdatesAsync(updateInfo);
            if (linuxUpdateSettings.AutoReload)
            {
                updateManager.ApplyUpdatesAndRestart(updateInfo);
            }
        }
        finally
        {
            updateLock.Release();
        }
    }
}
