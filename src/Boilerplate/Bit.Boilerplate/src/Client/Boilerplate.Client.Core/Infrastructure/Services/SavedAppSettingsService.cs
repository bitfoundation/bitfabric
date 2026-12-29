using Boilerplate.Shared.Features.AppSettings;

namespace Boilerplate.Client.Core.Infrastructure.Services;

/// <summary>
/// The whole app's values saved on the App settings page, on a device: the app starts with the ones it stored at its
/// last start, without waiting on the network (See <see cref="Load"/>), and fetches them again for its next start
/// (See <see cref="Refresh"/>).
/// </summary>
public partial class SavedAppSettingsService
{
    public const string StorageKey = "AppSettings";

    /// <summary>When <see cref="Refresh"/> last stored them, so a start page a service worker kept since before doesn't bring its older ones back.</summary>
    public const string FetchedOnStorageKey = "AppSettingsFetchedOn";

    [AutoInject] private IStorageService storageService = default!;
    [AutoInject] private IAppSettingsController appSettingsController = default!;
    [AutoInject] private ILogger<SavedAppSettingsService> logger = default!;

    /// <summary>Applies the values <see cref="Refresh"/> stored, if any, before anything reads the app's settings.</summary>
    public static void Load(AppSettingsConfigurationProvider provider, Func<string?> readStoredValues)
    {
        try
        {
            var storedValues = readStoredValues();

            if (string.IsNullOrEmpty(storedValues))
                return;

            provider.Set(JsonSerializer.Deserialize(storedValues, AppJsonContext.Default.DictionaryStringString) ?? []);
        }
        catch (Exception exp)
        {
            // Whatever failed, the app still starts, with its built-in values, and the next refresh stores new ones.
            System.Console.Error.WriteLine(exp);
        }
    }

    public async Task Refresh(CancellationToken cancellationToken)
    {
        try
        {
            var values = await appSettingsController.GetClientValues(cancellationToken);

            await storageService.SetItem(StorageKey, JsonSerializer.Serialize(values, AppJsonContext.Default.DictionaryStringString));
            await storageService.SetItem(FetchedOnStorageKey, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            // Offline, say: the stored values stay until a later start reaches the server.
            logger.LogInformation(exp, "Fetching the values saved on the App settings page failed.");
        }
    }
}
