//+:cnd:noEmit
using Bit.Bsync;
using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

/// <summary>
/// Opens the signed-in user's data on this device (See <see cref="OfflineAccount"/>) and closes it as soon as someone else
/// signs in. Every user of the device has data of their own, and it waits there, unsynced changes included, for their next sign-in.
/// </summary>
/// <remarks>
/// The web app downloads bit Bsync and bit BlazeDb the first time they're needed. Loading a method loads the types it names, so
/// what runs before <see cref="LoadAssemblies"/> names none of theirs. The router looks at every class as the app starts, so
/// none of this project derives from one of theirs, implements one or has one as a generic constraint. The compiler makes such
/// a class of a lambda or an <c>async</c> method, so a generic method with a constraint like that has none and isn't one.
/// </remarks>
public partial class OfflineDb : IAsyncDisposable
{
    private static readonly string[] assemblies =
    [
        "Bit.Bsync.wasm",
        "Bit.Bsync.Blazor.wasm",
        "Bit.Bsync.Attachments.wasm",
        "Bit.Bsync.Attachments.Browser.wasm",
        "Bit.Bsync.Storage.BlazeDb.wasm",
        "Bit.Bsync.Storage.IndexedDb.wasm",
        "Bit.BlazeDb.wasm"
    ];

    [AutoInject] private HttpClient httpClient = default!;
    [AutoInject] private IndexedDb indexedDb = default!;
    [AutoInject] private IJSRuntime jsRuntime = default!;
    [AutoInject] private AuthManager authManager = default!;
    [AutoInject] private PubSubService pubSubService = default!;
    [AutoInject] private IAuthTokenProvider tokenProvider = default!;
    [AutoInject] private ILogger<OfflineDb> logger = default!;
    [AutoInject] private ILoggerFactory loggerFactory = default!;
    [AutoInject] private IStorageService storageService = default!;
    [AutoInject] private LazyAssemblyLoader lazyAssemblyLoader = default!;
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;
    [AutoInject] private OriginPrivateFileSystem originPrivateFileSystem = default!;

    private bool? isOnline;
    private Task? loading;
    private OfflineAccount? account;
    private Action? unsubscribeOnlineChanged;
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task<OfflineAccount> Open(CancellationToken cancellationToken = default)
    {
        await LoadAssemblies();

        return await OpenAccount(cancellationToken);
    }

    private async Task<OfflineAccount> OpenAccount(CancellationToken cancellationToken)
    {
        var userId = await GetSignedInUserId();

        await gate.WaitAsync(cancellationToken);

        try
        {
            if (account?.UserId == userId)
                return account;

            await CloseAccount();

            account = await OfflineAccount.Open(userId, GetScope(userId), CreateHttpClient(userId), jsRuntime, loggerFactory, GetSignedInUserId);

            account.PendingChanged += SavePending;
            authManager.AuthenticationStateChanged += AuthenticationStateChanged;
            unsubscribeOnlineChanged = pubSubService.Subscribe(ClientAppMessages.IS_ONLINE_CHANGED, async payload =>
            {
                var isBackOnline = isOnline is false && payload is true;
                isOnline = payload as bool?;

                if (isBackOnline)
                {
                    account?.RequestSync();
                }
            });

            return account;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Syncs what the signed-in user changed offline, without waiting for them to open the page.</summary>
    /// <returns>False when some changes still wait for the server. One that waits for the user's decision doesn't count.</returns>
    public async Task<bool> SyncPendingChanges(TimeSpan budget, CancellationToken cancellationToken = default)
    {
        if (await HasPendingChanges() is false) return true;

        await LoadAssemblies();

        return await SyncAccount(budget, cancellationToken);
    }

    private async Task<bool> SyncAccount(TimeSpan budget, CancellationToken cancellationToken)
    {
        var syncingAccount = await OpenAccount(cancellationToken);

        var result = await syncingAccount.Sync(budget, cancellationToken);

        return result.Reached || syncingAccount.Status.Pending <= syncingAccount.Status.Conflicts + syncingAccount.Status.Rejected;
    }

    /// <summary>Whether this device has changes of the signed-in user that the server doesn't have yet.</summary>
    public async Task<bool> HasPendingChanges()
    {
        var user = (await authManager.GetAuthenticationStateAsync()).User;

        return user.IsAuthenticated() && await storageService.GetItem(PendingKey(user.GetUserId())) is not null;
    }

    /// <summary>Stops syncing in the background, until <see cref="Resume"/>. What the user changes is still saved on the device.</summary>
    public void Pause() => account?.Pause();

    public void Resume() => account?.Resume();

    /// <summary>Deletes what this device keeps of the user, signed in or not, changes that were never synced included.</summary>
    public async Task DeleteAccount(Guid userId)
    {
        await LoadAssemblies();

        await DeleteAccountData(userId);
    }

    private async Task DeleteAccountData(Guid userId)
    {
        await gate.WaitAsync();

        try
        {
            if (account?.UserId == userId)
            {
                await account.Delete();
                await CloseAccount();
            }
            else
            {
                var closedAccount = await OfflineAccount.Open(userId, GetScope(userId), CreateHttpClient(userId), jsRuntime, loggerFactory, () => Task.FromResult(userId));
                await closedAccount.Delete();
            }

            await storageService.RemoveItem(PendingKey(userId));
            //#if (multitenant == true)
            await storageService.RemoveItem(OfflineSyncHttpHandler.TenantKey(userId));
            //#endif
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Deletes what this device keeps of every user.</summary>
    public async Task DeleteAll()
    {
        await gate.WaitAsync();

        try
        {
            if (account is not null)
            {
                await CloseAccount();
            }

            if (AppPlatform.IsBrowser)
            {
                await originPrivateFileSystem.Clear();

                foreach (var database in await indexedDb.Databases())
                {
                    if (database.Name.Contains("bsync", StringComparison.Ordinal))
                    {
                        await indexedDb.DeleteDatabase(database.Name);
                    }
                }
            }
            else if (AppPlatform.IsBlazorHybrid)
            {
                DeleteRootDirectory();
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private static void DeleteRootDirectory()
    {
        if (Directory.Exists(OfflineAccount.RootDirectory))
        {
            Directory.Delete(OfflineAccount.RootDirectory, recursive: true);
        }
    }

    /// <summary>One load for every caller: a second one beside it would return before the assemblies are there.</summary>
    public Task LoadAssemblies()
    {
        if (AppPlatform.IsBrowser is false || AppPlatform.IsAot) return Task.CompletedTask;

        if (loading is null or { IsFaulted: true } or { IsCanceled: true })
        {
            loading = lazyAssemblyLoader.LoadAssembliesAsync(assemblies);
        }

        return loading;
    }

    private BsyncAccountScope GetScope(Guid userId) => new("Boilerplate", httpClient.BaseAddress!.ToString(), userId.ToString());

    private HttpClient CreateHttpClient(Guid userId)
    {
        var handler = new OfflineSyncHttpHandler(userId, httpClient, tokenProvider
            //#if (multitenant == true)
            , storageService
            //#endif
            );

        return new(handler) { BaseAddress = httpClient.BaseAddress };
    }

    private static string PendingKey(Guid userId) => $"offline_changes_{userId}";

    private async Task<Guid> GetSignedInUserId()
    {
        var user = (await authManager.GetAuthenticationStateAsync()).User;

        return user.IsAuthenticated() ? user.GetUserId() : throw new UnauthorizedException(localizer[nameof(AppStrings.YouNeedToSignIn)]);
    }

    private async Task SavePending(OfflineAccount changedAccount, bool hasPending)
    {
        try
        {
            if (hasPending)
            {
                await storageService.SetItem(PendingKey(changedAccount.UserId), "true");
            }
            else
            {
                await storageService.RemoveItem(PendingKey(changedAccount.UserId));
            }
        }
        catch (Exception exp)
        {
            logger.LogWarning(exp, "Failed to note whether the offline data has pending changes.");
        }
    }

    private async void AuthenticationStateChanged(Task<AuthenticationState> task)
    {
        try
        {
            var user = (await task).User;

            if (user.IsAuthenticated() && user.GetUserId() == account?.UserId)
            {
                //#if (multitenant == true)
                account.RequestSync(); // It may have waited for this tenant (See OfflineSyncHttpHandler).
                //#endif
                return;
            }

            await gate.WaitAsync();

            try
            {
                await CloseAccount();
            }
            finally
            {
                gate.Release();
            }
        }
        catch (Exception exp)
        {
            logger.LogWarning(exp, "Failed to close the offline data of the user who signed out.");
        }
    }

    private async Task CloseAccount()
    {
        if (account is null) return;

        var closingAccount = account;
        account = null;

        closingAccount.PendingChanged -= SavePending;
        authManager.AuthenticationStateChanged -= AuthenticationStateChanged;
        unsubscribeOnlineChanged?.Invoke();

        await closingAccount.DisposeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await CloseAccount();
        }
        catch (JSDisconnectedException) { }

        gate.Dispose();
    }
}
