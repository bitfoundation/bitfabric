using System.Runtime.CompilerServices;

namespace Boilerplate.Tests.Features.PubSub;

[TestClass]
public class PubSubDeliversMessagesTests
{
    private const string Message = "test-message";
    private const string OtherMessage = "other-message";

    /// <summary>
    /// The pages that refresh on an event - a SignalR push, a profile or culture change - get each message with its payload,
    /// only while they are subscribed and only for their own message; a message published before its page loaded reaches
    /// that page once, in the order it was sent, without losing another page's. A page gone without unsubscribing is
    /// neither called nor kept in memory, which a Blazor Server circuit depends on, and a page subscribing while another
    /// closes never loses its subscription. The page's title reaches every part of the app that shows it, whenever each starts
    /// listening.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task PubSubDeliversMessages()
    {
        // The service only needs its IServiceProvider to report a handler that faulted.
        var pubSub = new PubSubService(A.Fake<IServiceProvider>());

        List<object?> first = [];
        List<object?> second = [];
        var unsubscribeFirst = pubSub.Subscribe(Message, payload => { first.Add(payload); return Task.CompletedTask; });
        pubSub.Subscribe(Message, payload => { second.Add(payload); return Task.CompletedTask; });
        var otherMessageCalls = 0;
        pubSub.Subscribe(OtherMessage, _ => { otherMessageCalls++; return Task.CompletedTask; });
        pubSub.Subscribe(Message, StaticHandler);

        pubSub.Publish(Message, "hello");

        Assert.AreSequenceEqual(new object?[] { "hello" }, first.ToArray(), "A page misses the message, or its payload.");
        Assert.AreSequenceEqual(new object?[] { "hello" }, second.ToArray(), "A second page open on the same message misses it.");
        Assert.AreEqual("hello", staticReceived, "A static method subscribed is dropped.");
        Assert.AreEqual(0, otherMessageCalls, "A message reaches the pages of another message.");

        unsubscribeFirst();
        pubSub.Publish(Message, "again");

        Assert.HasCount(1, first, "A closed page still reacts.");
        Assert.HasCount(2, second, "Closing one page silences another on the same message.");

        // Published before anyone listens: kept for the first page that subscribes, and only it, in the order sent.
        var late = new PubSubService(A.Fake<IServiceProvider>());
        late.Publish(Message, "dropped");
        late.Publish(Message, "first", persistent: true);
        late.Publish(OtherMessage, "other", persistent: true);
        late.Publish(Message, "second", persistent: true);

        List<object?> lateFirst = [];
        List<object?> lateSecond = [];
        List<object?> lateOther = [];
        late.Subscribe(Message, payload => { lateFirst.Add(payload); return Task.CompletedTask; });
        late.Subscribe(Message, payload => { lateSecond.Add(payload); return Task.CompletedTask; });
        late.Subscribe(OtherMessage, payload => { lateOther.Add(payload); return Task.CompletedTask; });

        Assert.AreSequenceEqual(new object?[] { "first", "second" }, lateFirst.ToArray(), "A page that loaded after a message misses it, gets one never kept, or gets them out of order.");
        Assert.IsEmpty(lateSecond, "A kept message shows again on every later page.");
        Assert.AreSequenceEqual(new object?[] { "other" }, lateOther.ToArray(), "Taking one kept message loses another's.");

        // A state, such as the page's title: a handler that subscribes after another one received it still gets the latest,
        // as the header does when the top bar listened first.
        var state = new PubSubService(A.Fake<IServiceProvider>());
        List<object?> listening = [];
        List<object?> joining = [];
        state.Subscribe(Message, payload => { listening.Add(payload); return Task.CompletedTask; });
        state.Publish(Message, "old", keepLatest: true);
        state.Publish(Message, "latest", keepLatest: true);
        state.Subscribe(Message, payload => { joining.Add(payload); return Task.CompletedTask; });

        Assert.AreSequenceEqual(new object?[] { "old", "latest" }, listening.ToArray(), "A handler already listening misses the state.");
        Assert.AreSequenceEqual(new object?[] { "latest" }, joining.ToArray(), "A handler that subscribes after another one received the state never gets it.");

        // A page gone without unsubscribing: only a weak reference is left, which the collector clears.
        var collectedCounter = new StrongBox<int>(0);
        var weakTarget = SubscribeAndForget(pubSub, collectedCounter);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(weakTarget.IsAlive, "A page gone without unsubscribing stays in memory.");
        pubSub.Publish(Message);
        Assert.AreEqual(0, collectedCounter.Value, "A page gone is still called.");

        // Pages subscribing on one thread while others unsubscribe on another, as SignalR callbacks and disposal do.
        const int handlerCount = 2_000;
        var racing = new PubSubService(A.Fake<IServiceProvider>());

        var closing = Enumerable.Range(0, handlerCount).Select(_ => new SubscriberTarget(new StrongBox<int>(0))).ToArray();
        var unsubscribes = closing.Select(target => racing.Subscribe(Message, target.HandleAsync)).ToArray();
        var opening = Enumerable.Range(0, handlerCount).Select(_ => new SubscriberTarget(new StrongBox<int>(0))).ToArray();

        using var start = new Barrier(2);

        await Task.WhenAll(
            Task.Run(() =>
            {
                start.SignalAndWait();
                foreach (var target in opening)
                {
                    racing.Subscribe(Message, target.HandleAsync);
                }
            }),
            Task.Run(() =>
            {
                start.SignalAndWait();
                foreach (var unsubscribe in unsubscribes)
                {
                    unsubscribe();
                }
            }));

        racing.Publish(Message);

        Assert.AreEqual(handlerCount, opening.Count(target => target.Counter.Value == 1), "A page that subscribed while another closed never gets its messages.");
        Assert.AreEqual(0, closing.Count(target => target.Counter.Value != 0), "A closed page is still called.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference SubscribeAndForget(PubSubService pubSub, StrongBox<int> counter)
    {
        var target = new SubscriberTarget(counter);
        // The unsubscribe delegate holds the handler, and so the target, strongly: kept, it would keep the target alive.
        _ = pubSub.Subscribe(Message, target.HandleAsync);
        return new WeakReference(target);
    }

    private static object? staticReceived;

    private static Task StaticHandler(object? payload)
    {
        staticReceived = payload;
        return Task.CompletedTask;
    }

    private sealed class SubscriberTarget(StrongBox<int> counter)
    {
        public StrongBox<int> Counter { get; } = counter;

        public Task HandleAsync(object? payload)
        {
            Counter.Value++;
            return Task.CompletedTask;
        }
    }
}
