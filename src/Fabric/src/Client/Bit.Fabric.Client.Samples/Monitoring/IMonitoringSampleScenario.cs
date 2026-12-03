namespace Bit.Fabric.Client.Samples.Monitoring;

/// <summary>
/// How the sample controllers' reads and writes go: at once in the app (See <see cref="MonitoringSampleScenario"/>), and as
/// the view's switches say in the Workbench, whose Loading, Empty, Error and Slow states reach the pages through it.
/// </summary>
public interface IMonitoringSampleScenario
{
    /// <summary>A read of <paramref name="source"/>: what <paramref name="live"/> gives, or what the scenario puts in its place.</summary>
    Task<T> Load<T>(string source, Func<T> live, Func<T> empty, CancellationToken cancellationToken);

    /// <summary>Waits as a save to the server would.</summary>
    Task Save(CancellationToken cancellationToken);

    /// <summary>A wait the scenario counts as a load, such as an address being read.</summary>
    Task<T> Track<T>(Task<T> work);

    /// <summary>Whether the team watches an agency's projects as well (the Workbench's Projects switch).</summary>
    bool HasAgency { get; }

    /// <summary>The viewer's time zone, which days and hours are drawn in.</summary>
    TimeZoneInfo TimeZone { get; }
}

/// <summary>The app's scenario: every read answers at once, as the visitor's sample needs no server.</summary>
public sealed class MonitoringSampleScenario(Func<TimeZoneInfo> timeZone) : IMonitoringSampleScenario
{
    public Task<T> Load<T>(string source, Func<T> live, Func<T> empty, CancellationToken cancellationToken) => Task.FromResult(live());

    public Task Save(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<T> Track<T>(Task<T> work) => work;

    public bool HasAgency => false;

    public TimeZoneInfo TimeZone => timeZone();
}
