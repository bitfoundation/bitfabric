using System.Reflection;
using Bit.Bsync;
using Bit.BlazeDb;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Shared.Features.OfflineSync;

namespace Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

/// <summary>
/// One user's data on this device, which bit Bsync keeps in step with the server in the background:
/// <list type="bullet">
/// <item>Each class of items, such as <see cref="TodoItems"/>, is read from and saved to a bit BlazeDb database on the device,
/// online or not. A new one needs a property like that and its line in <see cref="AddCollections"/>, and is then opened, synced,
/// paused and deleted with the others.</item>
/// <item><see cref="Files"/> (<c>Bit.Bsync.Attachments</c>) keeps the files the items name. A file is uploaded in chunks before
/// the item that names it, continues where it stopped, and is downloaded on another device when that device shows it.</item>
/// </list>
/// The browser keeps them in its own storage and the native apps in files. On Blazor Server, which isn't the user's device,
/// each circuit has a folder of its own, deleted as it closes: bit BlazeDb lets one writer open a folder at a time, and a user
/// may have several tabs.
/// </summary>
public sealed class OfflineAccount : IAsyncDisposable
{
    /// <summary>
    /// On Windows and Linux every app keeps its files in one folder, so each environment's executable has a name of its own
    /// there. Android's backup rules name the other one (See data_extraction_rules.xml).
    /// </summary>
    public static readonly string RootDirectory = Path.Combine(
        AppPlatform.IsBlazorHybrid ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create) : Path.GetTempPath(),
        $"{(AppPlatform.IsWindows || AppPlatform.IsLinux ? Assembly.GetEntryAssembly()!.GetName().Name : "Boilerplate")}.OfflineData");

    private readonly string directory;
    private readonly IJSRuntime jsRuntime;
    private readonly BsyncAccountScope scope;
    private readonly BsyncCoordinator coordinator = new();
    private readonly List<IAsyncDisposable> disposables = [];
    private readonly List<Func<Task>> collectionOpeners = [];

    private bool? hasPending;
    private ServiceProvider services = default!;

    private OfflineAccount(Guid userId, BsyncAccountScope scope, IJSRuntime jsRuntime)
    {
        UserId = userId;
        this.scope = scope;
        this.jsRuntime = jsRuntime;
        directory = Path.Combine(RootDirectory, AppPlatform.IsBlazorHybrid ? scope.StorageKey : Guid.NewGuid().ToString("N"));
    }

    public Guid UserId { get; }

    public BsyncAttachments Files { get; private set; } = default!;

    public IBsyncCollection<OfflineTodoItemDto> TodoItems => GetCollection<OfflineTodoItemDto>();

    /// <summary>How sync stands for every class of items together. Each one's own is its <see cref="IBsyncCollection{TDocument}.Status"/>.</summary>
    public BsyncCoordinatorStatus Status => coordinator.Status;

    public event Func<OfflineAccount, bool, Task>? PendingChanged;

    public static async Task<OfflineAccount> Open(Guid userId, BsyncAccountScope scope, HttpClient httpClient, IAuthTokenProvider tokenProvider, IJSRuntime jsRuntime, ILoggerFactory loggerFactory, Func<Task<Guid>> getSignedInUserId)
    {
        var account = new OfflineAccount(userId, scope, jsRuntime);

        try
        {
            var bsyncHttpClient = new HttpClient(new OfflineSyncHttpHandler(userId, httpClient, tokenProvider)) { BaseAddress = httpClient.BaseAddress };

            await account.OpenFiles(bsyncHttpClient);
            await account.OpenCollections(bsyncHttpClient, loggerFactory, getSignedInUserId);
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

    /// <summary>Every item, which the collection gives a page at a time.</summary>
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

    public Task<BsyncGoalResult> Sync(TimeSpan budget, CancellationToken cancellationToken) => coordinator.SyncAsync(BsyncGoal.Complete, budget, cancellationToken: cancellationToken);

    public void RequestSync() => coordinator.RequestSync();

    public void Pause() => coordinator.Pause();

    public void Resume() => coordinator.Resume();

    /// <summary>Closes the account and deletes its data from this device.</summary>
    public async Task Delete()
    {
        if (AppPlatform.IsBrowser)
        {
            await coordinator.DeleteReplicasAsync(UserId.ToString());
            await DisposeAsync();

            await BsyncBrowserAttachments.DeleteAsync(jsRuntime, scope);
        }
        else if (AppPlatform.IsBlazorHybrid)
        {
            await DisposeAsync();
            Directory.Delete(directory, recursive: true);
        }
    }

    private void AddCollections(BsyncClientBuilder bsync)
    {
        AddCollection<OfflineTodoItemDto>(bsync, OfflineSyncRoutes.TodoItems, options => Configure(options, OfflineSyncRoutes.TodoItems,
            new BsyncDelegateConflictHandler<OfflineTodoItemDto>(OfflineTodoItemConflicts.Resolve), item => item.Photos));
    }

    private void AddCollection<TDto>(BsyncClientBuilder bsync, string name, Func<BsyncSessionOptions<TDto>, BsyncSessionOptions<TDto>> configure)
        where TDto : class, IBsyncEntity
    {
        bsync.AddCollection(name, OfflineSyncJsonContext.Default, routePrefix: OfflineSyncRoutes.Prefix, configure: configure);

        collectionOpeners.Add(OpenCollection<TDto>);
    }

    /// <summary>
    /// The <paramref name="conflictHandler"/> decides what stays when two devices changed the same item:
    /// <see cref="BsyncLastWriteWinsConflictHandler{TDocument}"/> keeps the later one.
    /// The files <paramref name="getFiles"/> finds in an item are uploaded before it (See <see cref="ReleaseFiles"/> too).
    /// </summary>
    private BsyncSessionOptions<TDto> Configure<TDto>(BsyncSessionOptions<TDto> options, string name, IBsyncConflictHandler<TDto> conflictHandler, Func<TDto, IEnumerable<BsyncBlobReference>>? getFiles = null)
        where TDto : class, IBsyncEntity
    {
        return options with
        {
            ConflictHandler = conflictHandler,
            Coordination = new(coordinator, name),
            EngineOptions = getFiles is null ? options.EngineOptions : new() { ReadyToPush = Files.ReadyToPush(getFiles) }
        };
    }

    private IBsyncCollection<TDto> GetCollection<TDto>()
        where TDto : class, IBsyncEntity
        => services.GetRequiredService<IBsyncCollection<TDto>>();

    private Task OpenCollection<TDto>()
        where TDto : class, IBsyncEntity
        => GetCollection<TDto>().QueryAsync(new() { Limit = 1 });

    private async Task OpenCollections(HttpClient httpClient, ILoggerFactory loggerFactory, Func<Task<Guid>> getSignedInUserId)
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
            else
            {
                bsync.UseBlazeDb(options => options.Directory = directory);
            }

            AddCollections(bsync);
        });

        disposables.Add(coordinator);
        services = serviceCollection.BuildServiceProvider();
        disposables.Add(services);

        coordinator.Changed += NotePending;

        foreach (var open in collectionOpeners)
        {
            await open();
        }
    }

    private void NotePending()
    {
        // One that is opening or closed doesn't count what waits in it.
        if (Status.Collections.Count < collectionOpeners.Count || Status.Collections.Values.Any(status => status.State is BsyncState.Starting or BsyncState.Stopped)) return;

        var isPending = Status.Pending > 0;
        if (hasPending == isPending) return;
        hasPending = isPending;
        _ = PendingChanged?.Invoke(this, isPending);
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
            Files = await BsyncFileAttachments.OpenAsync(Path.Combine(directory, "files"), await OpenNotes(), httpClient, options, ownsMetadata: false);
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
        Dictionary<string, Func<CancellationToken, Task<bool>>> owners = [];

        foreach (var item in (await GetTodoItems(default)).Concat((await TodoItems.GetConflictsAsync()).Select(conflict => conflict.Local)))
        {
            foreach (var photo in item.Photos)
            {
                owners[photo.Id] = async cancellationToken => await TodoItems.GetItemStatusAsync(item.Id, cancellationToken) is { State: BsyncItemState.Synced };
            }
        }

        string? lastFile = null;

        do
        {
            lastFile = (await Files.MaintainPinsAsync(async (fileId, cancellationToken) =>
                owners.TryGetValue(fileId, out var isOwnerSynced) && await isOwnerSynced(cancellationToken) is false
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
