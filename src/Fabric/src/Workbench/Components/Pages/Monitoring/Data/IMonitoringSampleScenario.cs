namespace Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;

/// <summary>
/// How the sample controllers' reads and writes go: as the view's switches say, so the Workbench's Loading, Empty, Error and
/// Slow states reach the pages through it.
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
