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
        IServiceProvider serviceProvider = default!;

        services.AddBitBsyncServerServices(bsync => bsync
            .UseEntityFrameworkCore<AppDbContext>(sp =>
            {
                serviceProvider = sp;
                return sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext;
            })
            .AddCollection<OfflineTodoItemDto>(OfflineSyncRoutes.TodoItems, OfflineSyncJsonContext.Default, configure: collection => collection with
            {
                // Not a pooled context: it runs on the connection and in the transaction of the sync, which it must not keep.
                WriteHandler = new OfflineTodoItemWriteHandler(() => new AppDbContext(serviceProvider.GetRequiredService<DbContextOptions<AppDbContext>>()))
            }));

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
