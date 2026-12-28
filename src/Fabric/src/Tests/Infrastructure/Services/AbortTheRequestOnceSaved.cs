using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Bit.Fabric.Tests.Infrastructure.Services;

/// <summary>Cuts the request off the moment the database holds what it saved, as a browser that goes away does.</summary>
public sealed class AbortTheRequestOnceSaved(Func<object, bool> isIt) : SaveChangesInterceptor
{
    private readonly HttpContextAccessor httpContextAccessor = new();

    public bool IsOn { get; set; }

    public bool Aborted { get; private set; }

    public void AddTo(IServiceCollection services) => services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(this));

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (IsOn && httpContextAccessor.HttpContext is { } httpContext && eventData.Context!.ChangeTracker.Entries().Any(entry => isIt(entry.Entity)))
        {
            Aborted = true;
            httpContext.Abort();
            await Task.Delay(Timeout.InfiniteTimeSpan, httpContext.RequestAborted).ContinueWith(_ => { }, TaskScheduler.Default);
        }

        return result;
    }
}
