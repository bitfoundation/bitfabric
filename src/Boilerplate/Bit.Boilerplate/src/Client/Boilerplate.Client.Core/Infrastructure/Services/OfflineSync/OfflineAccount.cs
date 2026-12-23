using Bit.Bsync;
using Bit.BlazeDb;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Shared.Features.OfflineSync;

namespace Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

/// <summary>
/// One user's data on this device, which bit Bsync keeps in step with the server in the background:
/// <list type="bullet">
/// <item><see cref="TodoItems"/> are read from and saved to a bit BlazeDb database on the device, online or not.</item>
/// <item><see cref="Files"/> (<c>Bit.Bsync.Attachments</c>) keeps the files the items name. A file is uploaded in chunks before
/// the item that names it, continues where it stopped, and is downloaded on another device when that device shows it.</item>
/// </list>
/// The browser keeps them in its own storage and the native apps in files. On Blazor Server, where the server's memory isn't
/// the user's device, they last as long as the circuit.
/// </summary>
public sealed class OfflineAccount : IAsyncDisposable
{
    public static readonly string RootDirectory = AppPlatform.IsBlazorHybrid
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "Boilerplate.OfflineData")
        : Path.Combine(Path.GetTempPath(), "Boilerplate.OfflineData");

    private readonly string directory;
    private readonly IJSRuntime jsRuntime;
    private readonly BsyncAccountScope scope;
    private readonly List<IAsyncDisposable> disposables = [];

    private bool? hasPending;
    private ServiceProvider services = default!;
    private BsyncSession<OfflineTodoItemDto> session = default!;

    private OfflineAccount(Guid userId, BsyncAccountScope scope, IJSRuntime jsRuntime)
    {
        UserId = userId;
        this.scope = scope;
        this.jsRuntime = jsRuntime;
        directory = Path.Combine(RootDirectory, AppPlatform.IsBlazorHybrid ? scope.StorageKey : Guid.NewGuid().ToString("N"));
    }

    public Guid UserId { get; }

    public BsyncAttachments Files { get; private set; } = default!;

    public IBsyncCollection<OfflineTodoItemDto> TodoItems { get; private set; } = default!;

    public event Func<OfflineAccount, bool, Task>? PendingChanged;

    public static async Task<OfflineAccount> Open(Guid userId, BsyncAccountScope scope, HttpClient httpClient, IJSRuntime jsRuntime, ILoggerFactory loggerFactory, Func<Task<Guid>> getSignedInUserId)
    {
        var account = new OfflineAccount(userId, scope, jsRuntime);

        try
        {
            var bsyncHttpClient = new HttpClient(new OfflineSyncHttpHandler(httpClient)) { BaseAddress = httpClient.BaseAddress };

            await account.OpenFiles(bsyncHttpClient);
            await account.OpenItems(bsyncHttpClient, loggerFactory, getSignedInUserId);
        }
        catch
        {
            await account.DisposeAsync();
            throw;
        }

        try
        {
            await account.ReleaseFiles();
        }
        catch (Exception exp)
        {
            loggerFactory.CreateLogger<OfflineAccount>().LogWarning(exp, "Failed to release the files this device no longer has to keep.");
        }

        return account;
    }

    public async Task<List<OfflineTodoItemDto>> GetTodoItems(CancellationToken cancellationToken)
    {
        List<OfflineTodoItemDto> items = [];

        while (true)
        {
            var page = await TodoItems.QueryAsync(new() { Skip = items.Count, Limit = BsyncQuery<OfflineTodoItemDto>.MaxLimit }, cancellationToken);
            items.AddRange(page);
            if (page.Count < BsyncQuery<OfflineTodoItemDto>.MaxLimit) return items;
        }
    }

    /// <summary>The content of a file, downloaded first when this device doesn't have it. Null when it can't be downloaded now.</summary>
    public async Task<byte[]?> ReadFile(BsyncBlobReference file, CancellationToken cancellationToken)
    {
        try
        {
            await Files.EnsureLocalAsync(file, cancellationToken);
        }
        catch (IOException)
        {
            return null;
        }

        await using var stream = await Files.OpenAsync(file, cancellationToken);

        if (stream is null)
            return null;

        var content = new byte[file.Size];
        await stream.ReadExactlyAsync(content, cancellationToken);
        return content;
    }

    public void RequestSync() => session.RequestSync();

    public void Pause() => session.Pause();

    public void Resume() => session.Resume();

    /// <summary>Closes the account and deletes its data from this device.</summary>
    public async Task Delete()
    {
        if (AppPlatform.IsBrowser)
        {
            await session.DeleteReplicaAsync(UserId.ToString());
            await DisposeAsync();

            await using var notes = await BsyncIndexedDbOrchestrationStore.OpenAsync(jsRuntime, scope);
            await notes.DeleteAllAsync();
            await BsyncBrowserBlobStore.DeleteAllAsync(jsRuntime, $"bsync-blobs-{scope.StorageKey}");
        }
        else if (AppPlatform.IsBlazorHybrid)
        {
            await DisposeAsync();
            Directory.Delete(directory, recursive: true);
        }
    }

    private async Task OpenItems(HttpClient httpClient, ILoggerFactory loggerFactory, Func<Task<Guid>> getSignedInUserId)
    {
        // Bsync's services are singletons, while on Blazor Server every user has their own circuit in the same process.
        var serviceCollection = new ServiceCollection();
        serviceCollection.AddSingleton(jsRuntime);
        serviceCollection.AddSingleton(loggerFactory);
        serviceCollection.AddLogging();

        serviceCollection.AddBitBsyncServices(bsync =>
        {
            bsync.UseHttp(httpClient.BaseAddress!, _ => httpClient)
                 .UseAccount(async (_, _) => (await getSignedInUserId()).ToString());

            if (AppPlatform.IsBrowser)
            {
                bsync.UseBlazeDb(options => options.MultiTab = true).UseBrowserLifecycle();
            }
            else if (AppPlatform.IsBlazorHybrid)
            {
                bsync.UseBlazeDb(options => options.Directory = directory);
            }
            else
            {
                bsync.UseInMemory();
            }

            bsync.AddCollection<OfflineTodoItemDto>(OfflineSyncRoutes.TodoItems, OfflineSyncJsonContext.Default, routePrefix: OfflineSyncRoutes.Prefix, configure: options => options with
            {
                ConflictHandler = new BsyncDelegateConflictHandler<OfflineTodoItemDto>(OfflineTodoItemConflicts.Resolve),
                EngineOptions = new() { ReadyToPush = Files.ReadyToPush<OfflineTodoItemDto>(item => item.Photos) }
            });
        });

        services = serviceCollection.BuildServiceProvider();
        disposables.Add(services);

        session = services.GetRequiredService<BsyncSession<OfflineTodoItemDto>>();
        TodoItems = services.GetRequiredService<IBsyncCollection<OfflineTodoItemDto>>();

        await TodoItems.QueryAsync(new() { Limit = 1 }); // Opens the database.

        TodoItems.Subscribe(() =>
        {
            var isPending = TodoItems.Status.Pending > 0;
            if (hasPending == isPending) return;
            hasPending = isPending;
            _ = PendingChanged?.Invoke(this, isPending);
        });
    }

    private async Task OpenFiles(HttpClient httpClient)
    {
        var options = new BsyncAttachmentOptions { Transfer = new() { BasePath = OfflineSyncRoutes.Files } };

        if (AppPlatform.IsBrowser)
        {
            Files = await BsyncBrowserAttachments.OpenAsync(jsRuntime, scope, httpClient, options);
        }
        else
        {
            var notes = AppPlatform.IsBlazorHybrid ? await OpenNotes() : new BsyncInMemoryOrchestrationStore();
            Files = await BsyncFileAttachments.OpenAsync(Path.Combine(directory, "files"), notes, httpClient, options, ownsMetadata: false);
        }

        disposables.Add(Files);
    }

    private async Task<IBsyncOrchestrationStore> OpenNotes()
    {
        var storage = new BlazeDbFileStorage(Path.Combine(directory, "notes"));
        disposables.Add(new Closing(storage.Dispose));

        var database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage }.AddBsyncOrchestrationTables());
        disposables.Add(database);

        return await BsyncBlazeDbOrchestrationStore.OpenAsync(database, scope);
    }

    /// <summary>
    /// Lets the device drop a file it may download again, once space is needed: one the server has, or one that belongs to no
    /// item because it was removed from it, or the app was closed before the item was saved.
    /// </summary>
    private async Task ReleaseFiles()
    {
        Dictionary<string, string> itemIds = [];

        foreach (var item in (await GetTodoItems(default)).Concat((await TodoItems.GetConflictsAsync()).Select(conflict => conflict.Local)))
        {
            item.Photos.ForEach(photo => itemIds[photo.Id] = item.Id);
        }

        string? lastFile = null;

        do
        {
            lastFile = (await Files.MaintainPinsAsync(async (fileId, cancellationToken) =>
                itemIds.TryGetValue(fileId, out var itemId) && await TodoItems.GetItemStatusAsync(itemId, cancellationToken) is not { State: BsyncItemState.Synced }
                    ? BsyncBlobOwnerResolution.Live
                    : BsyncBlobOwnerResolution.Released, budget: TimeSpan.FromSeconds(30), lastFile, recordLimit: 100)).Continuation;
        } while (lastFile is not null);
    }

    public async ValueTask DisposeAsync()
    {
        for (var i = disposables.Count - 1; i >= 0; i--)
        {
            await disposables[i].DisposeAsync();
        }

        disposables.Clear();

        if (AppPlatform.IsBlazorHybridOrBrowser is false && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class Closing(Action close) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            close();
            return ValueTask.CompletedTask;
        }
    }
}
