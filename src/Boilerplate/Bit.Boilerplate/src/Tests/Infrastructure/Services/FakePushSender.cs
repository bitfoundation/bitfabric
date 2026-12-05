//+:cnd:noEmit
//#if (notification == true)
using AdsPush;
using AdsPush.Abstraction;
using System.Collections.Concurrent;

namespace Boilerplate.Tests.Infrastructure.Services;

/// <summary>A push notification the app handed to <see cref="FakePushSender"/>.</summary>
public sealed record SentPush(AdsPushTarget Target, string PushChannel, AdsPushBasicSendPayload Payload);

/// <summary>
/// Stands in for the app's <see cref="IAdsPushSender"/>, so a push the app sends - from <c>PushNotificationJobRunner</c>,
/// the job a push request becomes - is recorded and reaches no push service. Pass <see cref="ReplaceIn"/> to
/// <see cref="AppTestServer.Build"/>'s <c>configureTestServices</c>.
/// </summary>
public sealed class FakePushSender
{
    private readonly ConcurrentQueue<SentPush> sent = [];

    public FakePushSender()
    {
        Sender = A.Fake<IAdsPushSender>();

        A.CallTo(() => Sender.BasicSendAsync(A<AdsPushTarget>._, A<string>._, A<AdsPushBasicSendPayload>._, A<CancellationToken>._))
            .Invokes((AdsPushTarget target, string pushChannel, AdsPushBasicSendPayload payload, CancellationToken _) => sent.Enqueue(new(target, pushChannel, payload)))
            .Returns(Task.CompletedTask);
    }

    public IAdsPushSender Sender { get; }

    /// <summary>Every push sent so far, oldest first.</summary>
    public IReadOnlyCollection<SentPush> Sent => sent;

    public void ReplaceIn(IServiceCollection services)
    {
        services.RemoveAll<IAdsPushSender>();
        services.AddSingleton(Sender);
    }

    /// <summary>The first push that satisfies <paramref name="predicate"/>, once it is sent, or throws after a timeout.</summary>
    public async Task<SentPush> WaitForPush(Func<SentPush, bool> predicate, CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            if (sent.FirstOrDefault(predicate) is { } push)
                return push;

            if (DateTimeOffset.UtcNow >= deadline)
                throw new TimeoutException($"No matching push was sent within 30 seconds; {sent.Count} push(es) were sent.");

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }
    }
}
//#endif
