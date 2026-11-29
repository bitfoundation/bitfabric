using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Boilerplate.Server.Api.Infrastructure.HealthChecks;

/// <summary>
/// Checks nobody reads from outside go down with the server, so this says whether bit Fabric, which reads them, is connected:
/// in its description and in its <see cref="Connected"/> data, which /healthz reports. It is Healthy either way, so the app's
/// public /health doesn't drop for it: a broken connection is exactly when bit Fabric reads that /health, and bit Fabric
/// knows on its own that it isn't connected.
/// </summary>
public partial class BitFabricHealthCheck : IHealthCheck
{
    /// <summary>The result's data key that says whether bit Fabric is connected, a <see cref="bool"/>.</summary>
    public const string Connected = "Connected";

    [AutoInject] private AppDbContext dbContext = default!;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var connected = await dbContext.OAuthGrants.AnyAsync(grant => grant.ClientId.StartsWith("https://api.bitfabric.co/")
            || grant.ClientId.StartsWith("https://api-test.bitfabric.co/"), cancellationToken);

        return HealthCheckResult.Healthy(connected
                ? "bit Fabric is connected."
                : "bit Fabric isn't connected to this app, so nothing outside the server reads these checks. Connect it at https://bitfabric.co.",
            new Dictionary<string, object> { [Connected] = connected });
    }
}
