using Boilerplate.Shared.Features.PushNotification;

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>A device that allows push notifications, so the account menu warns of nothing; a view has no subscription to make.</summary>
public class WorkbenchPushNotificationService : IPushNotificationService
{
    public string? Token { get; set; }

    public Task<bool> IsAvailable(CancellationToken cancellationToken) => Task.FromResult(true);

    public Task RequestPermission(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<PushNotificationSubscriptionDto?> GetSubscription(CancellationToken cancellationToken) => Task.FromResult<PushNotificationSubscriptionDto?>(null);

    public Task Subscribe(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task Unsubscribe(CancellationToken cancellationToken) => Task.CompletedTask;
}
