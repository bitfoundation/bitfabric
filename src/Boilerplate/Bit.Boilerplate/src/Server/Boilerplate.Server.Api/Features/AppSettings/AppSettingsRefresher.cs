namespace Boilerplate.Server.Api.Features.AppSettings;

/// <summary>
/// Loads <see cref="AppSettingsStore"/> before the server takes its first request, then every 5 minutes, which is how a
/// value saved through another server or instance reaches this one. A failed load keeps the values the server has.
/// A hosted service, not a Hangfire job: Hangfire runs a job on one instance, and every instance keeps its own copy.
/// </summary>
public partial class AppSettingsRefresher : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    [AutoInject] private AppSettingsStore store = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private ILogger<AppSettingsRefresher> logger = default!;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        // Not long: a server whose database is slow or down starts with appsettings.json's values and loads them later.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            await Reload(timeout.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested is false)
        {
            logger.LogWarning("The database didn't answer in time; the values saved on the App settings page are loaded again in {Interval}.", Interval);
        }

        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await Reload(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task Reload(CancellationToken cancellationToken)
    {
        try
        {
            await store.Reload(cancellationToken);
        }
        catch (Exception exp) when (exp is not OperationCanceledException || cancellationToken.IsCancellationRequested is false)
        {
            logger.LogError(exp, "Loading the values saved on the App settings page failed; the server keeps the ones it has.");
        }
    }
}
