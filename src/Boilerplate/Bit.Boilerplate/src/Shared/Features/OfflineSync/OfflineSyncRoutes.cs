namespace Boilerplate.Shared.Features.OfflineSync;

/// <summary>
/// Where the devices sync. One name per synced collection, and one address for the files that go with their items.
/// </summary>
public static class OfflineSyncRoutes
{
    public const string Prefix = "api/v1/sync";

    public const string Files = $"{Prefix}/files";

    public const string TodoItems = "todo-items";
}
