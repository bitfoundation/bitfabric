namespace Boilerplate.Server.Web.Infrastructure.Services;

/// <summary>
/// Fetches the whole app's values saved on the App settings page from the api when this server starts, then every
/// 5 minutes. A failed fetch keeps the values it has.
/// </summary>
public partial class ServerWebAppSettingsRefresher : BackgroundService
{
    private static readonly TimeSpan interval = TimeSpan.FromMinutes(5);

    [AutoInject] private IConfiguration configuration = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private IHttpClientFactory httpClientFactory = default!;
    [AutoInject] private JsonSerializerOptions jsonSerializerOptions = default!;
    [AutoInject] private AppSettingsConfigurationProvider configurationProvider = default!;
    [AutoInject] private ILogger<ServerWebAppSettingsRefresher> logger = default!;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        // Not long: a server that can't reach the api yet starts with appsettings.json's values and fetches them later.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            await Reload(timeout.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested is false)
        {
            logger.LogWarning("The api didn't answer in time; the values saved on the App settings page are fetched again in {Interval}.", interval);
        }

        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(interval, timeProvider);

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
            var serverSideAddress = configuration[nameof(ServerWebSettings.ServerSideHttpClientBaseAddress)];
            var apiAddress = string.IsNullOrWhiteSpace(serverSideAddress) is false ? serverSideAddress : configuration.GetServerAddress();

            using var httpClient = httpClientFactory.CreateClient();
            foreach (var (name, value) in Program.GetPublicServerAddressHeaders(configuration, serverSideAddress, requestBaseUrl: null))
            {
                httpClient.DefaultRequestHeaders.Add(name, value);
            }

            var values = await httpClient.GetFromJsonAsync($"{apiAddress.TrimEnd('/')}/api/v1/AppSettings/GetClientValues",
                jsonSerializerOptions.GetTypeInfo<Dictionary<string, string?>>(),
                cancellationToken);

            configurationProvider.Set(values ?? []);
        }
        catch (Exception exp) when (exp is not OperationCanceledException || cancellationToken.IsCancellationRequested is false)
        {
            logger.LogWarning(exp, "Fetching the values saved on the App settings page from the api failed; the server keeps the ones it has.");
        }
    }
}
