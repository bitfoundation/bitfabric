using System.Text.Json;

namespace Bit.Fabric.Client.Samples.Monitoring;

// Each call reads who is signed in as it is then, and keeps nothing, so there's no state to go stale (BL0013).
#pragma warning disable BL0013

/// <summary>
/// What the sample stand-ins of bit Fabric's monitoring controllers share: the sample world they read and change, who is
/// signed in, and the scenario every read and write goes through, so the pages run on them as they do on the server. What
/// goes back and forth is a copy, as it is over HTTP.
/// </summary>
public abstract class MonitoringSampleController(IMonitoringSampleScenario scenario, MonitoringSampleWorld world, AuthenticationStateProvider authenticationStateProvider)
{
    private static readonly JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web);

    protected IMonitoringSampleScenario Scenario => scenario;

    protected MonitoringSampleWorld World => world;

    /// <summary>A read, as the scenario says, of a copy of what <paramref name="live"/> gives.</summary>
    protected Task<T> Load<T>(string source, Func<T> live, Func<T> empty, CancellationToken cancellationToken)
        => scenario.Load($"monitoring.{source}", () => Copy(live()), () => Copy(empty()), cancellationToken);

    /// <summary>A write: waits as a save would, changes the sample data, and hands back a copy of the result.</summary>
    protected async Task<T> Save<T>(Func<T> change, CancellationToken cancellationToken)
    {
        await scenario.Save(cancellationToken);
        return Copy(change());
    }

    protected async Task Save(Action change, CancellationToken cancellationToken)
    {
        await scenario.Save(cancellationToken);
        change();
    }

    /// <summary>Whether someone is signed in: a visitor sees only the visitor's sample (See MonitoringSamples.VisitorKeys).</summary>
    protected async Task<bool> IsSignedIn() => (await authenticationStateProvider.GetAuthenticationStateAsync()).User.IsAuthenticated();

    /// <summary>Who is signed in, the way the server names the author of an update; a visitor is "You".</summary>
    protected async Task<string> CurrentUserName()
    {
        var user = (await authenticationStateProvider.GetAuthenticationStateAsync()).User;
        return user.IsAuthenticated() ? user.GetDisplayName() : AppStrings.AppHomeYou;
    }

    protected static T Copy<T>(T value) => value is null ? value : JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, jsonOptions), jsonOptions)!;

    protected static NotSupportedException NotUsedBySamples([System.Runtime.CompilerServices.CallerMemberName] string member = "")
        => new($"The monitoring samples don't stand in for {member}: no page shown on them calls it.");
}
