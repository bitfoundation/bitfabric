using Microsoft.Extensions.Diagnostics.HealthChecks;
using Boilerplate.Shared.Features.Diagnostic;

namespace Microsoft.Extensions.DependencyInjection;

public static class IHealthChecksBuilderExtensions
{
    extension(IHealthChecksBuilder builder)
    {
        /// <summary>
        /// For a check that calls a third party: bounded by <paramref name="timeout"/>, Degraded on failure (See
        /// AddServerApiHealthChecks) and a healthy result is reused for <paramref name="cacheDuration"/> (See <see cref="CachedHealthCheck"/>).
        /// <paramref name="category"/> is one of <see cref="HealthCheckCategories"/>.
        /// </summary>
        public IHealthChecksBuilder AddCachedCheck(string name, string category, Func<IServiceProvider, IHealthCheck> factory, TimeSpan cacheDuration, TimeSpan timeout)
        {
            builder.Services.TryAddSingleton<CachedHealthCheck.ResultsStore>();

            return builder.Add(new HealthCheckRegistration(name,
                sp => new CachedHealthCheck(() => factory(sp), sp.GetRequiredService<CachedHealthCheck.ResultsStore>(), sp.GetRequiredService<TimeProvider>(), cacheDuration),
                failureStatus: HealthStatus.Degraded,
                tags: [category],
                timeout: timeout));
        }

        /// <summary>
        /// Stands in for a check whose dependency has no configuration (See AddServerApiHealthChecks). It takes the real
        /// check's <paramref name="category"/>, so it is grouped where that check would be, and the
        /// <see cref="HealthCheckTags.NotConfigured"/> tag, so /bitfabric/v1/health says it is only missing its settings. It reports
        /// Healthy, as the app works without the dependency, so /health stays Healthy, or, with <paramref name="degraded"/>,
        /// Degraded, for a dependency whose missing settings must not go unnoticed.
        /// </summary>
        public IHealthChecksBuilder AddNotConfiguredCheck(string name, string category, string settings, bool degraded = false)
        {
            return builder.Add(new HealthCheckRegistration(name,
                _ => new NotConfiguredHealthCheck(settings, degraded ? HealthStatus.Degraded : HealthStatus.Healthy),
                failureStatus: HealthStatus.Degraded,
                tags: [category, HealthCheckTags.NotConfigured]));
        }
    }

    private sealed class NotConfiguredHealthCheck(string settings, HealthStatus status) : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new HealthCheckResult(status,
                $"{settings} is not configured. Configure it, or remove the code that uses it."));
        }
    }
}
