//+:cnd:noEmit

using Hangfire.Storage;
using Scalar.AspNetCore;
using Microsoft.IdentityModel.Tokens;
using Boilerplate.Server.Api.Features.Diagnostic;
using Boilerplate.Server.Api.Features.Identity.OAuth;
using Boilerplate.Server.Api.Features.Identity.OAuth.Services;
using Boilerplate.Server.Api.Features.Identity;
//#if (signalR == true || module == "Sales" || module == "Admin")
using Boilerplate.Server.Api.Features.Attachments;
//#endif
//#if (notification == true)
using Boilerplate.Server.Api.Features.PushNotification;
//#endif
//#if (offlineDb == true)
using Boilerplate.Server.Api.Features.OfflineSync;
//#endif
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Server.Api;

public static partial class Program
{
    /// <summary>
    /// https://learn.microsoft.com/en-us/aspnet/core/fundamentals/middleware/?view=aspnetcore-9.0#middleware-order
    /// </summary>
    public static void ConfigureMiddlewares(this WebApplication app)
    {
        var configuration = app.Configuration;
        var env = app.Environment;

        ServerApiSettings settings = new();
        configuration.Bind(settings);

        app.UseAppForwardedHeaders();

        app.UseLocalization();

        app.UseRequestIdHeader();

        app.UseExceptionHandler();

        if (env.IsDevelopment() is false)
        {
            app.UseHttpsRedirection();
            app.UseResponseCompression();

            app.UseSecurityHeaders();
        }

        if (env.IsDevelopment())
        {
            app.UseDirectoryBrowser();
        }

        app.UseStaticFiles();

        app.UseCors();

        app.UseMiddleware<ForceUpdateMiddleware>();

        app.UseAuthentication();
        app.UseRateLimiter(); // After UseAuthentication, so rate limit partitions can use HttpContext.User.
        app.UseAuthorization();

        //#if (multitenant == true)
        app.UseMiddleware<TenantInUrlMiddleware>(); // Before the output cache, so no cached answer skips the check.
        //#endif

        app.UseOutputCache();

        app.UseAntiforgery();

        app.MapAppHealthChecks();

        app.MapBitFabricEndpoints(OAuthEndpoints.AuthorizationFor(OAuthResources.BitFabricPath), ApiBitFabricSettings.Add);

        app.MapOpenApi().CacheOutput("AppResponseCachePolicy");
        app.MapScalarApiReference().CacheOutput("AppResponseCachePolicy");
        app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();
        app.MapGet("/swagger", () => Results.Redirect("/scalar")).ExcludeFromDescription();

        if (WritesOpenApiDocument is false)
        {
            app.ScheduleAppRecurringJobs();
        }

        app.MapGet("/api/minimal-api-sample/{routeParameter}", [AppResponseCache(MaxAge = 3600 * 24)] (string routeParameter, [FromQuery] string queryStringParameter) => new
        {
            RouteParameter = routeParameter,
            QueryStringParameter = queryStringParameter
        }).WithTags("Test").CacheOutput("AppResponseCachePolicy").ExcludeFromDescription();

        //#if (signalR == true)
        app.MapHub<Infrastructure.SignalR.AppHub>("/app-hub", Infrastructure.SignalR.AppHubOptions.Configure);

        // Chatbot tools. Isolated from /dev-mcp. Served under the api version the controllers carry as well.
        foreach (var path in new[] { OAuthResources.McpPath, $"{OAuthResources.McpPath}/v1" })
            app.MapMcp(path).RequireAuthorization(OAuthEndpoints.AuthorizationFor(OAuthResources.McpPath));
        //#endif

        // The feature AND two factor, for the app's own bearer scheme or a token issued for this resource; every
        // requirement is read off OAuthResources (OAuthEndpoints.AuthorizationFor).
        app.MapMcp(OAuthResources.DevMcpPath).RequireAuthorization(OAuthEndpoints.AuthorizationFor(OAuthResources.DevMcpPath));

        app.MapOpenIdConfiguration();

        app.MapOAuthEndpoints();

        //#if (offlineDb == true)
        if (WritesOpenApiDocument is false) // It reads the database as it is mapped.
        {
            app.MapOfflineSync();
        }
        //#endif

        app.MapControllers()
           .RequireAuthorization()
           .CacheOutput("AppResponseCachePolicy");
    }


    /// <summary>
    /// Recurring hangfire jobs. AddOrUpdate is idempotent and keyed by job id, so re-running it on every start (and
    /// on every replica) simply re-applies the current schedule.
    /// </summary>
    public static WebApplication ScheduleAppRecurringJobs(this WebApplication app)
    {
        var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();

        List<string> scheduled = [];

        recurringJobManager.AddOrUpdate<UserSessionsRetentionJobRunner>(UserSessionsRetentionJobRunner.RecurringJobId,
                                                                       runner => runner.EnforceRetention(CancellationToken.None),
                                                                       Cron.Daily);
        scheduled.Add(UserSessionsRetentionJobRunner.RecurringJobId);

        recurringJobManager.AddOrUpdate<Features.Audit.AuditEntriesRetentionJobRunner>(Features.Audit.AuditEntriesRetentionJobRunner.RecurringJobId,
                                                                                      runner => runner.EnforceRetention(CancellationToken.None),
                                                                                      Cron.Daily);
        scheduled.Add(Features.Audit.AuditEntriesRetentionJobRunner.RecurringJobId);

        recurringJobManager.AddOrUpdate<UnconfirmedUsersRetentionJobRunner>(UnconfirmedUsersRetentionJobRunner.RecurringJobId,
                                                                           runner => runner.EnforceRetention(CancellationToken.None),
                                                                           Cron.Daily);
        scheduled.Add(UnconfirmedUsersRetentionJobRunner.RecurringJobId);

        recurringJobManager.AddOrUpdate<OAuthRetentionJobRunner>(OAuthRetentionJobRunner.RecurringJobId,
                                                                runner => runner.EnforceRetention(CancellationToken.None),
                                                                Cron.Daily);
        scheduled.Add(OAuthRetentionJobRunner.RecurringJobId);

        //#if (multitenant == true)
        recurringJobManager.AddOrUpdate<Features.Tenants.TenantDomainsCheckJobRunner>(Features.Tenants.TenantDomainsCheckJobRunner.RecurringJobId,
                                                                                     runner => runner.CheckDomains(CancellationToken.None),
                                                                                     Cron.Daily);
        scheduled.Add(Features.Tenants.TenantDomainsCheckJobRunner.RecurringJobId);

        recurringJobManager.AddOrUpdate<Features.Tenants.ClosedTenantsJobRunner>(Features.Tenants.ClosedTenantsJobRunner.RecurringJobId,
                                                                                runner => runner.RemindAndDelete(CancellationToken.None),
                                                                                Cron.Daily);
        scheduled.Add(Features.Tenants.ClosedTenantsJobRunner.RecurringJobId);
        //#endif

        //#if (notification == true)
        recurringJobManager.AddOrUpdate<PushSubscriptionsRetentionJobRunner>(PushSubscriptionsRetentionJobRunner.RecurringJobId,
                                                                            runner => runner.EnforceRetention(CancellationToken.None),
                                                                            Cron.Daily);
        scheduled.Add(PushSubscriptionsRetentionJobRunner.RecurringJobId);
        //#endif

        //#if (signalR == true || module == "Sales" || module == "Admin")
        recurringJobManager.AddOrUpdate<AttachmentsRetentionJobRunner>(AttachmentsRetentionJobRunner.RecurringJobId,
                                                                      runner => runner.EnforceRetention(CancellationToken.None),
                                                                      Cron.Hourly);
        scheduled.Add(AttachmentsRetentionJobRunner.RecurringJobId);
        //#endif

        //#if (offlineDb == true)
        recurringJobManager.AddOrUpdate<OfflineSyncRetentionJobRunner>(OfflineSyncRetentionJobRunner.RecurringJobId,
                                                                      runner => runner.EnforceRetention(CancellationToken.None),
                                                                      Cron.Daily);
        scheduled.Add(OfflineSyncRetentionJobRunner.RecurringJobId);
        //#endif

        recurringJobManager.AddOrUpdate<Features.Caching.CachePurgeJobRunner>(Features.Caching.CachePurgeJobRunner.RecurringJobId,
                                                                             runner => runner.PurgePending(CancellationToken.None),
                                                                             Features.Caching.CachePurgeJobRunner.Every5Minutes);
        scheduled.Add(Features.Caching.CachePurgeJobRunner.RecurringJobId);

        app.RemoveUnscheduledRecurringJobs(scheduled);

        return app;
    }

    /// <summary>
    /// A schedule outlives the class it names. Every job id here is nameof(TheRunner), and AddOrUpdate only ever adds,
    /// so renaming a runner - or switching off the feature that registered it - leaves the old id in storage, where
    /// Hangfire retries it until it gives up and reports a job it can no longer load.
    /// </summary>
    private static void RemoveUnscheduledRecurringJobs(this WebApplication app, IReadOnlyCollection<string> scheduled)
    {
        try
        {
            var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();
            using var connection = app.Services.GetRequiredService<JobStorage>().GetConnection();

            foreach (var orphan in connection.GetRecurringJobs().Select(job => job.Id).Except(scheduled).ToArray())
            {
                recurringJobManager.RemoveIfExists(orphan);
                app.Logger.LogWarning("Removed recurring job {RecurringJobId}: it is no longer registered by ScheduleAppRecurringJobs.", orphan);
            }
        }
        catch (Exception exception)
        {
            // Tidying old schedules must never be what stops the app from starting.
            app.Logger.LogError(exception, "Could not prune unregistered recurring jobs.");
        }
    }

    /// <summary>
    /// This allows other backends to retrieve the OpenID Connect configuration and the public key for validating JWT tokens issued by this server.
    /// Check out AppCertificate.md for more information.
    /// </summary>
    public static WebApplication MapOpenIdConfiguration(this WebApplication app)
    {
        var jwks = AppCertificateService.GetPublicSecurityKeys(app.Configuration)
            .Select(publicKey =>
            {
                var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(publicKey);
                jwk.Use = "sig";
                jwk.Alg = SecurityAlgorithms.RsaSha256;
                return jwk;
            })
            .ToArray();

        app.MapGet("/.well-known/openid-configuration", (HttpRequest request) =>
        {
            var baseUrl = request.GetBaseUrl();
            return new
            {
                // Must be derived exactly as AppJwtSecureDataFormat derives it when minting, or a consumer that trusts
                // this document rejects every token it was published to validate.
                issuer = request.GetIssuer(),
                jwks_uri = new Uri(baseUrl, ".well-known/jwks"),
                id_token_signing_alg_values_supported = new[] { SecurityAlgorithms.RsaSha256 },
            };
        })
        .WithTags(OAuthEndpoints.Tag)
        .WithSummary("OpenID Connect discovery: the issuer and where its signing keys are");

        app.MapGet("/.well-known/jwks", () =>
        {
            return new
            {
                keys = jwks
            };
        })
        .WithTags(OAuthEndpoints.Tag)
        .WithSummary("The public keys that validate the tokens this server signs");

        return app;
    }
}
