namespace Bit.Fabric.Tests.Infrastructure.Services;

/// <summary>
/// The system clock, whose timers stop when its test server does. A timer the app never disposes would otherwise run for the
/// rest of the test run and keep the stopped server in memory, as the one that cleans up after the service discovery of each
/// HttpClient does (See bitfabric-internal/specs/workarounds.md).
/// </summary>
public sealed class TestTimeProvider : TimeProvider, IDisposable
{
    private readonly List<ITimer> timers = [];

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);

        lock (timers)
        {
            timers.Add(timer);
        }

        return timer;
    }

    public void Dispose()
    {
        lock (timers)
        {
            foreach (var timer in timers)
            {
                timer.Dispose();
            }

            timers.Clear();
        }
    }
}
