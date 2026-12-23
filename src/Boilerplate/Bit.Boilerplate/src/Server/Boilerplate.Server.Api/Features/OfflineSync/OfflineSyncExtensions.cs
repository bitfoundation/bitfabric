using Bit.Bsync;
using FluentStorage.Storage;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Infrastructure;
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
            .AddCollection<OfflineTodoItemDto>(OfflineSyncRoutes.TodoItems, OfflineSyncJsonContext.Default, configure: collection => collection with
            {
                WriteHandler = new OfflineTodoItemWriteHandler(() => createDbContext())
            }));

        // What server code changes in an item reaches the devices through it (See OfflineTodoItemWriteHandler).
        services.AddSingleton(sp => (IBsyncPublisher<OfflineTodoItemDto>)sp.GetRequiredService<IBsyncAuthority<OfflineTodoItemDto>>());

        services.AddSingleton<IBsyncBlobAccess, SyncedFilesAccess>();
        services.AddSingleton<IBsyncBlobStore>(sp =>
        {
            var isRunningInsideDocker = Directory.Exists("/container_volume");
            return new SyncedFilesStore(sp.GetRequiredService<IStore>(),
                new BsyncFileSystemBlobStore(Path.Combine(isRunningInsideDocker ? "/container_volume" : Directory.GetCurrentDirectory(), "App_Data", "offline-sync-uploads")));
        });

        services.AddScoped<OfflineSyncRetentionJobRunner>();

        return services;
    }

    /// <summary>
    /// The sync's contexts share one connection and transaction, so they aren't pooled ones, which would keep it. They don't
    /// retry either: a device sends again what failed (See specs/workarounds.md).
    /// </summary>
    private static Func<AppDbContext> GetDbContextFactory(DbContextOptions<AppDbContext> options)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>(options);

        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(RelationalOptionsExtension.Extract(options)
            .WithExecutionStrategyFactory(dependencies => new NonRetryingExecutionStrategy(dependencies)));

        return () => new AppDbContext(optionsBuilder.Options);
    }

    public static IEndpointRouteBuilder MapOfflineSync(this IEndpointRouteBuilder app)
    {
        BsyncEndpointOptions options = default!;

        app.MapBitBsync(schemas => options = new()
        {
            SupportedSchemas = schemas,
            ResolveScope = httpContext => httpContext.User.GetUserId().ToString()
        }, OfflineSyncRoutes.Prefix)
            .RequireAuthorization(AuthPolicies.PRIVILEGED_ACCESS, AppFeatures.Todo.Todo_Manage_Self)
            .ExcludeFromDescription();

        app.MapBitBsyncBlobs(app.ServiceProvider.GetRequiredService<IBsyncBlobStore>(), app.ServiceProvider.GetRequiredService<IBsyncBlobAccess>(), options, new()
        {
            RequireProtocolHeader = true,
            MaxSize = OfflineTodoItemDto.MaxPhotoSizeBytes
        }, OfflineSyncRoutes.Files)
            .RequireAuthorization(AuthPolicies.PRIVILEGED_ACCESS, AppFeatures.Todo.Todo_Manage_Self)
            .ExcludeFromDescription();

        return app;
    }
}
