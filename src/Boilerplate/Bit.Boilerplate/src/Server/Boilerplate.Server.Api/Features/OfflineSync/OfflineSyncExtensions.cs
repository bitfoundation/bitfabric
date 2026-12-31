//+:cnd:noEmit
using System.Data.Common;
using Bit.Bsync;
using FluentStorage.Storage;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Shared.Features.OfflineSync;
using Boilerplate.Server.Api.Features.Todo;

namespace Boilerplate.Server.Api.Features.OfflineSync;

/// <summary>
/// The server side of the offline database: what the devices of a user push and pull, and the files that go with it.
/// Each user is a scope of their own, so a device only ever reaches what its user owns.
/// </summary>
public static class OfflineSyncExtensions
{
    public static IServiceCollection AddOfflineSync(this IServiceCollection services)
    {
        Func<AppDbContext> createDbContext = default!;

        services.AddBitBsyncServerServices(bsync => bsync
            .UseEntityFrameworkCore<AppDbContext>(sp => createDbContext = GetDbContextFactory(sp.GetRequiredService<DbContextOptions<AppDbContext>>()))
            //#if (database == "PostgreSQL")
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            // Tells the devices connected to the app's other servers at once.
            .UsePostgreSqlCommitHints(sp => sp.GetRequiredService<Npgsql.NpgsqlDataSource>())
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            .AddUserItems<OfflineTodoItemDto, TodoItem>(OfflineSyncRoutes.TodoItems, AppFeatures.Todo.Todo_Manage_Self, UseConnection,
                item => item.UserId, (item, userId) => item.UserId = userId,
                items => items with { WriteHandler = new OfflineTodoItemPhotosWriteHandler(items.WriteHandler!, UseConnection) }));

        services.AddSingleton<SyncedFilesAccess>();
        services.AddSingleton<IBsyncBlobStore>(sp =>
        {
            // Only a project with SQLite or local files has the volume, and the container's user can't write next to the app.
            return new SyncedFilesStore(sp.GetRequiredService<IStore>(),
                uploadsInProgressFolder: Path.Combine(Directory.Exists("/container_volume") ? "/container_volume/App_Data" : Path.GetTempPath(), "offline-sync-uploads"));
        });

        services.AddScoped<OfflineSyncRetentionJobRunner>();

        return services;

        AppDbContext UseConnection(DbConnection connection)
        {
            var dbContext = createDbContext();
            dbContext.Database.SetDbConnection(connection);
            return dbContext;
        }
    }

    /// <summary>
    /// Syncs a class of items each user has of their own, and saves them in the table of <typeparamref name="TEntity"/>.
    /// Properties of the same name and type are copied, and the attributes of <typeparamref name="TDto"/> are checked first.
    /// A user without the <paramref name="feature"/> gets no items, and what their devices send is refused.
    /// What the server itself changes in an item has to be published to the devices too: the
    /// <see cref="IBsyncAuthority{TDocument}"/> is their <see cref="IBsyncPublisher{TDocument}"/>.
    /// </summary>
    private static BsyncServerBuilder AddUserItems<TDto, TEntity>(this BsyncServerBuilder bsync,
        string name,
        string feature,
        Func<DbConnection, AppDbContext> createDbContext,
        Func<TEntity, Guid> getUserId,
        Action<TEntity, Guid> setUserId,
        Func<BsyncServerCollection<TDto>, BsyncServerCollection<TDto>>? configure = null)
        where TDto : class, IBsyncEntity, new()
        where TEntity : class, new()
    {
        return bsync.AddCollection<TDto>(name, OfflineSyncJsonContext.Default, configure: items =>
        {
            items = items.WithEntityFramework(createDbContext, new BsyncEntitySet<TDto, TEntity>
            {
                GuidFormat = "D",
                ScopeOf = entity => getUserId(entity).ToString(),
                AssignScope = (entity, scope) => setUserId(entity, Guid.Parse(scope))
            });

            items = items with
            {
                Readers = _ => [feature],
                PrincipalKey = GetReader,
                ScopeFingerprint = GetReader, // A device whose user gets or loses the feature starts over.
                CanWrite = (caller, _, _) => caller.Principal.HasFeature(feature),
                Validator = (_, operation, _) => IsValid(operation.Document) ? null : BsyncPushErrorCodes.Invalid,
                WriteHandler = new DeletedItemsWriteHandler<TDto>(items.WriteHandler!)
            };

            return configure is null ? items : configure(items);
        });

        string GetReader(BsyncCallContext caller) => caller.Principal.HasFeature(feature) ? feature : "none";
    }

    private static bool IsValid(IBsyncEntity item)
    {
        return item.Deleted || Validator.TryValidateObject(item, new ValidationContext(item), validationResults: null, validateAllProperties: true);
    }

    /// <summary>The sync's contexts share one connection and transaction, so they aren't pooled ones, which would keep it.</summary>
    private static Func<AppDbContext> GetDbContextFactory(DbContextOptions<AppDbContext> options) => () => new AppDbContext(options);

    public static IEndpointRouteBuilder MapOfflineSync(this IEndpointRouteBuilder app)
    {
        BsyncEndpointOptions options = default!;
        var filesAccess = app.ServiceProvider.GetRequiredService<SyncedFilesAccess>();

        app.MapBitBsync(schemas => options = new()
        {
            SupportedSchemas = schemas,
            ResolveScope = httpContext => httpContext.User.GetUserId().ToString()
        }, OfflineSyncRoutes.Prefix)
            .RequireAuthorization(AuthPolicies.PRIVILEGED_ACCESS) // Each class of items asks for a feature of its own.
            .ExcludeFromDescription();

        app.MapBitBsyncBlobs(app.ServiceProvider.GetRequiredService<IBsyncBlobStore>(), filesAccess, options, new()
        {
            RequireProtocolHeader = true,
            MaxSize = OfflineTodoItemDto.MaxPhotoSizeBytes,
            MaxPartialBytesPerScope = OfflineTodoItemDto.MaxPhotosCount * OfflineTodoItemDto.MaxPhotoSizeBytes, // They wait on the server's own disk, and count in no quota.
            AuthorizeUploadAsync = (caller, _, size, cancellationToken) => filesAccess.HasRoomAsync(caller, size, cancellationToken)
        }, OfflineSyncRoutes.Files)
            .RequireAuthorization(AuthPolicies.PRIVILEGED_ACCESS, AppFeatures.Todo.Todo_Manage_Self)
            .ExcludeFromDescription();

        return app;
    }

    /// <summary>
    /// Makes every device compare what it has with the server again, once after the database was restored from a backup:
    /// until then they say that they are synced, though the server lost what came after the backup.
    /// </summary>
    public static async Task BeginNewSyncEpoch(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        // Above every version the lost changes had, as those count up by one.
        var versionFloor = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        foreach (var items in services.GetServices<IBsyncRetentionTarget>().Cast<IBsyncAdministration>())
        {
            await items.BeginNewEpochAsync(versionFloor, cancellationToken);
        }
    }

    /// <summary>Keeps only the id of a deleted item: the user's other devices need no more to delete it.</summary>
    private sealed class DeletedItemsWriteHandler<TDto>(IBsyncWriteHandler<TDto> itemsHandler) : IBsyncWriteHandler<TDto>
        where TDto : class, IBsyncEntity, new()
    {
        public async ValueTask<BsyncWriteDecision<TDto>> HandleAsync(BsyncWriteContext<TDto> write, CancellationToken cancellationToken)
        {
            var decision = await itemsHandler.HandleAsync(write, cancellationToken);

            return decision.Document is { Deleted: true } item
                ? BsyncWriteDecision<TDto>.Accept(new() { Id = item.Id, UpdatedAt = item.UpdatedAt, Deleted = true })
                : decision;
        }
    }
}
