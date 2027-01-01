//-:cnd:noEmit
#if Android || iOS || Mac
using Bit.Bsync;
using Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

namespace Boilerplate.Client.Maui.Infrastructure.Services;

/// <summary>
/// Uploads what was changed offline without waiting for the user to open the app again: once the device is online, Android's
/// WorkManager or Apple's BGTaskScheduler starts the app in the background for it. The system decides when, or whether, it does,
/// so an app that is opened syncs by itself too (See AppClientCoordinator).
/// </summary>
/// <remarks>
/// One job for the whole device, which syncs whoever is signed in when it runs. <see cref="OfflineDb"/> notes whether there is
/// anything to sync, so the job keeps no notes of its own.
/// </remarks>
public sealed class OfflineBackgroundSync(IServiceProvider services, ILogger<OfflineBackgroundSync> logger) : IBsyncBackgroundAccountScope
{
    private static readonly BsyncBackgroundWorkRequest job = new(new("Boilerplate", "Device", "BackgroundSync"), Priority: 0, new(RequiresNetwork: true));

#if Android
    private readonly BsyncWorkManagerScheduler scheduler = new(global::Android.App.Application.Context);
#else
    // The same name is in Info.plist's BGTaskSchedulerPermittedIdentifiers
    private readonly BsyncProcessingTaskScheduler scheduler = new("Boilerplate.OfflineSync");
#endif

    private bool isInForeground;

    // Created on first use, so the app's start doesn't wait for it
    private OfflineDb OfflineDb => services.GetRequiredService<OfflineDb>();

    public BsyncAccountScope Account => job.Account;

    public BsyncBackgroundWorkDispatcher Dispatcher { get; } = new(new BsyncInMemoryOrchestrationStore());

    /// <summary>Has to run each time the app's process starts, before the app's launch ends.</summary>
    public void Start()
    {
        BsyncBackgroundSyncRuntime.Current = new(Open, async _ => [Account.StorageKey]);
#if iOS || Mac
        scheduler.Register();

        // Kept out of Apple's backups too (See data_extraction_rules.xml).
        using var offlineData = Foundation.NSUrl.CreateFileUrl(Directory.CreateDirectory(OfflineAccount.RootDirectory).FullName, isDir: true);
        offlineData.SetResource(Foundation.NSUrl.IsExcludedFromBackupKey, Foundation.NSNumber.FromBoolean(true));
#endif
    }

    public void Follow(Window window)
    {
        window.Created += (_, _) => EnterForeground();
        window.Resumed += (_, _) => EnterForeground();
        window.Stopped += (_, _) => _ = LeaveForeground();
    }

    public async Task<BsyncBackgroundWorkOutcome> ExecuteAsync(CancellationToken cancellationToken)
    {
        OfflineDb.Resume();

        try
        {
            return await OfflineDb.SyncPendingChanges(TimeSpan.FromSeconds(20), cancellationToken)
                ? BsyncBackgroundWorkOutcome.Completed
                : BsyncBackgroundWorkOutcome.RemainingWork;
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            logger.LogWarning(exp, "Background sync failed, the system will try it again later.");
            return BsyncBackgroundWorkOutcome.RemainingWork;
        }
        finally
        {
            if (isInForeground is false)
            {
                OfflineDb.Pause();
            }
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task<IBsyncBackgroundAccountScope?> Open(string storageKey, CancellationToken cancellationToken)
    {
        await Dispatcher.RequestAsync(job, new RunningNow(), cancellationToken);

        return this;
    }

    private void EnterForeground()
    {
        if (isInForeground) return;

        isInForeground = true;
        OfflineDb.Resume();
    }

    private async Task LeaveForeground()
    {
        isInForeground = false;

        try
        {
            OfflineDb.Pause();

            if (await OfflineDb.HasPendingChanges())
            {
                await scheduler.ScheduleAsync(job);
            }
        }
        catch (Exception exp)
        {
            logger.LogWarning(exp, "Failed to ask for a background sync. The app syncs the next time it's opened.");
        }
    }

    private sealed class RunningNow : IBsyncBackgroundWorkScheduler
    {
        public BsyncBackgroundCapabilities Capabilities { get; } = new(true, true, true);

        public Task<BsyncBackgroundWorkOutcome> ScheduleAsync(BsyncBackgroundWorkRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(BsyncBackgroundWorkOutcome.DeferredByHost);
    }
}
#endif
