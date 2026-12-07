using Bit.Fabric.Server.Api.Features.Identity.Services;
using Bit.Fabric.Server.Api.Infrastructure.Services;
using Hangfire;
using Hangfire.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Microsoft.AspNetCore.Builder;

public static partial class WebApplicationBuilderExtensions
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>
        /// Server.Web's test services. Server.Api's are in <c>AddTestApiProjectServices</c>.
        /// </summary>
        public void AddTestWebProjectServices()
        {
            builder.AddServerWebProjectServices();

            // Register test-specific services for all tests here

            // The version the line that installs bit CLI names, without asking nuget.org (See TestBitCliInstallVersion)
            builder.Services.RemoveAll<IBitCliInstallVersion>();
            builder.Services.AddScoped<IBitCliInstallVersion, TestBitCliInstallVersion>();
        }

        /// <summary>
        /// Server.Api's test services, registered wherever its services are (See <c>AppTestServer.ApiApp</c>).
        /// </summary>
        public void AddTestApiProjectServices()
        {
            var services = builder.Services;

            // Capture every identity e-mail in-process (See TestIdentityEmailService) instead of rendering and delivering it,
            // so tests can read back the confirmation link / OTP / elevated-access token straight from the message. Capturing
            // synchronously as the e-mail is requested - rather than via the Hangfire delivery job - is deliberate: that job
            // can starve and never run under parallel test load.
            services.AddSingleton<EmailCaptureStore>();
            services.RemoveAll<IdentityEmailService>();
            services.AddScoped<IdentityEmailService, TestIdentityEmailService>();

            // The same for the codes the app texts (See TestPhoneService).
            services.AddSingleton<SmsCaptureStore>();
            services.RemoveAll<PhoneService>();
            services.AddScoped<PhoneService, TestPhoneService>();

            EFCoreStorage? storage = null;

            services.AddHangfire((sp, hangfireConfiguration) =>
            {
                storage = hangfireConfiguration.UseEFCoreStorage(optionsBuilder =>
                {
                    var keepAliveConnection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source=Bit.FabricJobs-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;");
                    keepAliveConnection.Open();
                    sp.GetRequiredService<IHostApplicationLifetime>().ApplicationStopped.Register(keepAliveConnection.Dispose);

                    optionsBuilder.UseSqlite(keepAliveConnection.ConnectionString);
                }, new()
                {
                    Schema = "jobs",
                    QueuePollInterval = new TimeSpan(0, 0, 1)
                })
                .UseDatabaseCreator()
                .Entry;

                // Hangfire keeps its log provider in a process-wide static (Hangfire.Logging.LogProvider.CurrentLogProvider).
                // With several hosts per dotnet test runner process, each AddHangfire binds that static to its own (disposable) ILoggerFactory,
                // so disposing one host makes every still-running host throw ObjectDisposedException the next time Hangfire
                // logs (e.g. while constructing a background job client during a request). Bind logging to the never-disposed
                // NullLoggerFactory so the shared static stays valid for the whole lifetime of the process.
                hangfireConfiguration.UseLogProvider(new Hangfire.AspNetCore.AspNetCoreLogProvider(Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance));

                hangfireConfiguration.UseRecommendedSerializerSettings();
                hangfireConfiguration.UseSimpleAssemblyNameTypeSerializer();
                hangfireConfiguration.UseIgnoredAssemblyVersionTypeResolver();
                hangfireConfiguration.SetDataCompatibilityLevel(CompatibilityLevel.Version_180);
            });

            services.Replace(ServiceDescriptor.Singleton<JobStorage>(sp =>
            {
                sp.GetRequiredService<IGlobalConfiguration>();
                return storage!;
            }));

            // Hangfire keeps its storage and job activator in process-wide statics too (JobStorage.Current, JobActivator.Current),
            // which every test server's Hangfire configuration overwrites, and a stopped server's storage is gone with its
            // in-memory database. Each server reads its own instead: its Hangfire server activates the jobs it runs from this
            // server's services rather than another's, and its hangfire health check counts this server's Hangfire servers.
            services.Replace(ServiceDescriptor.Singleton<JobActivator>(sp => new Hangfire.AspNetCore.AspNetCoreJobActivator(sp.GetRequiredService<IServiceScopeFactory>())));

            services.PostConfigure<HealthCheckServiceOptions>(options =>
            {
                foreach (var registration in options.Registrations.Where(registration => registration.Name is "hangfire"))
                {
                    registration.Factory = sp => new OwnJobStorageHangfireHealthCheck(sp.GetRequiredService<JobStorage>());
                }
            });
        }
    }
}

/// <summary>
/// The app's hangfire check - at least one Hangfire server (MinimumAvailableServers = 1) - on its own server's storage,
/// where the AspNetCore.HealthChecks.Hangfire one reads JobStorage.Current.
/// </summary>
file sealed class OwnJobStorageHangfireHealthCheck(JobStorage storage) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var servers = storage.GetMonitoringApi().Servers().Count;

            return Task.FromResult(servers > 0
                ? HealthCheckResult.Healthy()
                : new HealthCheckResult(context.Registration.FailureStatus, $"{servers} server registered. Expected minimum 1."));
        }
        catch (Exception exception)
        {
            return Task.FromResult(new HealthCheckResult(context.Registration.FailureStatus, exception: exception));
        }
    }
}
