//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Identity.Services;
using Boilerplate.Server.Api.Infrastructure.Services;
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
            //#if (api == "Integrated")
            builder.AddTestApiProjectServices(); // The api is integrated into this host.
            //#endif

            // Register test-specific services for all tests here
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
                    var keepAliveConnection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source=BoilerplateJobs-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;");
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

            // The hangfire health check reads JobStorage.Current, one for the whole process: the storage of whichever test
            // server configured Hangfire last, often one that has stopped since. Each server's check reads its own instead.
            services.PostConfigure<HealthCheckServiceOptions>(options =>
            {
                foreach (var registration in options.Registrations.Where(registration => registration.Name is "hangfire"))
                {
                    var check = registration.Factory;
                    registration.Factory = sp => new OwnJobStorageHealthCheck(check(sp), sp.GetRequiredService<JobStorage>());
                }
            });
        }
    }
}

/// <summary>Runs <paramref name="check"/> with <see cref="JobStorage.Current"/> set to its own server's storage.</summary>
file sealed class OwnJobStorageHealthCheck(IHealthCheck check, JobStorage storage) : IHealthCheck
{
    private static readonly SemaphoreSlim currentStorageLock = new(1, 1);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await currentStorageLock.WaitAsync(cancellationToken);

        try
        {
            JobStorage.Current = storage;

            return await check.CheckHealthAsync(context, cancellationToken);
        }
        finally
        {
            currentStorageLock.Release();
        }
    }
}
