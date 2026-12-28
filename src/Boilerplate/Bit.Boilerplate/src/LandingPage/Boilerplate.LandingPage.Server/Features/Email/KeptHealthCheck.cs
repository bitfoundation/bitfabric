using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Boilerplate.LandingPage.Server.Features.Email;

/// <summary>
/// Keeps a check's last result, good or bad, for five minutes: anyone can call /health, and a mail provider may lock an
/// account that signs in too often.
/// </summary>
public sealed class KeptHealthCheck(IHealthCheck check) : IHealthCheck
{
    private readonly SemaphoreSlim oneAtATime = new(1, 1);
    private (HealthCheckResult Result, long ExpiresAt)? last;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await oneAtATime.WaitAsync(cancellationToken);

        try
        {
            if (last is not { } kept || Environment.TickCount64 >= kept.ExpiresAt)
            {
                // A time limit of its own, so a caller who hangs up leaves no failure behind for the others
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                last = kept = (await check.CheckHealthAsync(context, timeout.Token), Environment.TickCount64 + (long)TimeSpan.FromMinutes(5).TotalMilliseconds);
            }

            return kept.Result;
        }
        finally
        {
            oneAtATime.Release();
        }
    }
}
