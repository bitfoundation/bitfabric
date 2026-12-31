//+:cnd:noEmit
using System.Net;
using System.Net.Mail;
using System.Runtime.CompilerServices;
using Bit.Bmage;
using Bit.Belemetry;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Boilerplate.Server.Api.Features.Identity;
using Boilerplate.Server.Api.Features.Identity.OAuth;
using Boilerplate.Server.Api.Features.Identity.OAuth.Services;
using Boilerplate.Server.Api.Features.Diagnostic;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Server.Shared.Infrastructure.HealthChecks;
using Boilerplate.Server.Api.Features.Attachments;
using Boilerplate.Server.Api.Features.PersonalData;
//#if (notification == true)
using Boilerplate.Server.Api.Features.PushNotification;
//#endif
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif
//#if (sample == true || offlineDb == true)
using Boilerplate.Server.Api.Features.Todo;
//#endif
//#if (signalR == true)
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Boilerplate.Shared.Features.Chatbot;
//#endif
//#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
using System.ClientModel.Primitives;
//#endif
//#if (database == "PostgreSQL")
using Npgsql;
//#endif
//#if (database == "Sqlite")
using Microsoft.Data.Sqlite;
//#endif
using Microsoft.OpenApi;
using Microsoft.Identity.Web;
using Microsoft.AspNetCore.OData;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Net.Http.Headers;
using Microsoft.AspNetCore.DataProtection;
using SmsBridge.DependencyInjection;
using Ganss.Xss;
using Fido2NetLib;
using PhoneNumbers;
using FluentStorage;
using FluentEmail.Core;
using FluentStorage.Storage;
using Hangfire.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
//#if (redis == true)
using StackExchange.Redis;
using Hangfire.Redis.StackExchange;
//#endif
//#if (notification == true)
using AdsPush;
using AdsPush.Abstraction;
using AdsPush.Abstraction.APNS;
//#endif
//#if (filesStorage == "AzureBlobStorage")
using Azure.Storage.Blobs;
//#endif
using Medallion.Threading;
//#if (offlineDb == true)
using Boilerplate.Server.Api.Features.OfflineSync;
//#endif
using Boilerplate.Server.Api.Features.Statistics;
using Boilerplate.Server.Api.Features.AppSettings;
using Boilerplate.Shared.Infrastructure.Resources;
//#if (notification == true)
using Boilerplate.Server.Api.Features.PushNotification;
//#endif
//#if (module == "Sales" || module == "Admin")
using Boilerplate.Server.Api.Features.Products;
//#endif

namespace Boilerplate.Server.Api;

public static partial class Program
{
    public static void AddServerApiProjectServices(this WebApplicationBuilder builder)
    {
        // Services being registered here can get injected in server project only.
        var env = builder.Environment;
        var services = builder.Services;
        var configuration = builder.Configuration;

        builder.AddServerSharedServices();

        //#if (redis == true)
        // Add default Redis connection for Hangfire and application-level distributed locking (persistence Redis with AOF)
        builder.AddKeyedRedisClient("redis-persistent", settings => settings.DisableTracing = true);
        // Aspire registers its health check without tags, so its category is added here (See HealthCheckCategories).
        services.PostConfigure<HealthCheckServiceOptions>(options =>
            options.Registrations.SingleOrDefault(r => r.Name is "StackExchange.Redis_redis-persistent")?.Tags.Add(HealthCheckCategories.Platform));

        //#endif
        builder.AddServerApiHealthChecks();

        ServerApiSettings appSettings = new();
        configuration.Bind(appSettings);

        services.AddBitBmageHeadlessServices(options => options.Allocator = new BmageBudgetedPixelAllocator(1024L * 1024 * 1024));

        services.AddOAuth();

        services.AddScoped<IdentityEmailService>();
        services.AddScoped<EmailServiceJobsRunner>();
        services.AddScoped<PhoneService>();
        services.AddScoped<PhoneServiceJobsRunner>();
        services.AddScoped<PhoneCodeChannelsService>();
        services.AddScoped<WhatsAppCodeSender>();
        services.AddScoped<TelegramCodeSender>();
#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers is still marked experimental.
        // No retries: a retried send could deliver the code twice, while the user waits for the answer on the page.
        services.AddHttpClient(WhatsAppCodeSender.HttpClientName, httpClient => httpClient.Timeout = TimeSpan.FromSeconds(15)).RemoveAllResilienceHandlers();
        services.AddHttpClient(TelegramCodeSender.HttpClientName, httpClient => httpClient.Timeout = TimeSpan.FromSeconds(15)).RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        services.AddScoped<UserErasureService>();
        services.AddScoped<UserSessionsRetentionJobRunner>();
        services.AddScoped<Features.Audit.AuditEntriesRetentionJobRunner>();
        services.AddScoped<UnconfirmedUsersRetentionJobRunner>();
        services.AddScoped<Features.Caching.CachePurgeJobRunner>();
        services.AddScoped<ServerDiagnosticService>();

        services.AddPersonalDataServices();
        //#if (signalR == true || module == "Sales" || module == "Admin")
        services.AddScoped<Features.Attachments.AttachmentsRetentionJobRunner>();
        //#endif
        //#if (signalR == true)
        services.AddScoped<Infrastructure.SignalR.AppChatbot>();
        // Holds a tool call for the user's decision until it comes back over the hub (See AppChatbot.ClearAppFiles).
        services.AddSingleton<BitAiApprovalBroker>();
        services.AddSingleton<Features.Chatbot.ChatbotAnswerSigner>();
        services.AddSingleton<Features.Chatbot.ChatbotRateLimiter>();
        //#endif
        services.AddDevMcp()
        //#if (signalR == true)
            .WithToolsFromAssembly() // Chatbot tools, served on /mcp only (See DevMcpServiceCollectionExtensions).
        //#endif
            ;
        //#if (module == "Sales" || module == "Admin")
        //#if (database == "PostgreSQL" || database == "SqlServer")
        services.AddScoped<ProductEmbeddingService>();
        //#endif
        //#endif
        if (appSettings.Sms?.Configured is true)
        {
            services.AddSmsBridge(configuration.GetSection("Sms"));
        }
        else
        {
            services.AddSmsBridge(options => configuration.GetSection("Sms").Bind(options));
        }

        services.AddSingleton(_ => PhoneNumberUtil.GetInstance());
        services.AddSingleton<IStore>(sp =>
        {
            //#if (filesStorage == "Local")
            var isRunningInsideDocker = Directory.Exists("/container_volume"); // It's supposed to be a mounted volume named /container_volume
            var appDataDirPath = Path.Combine(isRunningInsideDocker ? "/container_volume" : Directory.GetCurrentDirectory(), "App_Data");
            Directory.CreateDirectory(appDataDirPath);
            return StorageFactory.Disk(appDataDirPath);
            //#elif (filesStorage == "AzureBlobStorage")
            var azureBlobStorageConnectionString = configuration.GetRequiredConnectionString("azureblobstorage")!;
            var blobServiceClient = new BlobServiceClient(azureBlobStorageConnectionString);
            string accountName = blobServiceClient.AccountName;
            string accountKey = azureBlobStorageConnectionString is "UseDevelopmentStorage=true" ? "Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==" // https://learn.microsoft.com/en-us/azure/storage/common/storage-use-azurite?tabs=visual-studio%2Cblob-storage#well-known-storage-account-and-key
                : GetConnectionStringValue(azureBlobStorageConnectionString, "AccountKey");
            return AzureBlobStorage.FromSharedKey(accountName, accountKey, blobServiceClient.Uri);
            //#elif (filesStorage == "S3")
            var s3ConnectionString = configuration.GetRequiredConnectionString("s3")!;
            var s3Endpoint = GetConnectionStringValue(s3ConnectionString, "Endpoint");
            var s3AccessKey = GetConnectionStringValue(s3ConnectionString, "AccessKey");
            var s3SecretKey = GetConnectionStringValue(s3ConnectionString, "SecretKey");
            var s3BucketName = GetConnectionStringValue(s3ConnectionString, "BucketName", defaultValue: "files");

            // Cloudflare R2 implements neither AWS chunked ("streaming") payload signing nor the FULL_OBJECT
            // checksum the SDK starts a multipart upload with. An unsigned payload requires https, which R2 is.
            var isCloudflareR2 = s3Endpoint.Contains(".r2.cloudflarestorage.com", StringComparison.OrdinalIgnoreCase);

            var clientConfig = new Amazon.S3.AmazonS3Config
            {
                AuthenticationRegion = GetConnectionStringValue(s3ConnectionString, "Region", defaultValue: "us-east-1"),
                ServiceURL = s3Endpoint,
                ForcePathStyle = true,
                HttpClientFactory = sp.GetRequiredService<S3HttpClientFactory>()
            };

            if (isCloudflareR2)
            {
                clientConfig.RequestChecksumCalculation = Amazon.Runtime.RequestChecksumCalculation.WHEN_REQUIRED;
                clientConfig.ResponseChecksumValidation = Amazon.Runtime.ResponseChecksumValidation.WHEN_REQUIRED;
            }

            return AwsS3Storage.FromThirdPartyCredentials(accessKeyId: s3AccessKey,
                secretAccessKey: s3SecretKey,
                sessionToken: null!,
                bucketName: s3BucketName,
                clientConfig,
                payloadSigning: isCloudflareR2 is false);
            //#else
            throw new NotImplementedException("Install and configure any storage supported by fluent storage (https://github.com/robinrodricks/FluentStorage/wiki/Blob-Storage)");
            //#endif
        });

        //#if (filesStorage == "S3")
        services.AddSingleton<S3HttpClientFactory>();
#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers is still marked experimental.
        services.AddHttpClient("S3").RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        //#endif

        //#if (notification == true)
        services.AddHttpClient("APNS"); // Apple Push Notification Service
        services.AddHttpClient("Vapid", httpClient => httpClient.Timeout = TimeSpan.FromSeconds(30)) // Web Push
            .ConfigureAdditionalHttpMessageHandlers((handlers, _) => handlers.Clear())
            .UseSocketsHttpHandler((handler, _) => handler.AllowAutoRedirect = false);
        services.AddSingleton(sp =>
        {
            var adsPushSenderBuilder = new AdsPushSenderBuilder();

            if (string.IsNullOrWhiteSpace(appSettings.AdsPushAPNS?.P8PrivateKey) is false)
            {
                appSettings.AdsPushAPNS.P8PrivateKey = AppleP8Key.Body(appSettings.AdsPushAPNS.P8PrivateKey);

                adsPushSenderBuilder = adsPushSenderBuilder.ConfigureApns(appSettings.AdsPushAPNS, sp.GetRequiredService<IHttpClientFactory>().CreateClient("APNS"));
            }

            if (string.IsNullOrWhiteSpace(appSettings.AdsPushFirebase?.PrivateKey) is false)
            {
                appSettings.AdsPushFirebase.PrivateKey = appSettings.AdsPushFirebase.PrivateKey.Replace(@"\n", string.Empty);

                adsPushSenderBuilder = adsPushSenderBuilder.ConfigureFirebase(appSettings.AdsPushFirebase, AdsPushTarget.Android);
            }

            if (string.IsNullOrWhiteSpace(appSettings.AdsPushVapid?.PrivateKey) is false)
            {
                adsPushSenderBuilder = adsPushSenderBuilder.ConfigureVapid(appSettings.AdsPushVapid, sp.GetRequiredService<IHttpClientFactory>().CreateClient("Vapid"));
            }

            return adsPushSenderBuilder
                .BuildSender();
        });
        services.AddScoped<PushNotificationService>();
        services.AddScoped<PushNotificationJobRunner>();
        services.AddScoped<PushSubscriptionsRetentionJobRunner>();
        //#endif

        // Register distributed lock factory
        //#if (redis == true)
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        services.AddTransient(sp => new DistributedLockFactory((string lockKey) =>
        {
            return new Medallion.Threading.Redis.RedisDistributedLock(lockKey, sp.GetRequiredKeyedService<IConnectionMultiplexer>("redis-persistent").GetDatabase());
        }));
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#else
        services.AddTransient(sp => new DistributedLockFactory((string lockKey) =>
        {
            return new Medallion.Threading.FileSystem.FileDistributedLock(new(Path.Combine(Path.GetTempPath(), $"Boilerplate-{lockKey}.lock")));
        }));
        //#endif

        services.AddSingleton<ApiServerExceptionHandler>();
        services.AddSingleton<SharedExceptionHandler>(sp => sp.GetRequiredService<ApiServerExceptionHandler>());
        services.AddSingleton(sp => (IProblemDetailsWriter)sp.GetRequiredService<ApiServerExceptionHandler>());
        services.AddProblemDetails();

        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IServiceProvider>((builder, serviceProvider) =>
        {
            builder.AddDefaultPolicy(policy =>
            {
                if (env.IsDevelopment() is false)
                {
                    policy.SetPreflightMaxAge(TimeSpan.FromDays(1)); // https://stackoverflow.com/a/74184331
                }

                ServerApiSettings settings = new();
                configuration.Bind(settings);

                policy.SetIsOriginAllowed(origin => Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                                                    && (settings.IsTrustedOrigin(uri)
                                                        //#if (multitenant == true)
                                                        || serviceProvider.GetRequiredService<TenantProvider>().IsVerifiedDomain(uri)
                                                        //#endif
                                                        ))
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .WithExposedHeaders(HeaderNames.RequestId,
                            HeaderNames.Age, "App-Cache-Response", "X-App-Platform", "X-App-Version", "X-Origin");
            });
        });

        services.AddRateLimiter(options => options.AddAppRateLimitPolicies());

        services.AddSingleton(sp =>
        {
            JsonSerializerOptions options = new JsonSerializerOptions(AppJsonContext.Default.Options);

            options.TypeInfoResolverChain.Add(IdentityJsonContext.Default);
            options.TypeInfoResolverChain.Add(ServerJsonContext.Default);

            return options;
        });

        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.ApplyDefaultOptions());

        services.AddSingleton<HtmlSanitizer>();

        services
            .AddControllers(options =>
            {
                options.Filters.Add<AutoCsrfProtectionFilter>();

                // ODataQueryOptions binds from $filter, $top and the rest, which the OpenAPI document lists for the actions that
                // take it (AddOpenApi below). As a parameter of its own, the document would describe it as an object holding
                // HttpContext, the EDM model and all they reach, which no client sends. Special keeps it out of the api
                // descriptions, as it keeps CancellationToken, and changes nothing in how it binds.
                options.ModelMetadataDetailsProviders.Add(new BindingSourceMetadataProvider(typeof(ODataQueryOptions), BindingSource.Special));
            })
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.ApplyDefaultOptions();
                options.JsonSerializerOptions.Converters.Add(new SelectExpandWrapperJsonConverter());
            })
            //#if (api == "Integrated")
            .AddApplicationPart(typeof(AppControllerBase).Assembly)
            //#endif
            .AddOData(options => options.EnableQueryFeatures(maxTopValue: 100))
            .AddDataAnnotationsLocalization(options => options.DataAnnotationLocalizerProvider = StringLocalizerProvider.ProvideLocalizer)
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    throw new ResourceValidationException(context.ModelState.Select(ms => (ms.Key, ms.Value!.Errors.Select(e => new LocalizedString(e.ErrorMessage, e.ErrorMessage)).ToArray())).ToArray());
                };
            });

        services.AddApiVersioning(options =>
        {
            options.ReportApiVersions = true;
            options.ApiVersionReader = new UrlSegmentApiVersionReader();
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.DefaultApiVersion = new ApiVersion(1);
        })
        .AddMvc() // For API Controllers
        .AddApiExplorer(options =>
        {
            options.GroupNameFormat = "'v'V";
            options.SubstituteApiVersionInUrl = true;
        });

        //#if (signalR == true)
        var signalRBuilder = services.AddSignalR(options =>
        {
            options.EnableDetailedErrors = env.IsDevelopment();
            configuration.GetRequiredSection("HubOptions").Bind(options);
            options.AddFilter<Infrastructure.SignalR.UserSessionHubFilter>();
        }).AddJsonProtocol(options => options.PayloadSerializerOptions.ApplyDefaultOptions());

        if (string.IsNullOrWhiteSpace(configuration["Azure:SignalR:ConnectionString"]) is false)
        {
            signalRBuilder.AddAzureSignalR(options =>
            {
                configuration.GetRequiredSection("Azure:SignalR").Bind(options);
            });
        }
        //#if (redis == true)
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        else
        {
            // Use Redis as SignalR backplane for scaling out across multiple server instances
            signalRBuilder.AddStackExchangeRedis(options =>
            {
                options.Configuration.ChannelPrefix = RedisChannel.Literal("Boilerplate:SignalR:");
            });
        }
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        //#endif

        //#if (database == "PostgreSQL")
        services.AddSingleton(_ =>
        {
            var dataSourceBuilder = new Npgsql.NpgsqlDataSourceBuilder(configuration.GetRequiredConnectionString("postgresdb"));
            dataSourceBuilder.UseVector();
            dataSourceBuilder.EnableDynamicJson();
            return dataSourceBuilder.Build();
        });
        //#endif

        services.AddDbContextPool<AppDbContext>(AddDbContext);
        services.AddPooledDbContextFactory<AppDbContext>(AddDbContext);

        void AddDbContext(IServiceProvider sp, DbContextOptionsBuilder options)
        {
            options.EnableSensitiveDataLogging(env.IsDevelopment())
                .EnableDetailedErrors(env.IsDevelopment())
                .UseBitBelemetry(belemetry => belemetry.Filter = (command, data) => data.Context is AppDbContext /* Ignore Hangfire */);

            //#if (database == "Sqlite")
            var connectionStringBuilder = new SqliteConnectionStringBuilder(configuration.GetRequiredConnectionString("sqlite"));
            connectionStringBuilder.DataSource = Environment.ExpandEnvironmentVariables(connectionStringBuilder.DataSource);
            if (connectionStringBuilder.Mode is not SqliteOpenMode.Memory)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(connectionStringBuilder.DataSource)!);
            }
            options.UseSqlite(connectionStringBuilder.ConnectionString, dbOptions =>
            {
                // dbOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            });
            //#endif
            //#if (IsInsideProjectTemplate == true)
            return;
            //#endif
            //#if (database == "SqlServer")
            options.UseSqlServer(configuration.GetRequiredConnectionString("mssqldb"), dbOptions =>
            {
                dbOptions.UseCompatibilityLevel(170); // SQL Server 2025
                // dbOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                dbOptions.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(30),
                    errorNumbersToAdd: null);
            });
            //#elif (database == "PostgreSQL")
            options.UseNpgsql(sp.GetRequiredService<Npgsql.NpgsqlDataSource>(), dbOptions =>
            {
                dbOptions.UseVector();
                dbOptions.SetPostgresVersion(19, 0);
                // dbOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                dbOptions.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(30),
                    errorCodesToAdd: null);
            });
            //#elif (database == "MySql")
            options.UseMySQL(configuration.GetRequiredConnectionString("mysqldb"), dbOptions =>
            {
                // dbOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                dbOptions.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(30),
                    errorNumbersToAdd: null);
            });
            //#elif (database == "Other")
            throw new NotImplementedException("Install and configure any database supported by ef core (https://learn.microsoft.com/en-us/ef/core/providers)");
            //#endif
        }

        //#if (offlineDb == true)
        services.AddOfflineSync();
        //#endif

        services.AddOptions<IdentityOptions>()
            .Bind(configuration.GetRequiredSection(nameof(ServerApiSettings.Identity)))
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<ServerApiSettings>, ServerApiSettingsValidator>();
        services.AddOptions<ServerApiSettings>()
            .Bind(configuration)
            .ValidateOnStart();

        services.AddSingleton(configuration.AddSavedAppSettings<ServerApiSettings>());
        services.AddSingleton<AppSettingsStore>();
        services.AddHostedService<AppSettingsRefresher>();

        // Scoped, so it carries the values saved on the App settings page, the request's tenant's included. A singleton,
        // or a middleware that runs before authentication, injects IOptions<ServerApiSettings> instead.
        services.AddScoped(sp =>
        {
            //#if (multitenant == true)
            var store = sp.GetRequiredService<AppSettingsStore>();

            if (store.HasTenantValues && sp.GetRequiredService<IHttpContextAccessor>().HttpContext is not null)
            {
                try
                {
                    return store.GetSettings(sp.GetRequiredService<TenantProvider>().GetCurrentTenantId());
                }
                catch (BadRequestException)
                {
                    // An anonymous request from a host no tenant has, such as a health probe: the whole app's settings.
                }
            }

            //#endif
            return sp.GetRequiredService<IOptionsMonitor<ServerApiSettings>>().CurrentValue;
        });
        services.AddScoped<SharedSettings>(sp => sp.GetRequiredService<ServerApiSettings>());

        services.AddEndpointsApiExplorer();

        services.AddOpenApi(options =>
        {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;

            // The spec says to ignore a header parameter named Authorization, so the bearer token is a security scheme
            // instead. Clients and UIs (Scalar, generators) only offer a sign-in box for this.
            const string bearerSchemeName = "Bearer";

            options.AddDocumentTransformer((document, context, cancellationToken) =>
            {
                document.Components ??= new();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[bearerSchemeName] = new OpenApiSecurityScheme()
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Get your JWT token by signing in through the Identity/SignIn endpoint."
                };

                return Task.CompletedTask;
            });

            options.AddOperationTransformer(async (operation, context, cancellationToken) =>
            {
                // MapControllers().RequireAuthorization() makes every action authorized, so [AllowAnonymous] is what
                // marks the exceptions - the AuthorizeAttribute on an action only narrows an already required token.
                var isAnonymousAction = context.Description.ActionDescriptor.EndpointMetadata.Any(em => em is IAllowAnonymous);
                // [EnableQuery] applies the query options to what the action returns.
                var isODataEnabledAction = context.Description.ActionDescriptor.FilterDescriptors.Any(f => f.Filter is EnableQueryAttribute);
                // An ODataQueryOptions parameter has the action apply them itself, to the typed query it pages: $filter, $orderby,
                // $top and $skip. $select and $expand would turn its rows into wrappers it can't cast back, and nothing applies $search.
                var takesODataQueryOptions = context.Description.ActionDescriptor.Parameters.Any(p => p.ParameterType.IsAssignableTo(typeof(ODataQueryOptions)));

                operation.Parameters ??= [];

                if (isAnonymousAction is false)
                {
                    operation.Security =
                    [
                        new OpenApiSecurityRequirement() { [new OpenApiSecuritySchemeReference(bearerSchemeName, context.Document)] = [] }
                    ];
                }

                if (isODataEnabledAction || takesODataQueryOptions)
                {
                    // OpenAPI 3.1 requires a schema (or content) on every parameter.
                    OpenApiParameter[] queryOptions =
                    [
                        new OpenApiParameter() { In = ParameterLocation.Query, Name = "$filter", Schema = new OpenApiSchema { Type = JsonSchemaType.String }, Description = "Filters the results, based on a Boolean condition. (ex. Age gt 25)" },
                        new OpenApiParameter() { In = ParameterLocation.Query, Name = "$select", Schema = new OpenApiSchema { Type = JsonSchemaType.String }, Description = "Returns only the selected properties. (ex. FirstName, LastName)" },
                        new OpenApiParameter() { In = ParameterLocation.Query, Name = "$expand", Schema = new OpenApiSchema { Type = JsonSchemaType.String }, Description = "Include only the selected objects. (ex. Orders, Locations)" },
                        new OpenApiParameter() { In = ParameterLocation.Query, Name = "$search", Schema = new OpenApiSchema { Type = JsonSchemaType.String }, Description = "Finds resources that match a search criteria. (ex. \"search term\")" },
                        new OpenApiParameter() { In = ParameterLocation.Query, Name = "$top", Schema = new OpenApiSchema { Type = JsonSchemaType.Integer }, Description = "Returns only the first n items from a collection. (ex. 10)" },
                        new OpenApiParameter() { In = ParameterLocation.Query, Name = "$skip", Schema = new OpenApiSchema { Type = JsonSchemaType.Integer }, Description = "Skips the first n items from a collection. (ex. 10)" },
                        new OpenApiParameter() { In = ParameterLocation.Query, Name = "$orderby", Schema = new OpenApiSchema { Type = JsonSchemaType.String }, Description = "Orders the results of a query by one or more properties. (ex. Name desc)" }
                    ];

                    operation.Parameters.AddRange(isODataEnabledAction
                        ? queryOptions
                        : [.. queryOptions.Where(option => option.Name is "$filter" or "$orderby" or "$top" or "$skip")]);
                }

                // OData lists about 40 JSON variants per body, which made the document 1 MB; application/json alone describes them.
                foreach (var content in (operation.Responses?.Values.Select(response => response.Content) ?? []).Append(operation.RequestBody?.Content))
                {
                    if (content?.ContainsKey("application/json") is true)
                    {
                        foreach (var mediaType in content.Keys.Where(key => key is not "application/json").ToList())
                        {
                            content.Remove(mediaType);
                        }

                        if (content["application/json"] is OpenApiMediaType { Schema: OpenApiSchema { AnyOf.Count: > 1 } union } json)
                        {
                            var variants = await Task.WhenAll(union.AnyOf.Select(schema => schema.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1, cancellationToken)));

                            if (variants.Distinct().Count() is 1)
                            {
                                json.Schema = union.AnyOf[0];
                            }
                        }
                    }
                }
            });
        });

        services.AddDataProtection()
            .PersistKeysToDbContext<AppDbContext>()
            .ProtectKeysWithCertificate(AppCertificateService.GetActiveAppCertificate(configuration))
            .UnprotectKeysWithAnyCertificate(AppCertificateService.GetAllAppCertificates(configuration));

        AddIdentity(builder);

        var emailSettings = appSettings.Email ?? throw new InvalidOperationException("Email settings are required.");
        var fluentEmailServiceBuilder = services.AddFluentEmail(emailSettings.DefaultFromEmail);
        fluentEmailServiceBuilder.AddSmtpSender(() =>
        {
            var smtpSettings = GetSmtpSettings(configuration) ?? throw new InvalidOperationException("ConnectionStrings:smtp is not set.");

            SmtpClient smtpClient = new(smtpSettings.Host, smtpSettings.Port)
            {
                EnableSsl = smtpSettings.EnableSsl
            };

            if (smtpSettings.HasCredentials)
            {
                smtpClient.Credentials = new NetworkCredential(smtpSettings.UserName, smtpSettings.Password);
            }

            return smtpClient;
        });

        //#if (captcha == "reCaptcha")
        services.AddHttpClient<GoogleRecaptchaService>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(10);
            c.BaseAddress = new Uri("https://www.google.com/recaptcha/");
        });
        //#endif

        services.AddSingleton<ExternalIdTokenValidator>();
        services.AddHttpClient(nameof(ExternalIdTokenValidator), c => c.Timeout = TimeSpan.FromSeconds(10));

        services.AddHttpClient<NugetStatisticsService>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(5);
            c.BaseAddress = new Uri("https://azuresearch-usnc.nuget.org");
        });

        services.AddHttpClient<ResponseCacheService>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(10);
            //#if (cloudflare == true)
            c.BaseAddress = new Uri("https://api.cloudflare.com/client/v4/zones/");
            //#endif
        });

        services.AddHttpClient("Keycloak", c =>
        {
            // With its slash, as a relative address replaces the last segment of a base address without one.
            c.BaseAddress = new Uri($"{configuration["Authentication:Keycloak:KeycloakUrl"]!.TrimEnd('/')}/");
        });

        services.AddFido2(options =>
        {

        });

        // RPID (the WebAuthn RP ID) is resolved PER REQUEST from GetWebAppUrl(): the web app's domain, for the browser
        // and the Windows, Android and iOS apps alike, so a passkey made in one signs in to the others.
        services.AddScoped(sp =>
        {
            var webAppUrl = sp.GetRequiredService<IHttpContextAccessor>()
                .HttpContext!.Request.GetWebAppUrl();

            var options = new Fido2Configuration
            {
                RPID = webAppUrl.Host,
                TimestampDriftTolerance = 1000,
                RPName = "Boilerplate WebAuthn",
                Origins = WebAuthnOrigins.For(webAppUrl, env.IsDevelopment()),
                ServerIcon = new Uri(webAppUrl, "images/icons/bit-logo.png").ToString()
            };

            return options;
        });

        //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers is still marked experimental.
        services.AddHttpClient("AI").RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001

        // Without one of its own, OpenAI's client asks a provider that is over its limit four times at once
        var aiRetryPolicy = new ClientRetryPolicy(maxRetries: 2);

        if (string.IsNullOrWhiteSpace(appSettings.AI?.OpenAI?.ChatApiKey) is false)
        {
            // https://github.com/dotnet/extensions/tree/main/src/Libraries/Microsoft.Extensions.AI.OpenAI#microsoftextensionsaiopenai
#pragma warning disable OPENAI001 // The Responses api's client is still marked experimental.
            var chatClient = services.AddChatClient(sp =>
            {
                var transport = new HttpClientPipelineTransport(sp.GetRequiredService<IHttpClientFactory>().CreateClient("AI"));

                // See AI:OpenAI:ChatUseResponsesApi comment in Server.Api's appsettings.json
                return appSettings.AI.OpenAI.ChatUseResponsesApi
                    ? new OpenAI.Responses.ResponsesClient(credential: new(appSettings.AI.OpenAI.ChatApiKey), options: new()
                    {
                        Endpoint = appSettings.AI.OpenAI.ChatEndpoint,
                        Transport = transport,
                        RetryPolicy = aiRetryPolicy
                    }).AsIChatClient(appSettings.AI.OpenAI.ChatModel)
                    : new OpenAI.Chat.ChatClient(model: appSettings.AI.OpenAI.ChatModel, credential: new(appSettings.AI.OpenAI.ChatApiKey), options: new()
                    {
                        Endpoint = appSettings.AI.OpenAI.ChatEndpoint,
                        Transport = transport,
                        RetryPolicy = aiRetryPolicy
                    }).AsIChatClient();
            });

            if (appSettings.AI.OpenAI.ChatUseResponsesApi)
            {
                // Nothing is kept on the provider's side, as with /v1/chat/completions: the app sends the conversation every time
                // and stores it nowhere but the user's device
                chatClient.ConfigureOptions(options => options.RawRepresentationFactory ??= _ => new OpenAI.Responses.CreateResponseOptions { StoredOutputEnabled = false });
            }
#pragma warning restore OPENAI001

            chatClient.UseLogging()
                // Each round reads the whole prompt again; past them the model answers with what it has
                .UseFunctionInvocation(configure: loop => loop.MaximumIterationsPerRequest = 8)
                .UseOpenTelemetry(configure: c => c.EnableSensitiveData = env.IsDevelopment());
            // .UseDistributedCache()

            //#if (signalR == true)
            builder.AddAppAIAgents();
            //#endif
        }

        if (string.IsNullOrWhiteSpace(appSettings.AI?.OpenAI?.EmbeddingApiKey) is false)
        {
            services.AddEmbeddingGenerator(sp => new OpenAI.Embeddings.EmbeddingClient(model: appSettings.AI.OpenAI.EmbeddingModel, credential: new(appSettings.AI.OpenAI.EmbeddingApiKey), options: new()
            {
                Endpoint = appSettings.AI.OpenAI.EmbeddingEndpoint,
                Transport = new HttpClientPipelineTransport(sp.GetRequiredService<IHttpClientFactory>().CreateClient("AI")),
                RetryPolicy = aiRetryPolicy
            }).AsIEmbeddingGenerator())
            .UseLogging()
            .UseOpenTelemetry(configure: c => c.EnableSensitiveData = env.IsDevelopment());
            // .UseDistributedCache()
        }
        else if (string.IsNullOrWhiteSpace(appSettings.AI?.HuggingFace?.EmbeddingEndpoint) is false)
        {
            services.AddEmbeddingGenerator(sp => new Microsoft.SemanticKernel.Connectors.HuggingFace.HuggingFaceEmbeddingGenerator(
                  new Uri(appSettings.AI.HuggingFace.EmbeddingEndpoint),
                  apiKey: appSettings.AI.HuggingFace.EmbeddingApiKey,
                  httpClient: sp.GetRequiredService<IHttpClientFactory>().CreateClient("AI"), loggerFactory: sp.GetRequiredService<ILoggerFactory>()))
            .UseLogging()
            .UseOpenTelemetry(configure: c => c.EnableSensitiveData = env.IsDevelopment());
            // .UseDistributedCache()
        }

        //#if (signalR == true)
        // Speech in and speech out for the AI chat panel (See ChatbotController.TranscribeSpeech / SynthesizeSpeech).
        // They are Microsoft.Extensions.AI abstractions rather than the browser's Web Speech api, so a phone's web
        // view, a home-screen pwa and the MAUI app all behave the same - Web Speech is missing or crippled in most
        // of them. Each one is optional on its own: with no key the corresponding button is never offered.
#pragma warning disable MEAI001 // ISpeechToTextClient and ITextToSpeechClient are still experimental.
        if (string.IsNullOrWhiteSpace(appSettings.AI?.OpenAI?.SpeechToTextApiKey) is false)
        {
            services.AddSpeechToTextClient(sp => new OpenAI.Audio.AudioClient(model: appSettings.AI.OpenAI.SpeechToTextModel, credential: new(appSettings.AI.OpenAI.SpeechToTextApiKey), options: new()
            {
                Endpoint = appSettings.AI.OpenAI.SpeechToTextEndpoint,
                Transport = new HttpClientPipelineTransport(sp.GetRequiredService<IHttpClientFactory>().CreateClient("AI")),
                RetryPolicy = aiRetryPolicy
            }).AsISpeechToTextClient())
            .UseLogging()
            .UseOpenTelemetry(configure: c => c.EnableSensitiveData = env.IsDevelopment());
        }

        if (string.IsNullOrWhiteSpace(appSettings.AI?.OpenAI?.TextToSpeechApiKey) is false)
        {
            services.AddTextToSpeechClient(sp => new OpenAI.Audio.AudioClient(model: appSettings.AI.OpenAI.TextToSpeechModel, credential: new(appSettings.AI.OpenAI.TextToSpeechApiKey), options: new()
            {
                Endpoint = appSettings.AI.OpenAI.TextToSpeechEndpoint,
                Transport = new HttpClientPipelineTransport(sp.GetRequiredService<IHttpClientFactory>().CreateClient("AI")),
                RetryPolicy = aiRetryPolicy
            }).AsITextToSpeechClient())
            .UseLogging()
            .UseOpenTelemetry(configure: c => c.EnableSensitiveData = env.IsDevelopment());
        }

        // Voice calls (See ChatbotController.StartVoiceCall).
        if (string.IsNullOrWhiteSpace(appSettings.AI?.OpenAI?.RealtimeApiKey) is false)
        {
            services.AddSingleton<Features.Chatbot.VoiceCall.VoiceCallRunner>();
            services.AddSingleton<Features.Chatbot.VoiceCall.OpenAIRealtimeCallClient>();
        }
#pragma warning restore MEAI001
        //#endif
        //#endif

        var hangfireOptions = appSettings.Hangfire ?? throw new InvalidOperationException($"The {nameof(ServerApiSettings.Hangfire)} configuration section is required.");

        // Configure Hangfire to use Redis for persistent background job storage
        services.AddHangfire((sp, hangfireConfiguration) =>
        {
            if (hangfireOptions.UseIsolatedStorage is not true)
            {
                //#if (redis == true)
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                hangfireConfiguration.UseRedisStorage(sp.GetRequiredKeyedService<IConnectionMultiplexer>("redis-persistent"), new RedisStorageOptions
                {
                    Prefix = "Boilerplate:Hangfire:",
                    Db = 1, // Use a dedicated Redis database for Hangfire
                }).WithJobExpirationTimeout(hangfireOptions.JobExpiration);
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#else
                hangfireConfiguration.UseEFCoreStorage(optionsBuilder => AddDbContext(sp, optionsBuilder), new()
                {
                    //#if (database != "MySql")
                    Schema = "jobs",
                    //#endif
                    QueuePollInterval = new TimeSpan(0, 0, 1)
                }).WithJobExpirationTimeout(hangfireOptions.JobExpiration);
                //#endif
            }
            else
            {
                var isRunningInsideDocker = Directory.Exists("/container_volume"); // It's supposed to be a mounted volume named /container_volume
                var appDataDirPath = Path.Combine(isRunningInsideDocker ? "/container_volume" : Directory.GetCurrentDirectory(), "App_Data");
                Directory.CreateDirectory(appDataDirPath);
                hangfireConfiguration.UseEFCoreStorage(optionsBuilder =>
                {
                    optionsBuilder.UseSqlite($"Data Source={Path.Combine(appDataDirPath, "BoilerplateJobDb.db")};");
                }, new()
                {
                    Schema = "jobs",
                    QueuePollInterval = new TimeSpan(0, 0, 1)
                })
                .UseDatabaseCreator()
                .WithJobExpirationTimeout(hangfireOptions.JobExpiration);
            }

            hangfireConfiguration.UseRecommendedSerializerSettings();
            hangfireConfiguration.UseSimpleAssemblyNameTypeSerializer();
            hangfireConfiguration.UseIgnoredAssemblyVersionTypeResolver();
            hangfireConfiguration.SetDataCompatibilityLevel(CompatibilityLevel.Version_180);
            hangfireConfiguration.UseBitBelemetry();
        });

        services.AddHangfireServer(options =>
        {
            options.SchedulePollingInterval = TimeSpan.FromSeconds(5);
            configuration.Bind("Hangfire", options);
        });
    }

    //#if (signalR == true)
    private static void AddAppAIAgents(this WebApplicationBuilder builder)
    {
        //#if (module == "Sales" || module == "Admin")
        builder.AddAIAgent("AnalyzeProductImageAgent", (sp, _) => sp.GetRequiredService<IChatClient>().AsAIAgent(instructions: Features.Chatbot.SystemPromptProvider.GetSystemPrompt(PromptKind.AnalyzeProductImage, sp),
                    name: "AnalyzeProductImageAgent",
                    description: "Checks that a product's picture is a clear photo of something a shop sells, and describes it"), lifetime: ServiceLifetime.Scoped);
        //#endif

        builder.AddAIAgent("SupportAgent", (sp, _) =>
        {
            var aiFunctions = sp.GetRequiredService<AppChatbot>().GetAIFunctions();

            return sp.GetRequiredService<IChatClient>().AsAIAgent(instructions: Features.Chatbot.SystemPromptProvider.GetSystemPrompt(PromptKind.Support, sp),
                    name: "SupportAgent",
                    description: "Provides support and assistance to users", tools: [.. aiFunctions]);
        }, lifetime: ServiceLifetime.Scoped);
    }
    //#endif

    private static void AddIdentity(WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;
        var env = builder.Environment;
        ServerApiSettings appSettings = new();
        configuration.Bind(appSettings);

        services.AddIdentity<User, Features.Identity.Models.Role>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders()
            .AddUserManager<AppUserManager>()
            .AddErrorDescriber<AppIdentityErrorDescriber>()
            .AddUserValidator<DisposableEmailValidator>()
            .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>()
            .AddApiEndpoints()
            .AddSignInManager<AppSignInManager>(); // After AddApiEndpoints, which registers Identity's own.

        // One inbox, one account: an email's lookup key is the inbox it reaches (See AppLookupNormalizer)
        services.Replace(ServiceDescriptor.Singleton<ILookupNormalizer, AppLookupNormalizer>());

        services.AddScoped<UserClaimsService>();
        services.AddScoped<ClaimGrantRules>();
        services.AddSingleton<Features.Audit.AuditActor>();
        //#if (multitenant == true)
        services.AddSingleton<TenantProvider>();
        services.AddSingleton<DomainVerification>();
        services.AddScoped<Features.Tenants.TenantDomains>();
        services.AddScoped<Features.Tenants.TenantDomainsCheckJobRunner>();
        // Replaces the default RoleValidator to scope the role name uniqueness by the role's TenantId.
        services.Replace(ServiceDescriptor.Scoped<IRoleValidator<Features.Identity.Models.Role>, AppRoleValidator>());
        //#endif
        services.AddScoped<IUserConfirmation<User>, AppUserConfirmation>();
        services.AddScoped(sp => (IUserEmailStore<User>)sp.GetRequiredService<IUserStore<User>>());
        services.AddScoped(sp => (IUserPhoneNumberStore<User>)sp.GetRequiredService<IUserStore<User>>());
        services.AddScoped(sp => (AppUserClaimsPrincipalFactory)sp.GetRequiredService<IUserClaimsPrincipalFactory<User>>());

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<Microsoft.AspNetCore.Authentication.BearerToken.BearerTokenOptions>, AppBearerTokenOptionsConfigurator>());
        var authenticationBuilder = services.AddAuthentication(options =>
        {
            options.DefaultScheme = IdentityConstants.BearerScheme;
            options.DefaultChallengeScheme = IdentityConstants.BearerScheme;
            options.DefaultAuthenticateScheme = IdentityConstants.BearerScheme;
        })
        .AddBearerToken(IdentityConstants.BearerScheme /*Check out AppBearerTokenOptionsConfigurator*/ );

        // Tokens issued to external apps over OAuth: same certificate and issuer, different audience. Only the
        // endpoints that opt in accept this scheme.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<JwtBearerOptions>, AppOAuthBearerOptionsConfigurator>());
        authenticationBuilder.AddJwtBearer(AppAuthSchemes.OAUTH_BEARER);

        services.AddAuthorization();

        if (IsSetUp("Google", "ClientId", "ClientSecret"))
        {
            authenticationBuilder.AddGoogle(options =>
            {
                options.SignInScheme = IdentityConstants.ExternalScheme;
                options.AdditionalAuthorizationParameters["prompt"] = "select_account";
                configuration.GetRequiredSection("Authentication:Google").Bind(options);
            });
        }

        if (IsSetUp("GitHub", "ClientId", "ClientSecret"))
        {
            authenticationBuilder.AddGitHub(options =>
            {
                options.SignInScheme = IdentityConstants.ExternalScheme;
                configuration.GetRequiredSection("Authentication:GitHub").Bind(options);
            });
        }

        if (IsSetUp("Twitter", "ConsumerKey", "ConsumerSecret"))
        {
            authenticationBuilder.AddTwitter(options =>
            {
                options.RetrieveUserDetails = true;
                options.SignInScheme = IdentityConstants.ExternalScheme;
                configuration.GetRequiredSection("Authentication:Twitter").Bind(options);
            });
        }

        if (IsSetUp("Apple", "ClientId", "KeyId", "TeamId"))
        {
            authenticationBuilder.AddApple(options =>
            {
                configuration.GetRequiredSection("Authentication:Apple").Bind(options);
                options.UsePrivateKey(configuration["Authentication:Apple:PrivateKey"], env.ContentRootFileProvider);
            });
        }

        if (IsSetUp("AzureAD", "ClientId", "TenantId"))
        {
            authenticationBuilder.AddMicrosoftIdentityWebApp(options =>
            {
                options.SignInScheme = IdentityConstants.ExternalScheme;
                options.Events = new()
                {
                    OnTokenValidated = async context =>
                    {
                        var props = new AuthenticationProperties();
                        props.Items["LoginProvider"] = "AzureAD";
                        await context.HttpContext.SignInAsync(IdentityConstants.ExternalScheme, context.Principal!, props);
                    }
                };
                configuration.GetRequiredSection("Authentication:AzureAD").Bind(options);
            }, openIdConnectScheme: "AzureAD");
        }

        if (IsSetUp("Facebook", "AppId", "AppSecret"))
        {
            authenticationBuilder.AddFacebook(options =>
            {
                options.SignInScheme = IdentityConstants.ExternalScheme;
                configuration.GetRequiredSection("Authentication:Facebook").Bind(options);
            });
        }

        if (IsSetUp("Keycloak", "KeycloakUrl", "Realm", "ClientId"))
        {
            authenticationBuilder.AddOpenIdConnect("Keycloak", options =>
            {
                configuration.GetRequiredSection("Authentication:Keycloak").Bind(options);

                options.Authority = $"{configuration["Authentication:Keycloak:KeycloakUrl"]!.TrimEnd('/')}/realms/{configuration["Authentication:Keycloak:Realm"]}";

                options.ResponseType = "code";
                options.ResponseMode = "query";

                options.Scope.Clear();
                options.Scope.Add("openid");
                options.Scope.Add("profile");
                options.Scope.Add("email");
                options.Scope.Add("offline_access"); // To get refresh tokens

                options.MapInboundClaims = true;
                options.SaveTokens = true;

                options.Prompt = "login"; // Force login every time

                if (env.IsDevelopment())
                {
                    options.RequireHttpsMetadata = false;
                }
            });
        }

        services.ConfigureHttpClientFactoryForExternalIdentityProviders();

        // A provider without one of these fails every request of the app, whether it signs in or not, so the start names it instead.
        bool IsSetUp(string provider, params string[] settings)
        {
            var section = configuration.GetSection($"Authentication:{provider}");

            if (string.IsNullOrWhiteSpace(section[settings[0]]))
                return false;

            var missing = settings.Where(setting => string.IsNullOrWhiteSpace(section[setting])).Select(setting => $"{section.Path}:{setting}").ToArray();

            return missing is [] ? true : throw new InvalidOperationException($"{section.Path}:{settings[0]} is set, so {string.Join(" and ", missing)} must be set too.");
        }
    }

    /// <summary>
    /// Reads a single `key=value` entry out of a `;`-separated connection string.
    /// Trimming and the case-insensitive comparison are required, not cosmetic: connection strings are commonly
    /// written with a space after the separator, and a plain ordinal StartsWith on an untrimmed segment makes
    /// every key after the first invisible - which silently drops SMTP credentials rather than failing loudly.
    /// Only the FIRST '=' is consumed, so values containing '=' (e.g. base64 padding) survive intact.
    /// </summary>
    private static string GetConnectionStringValue(string connectionString, string key, string? defaultValue = null, [CallerArgumentExpression(nameof(connectionString))] string? name = null)
    {
        var prefix = $"{key}=";
        var parts = connectionString.Split(';');
        foreach (var part in parts)
        {
            var trimmedPart = part.Trim();
            if (trimmedPart.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return trimmedPart[prefix.Length..];
        }
        return defaultValue ?? throw new ArgumentException($"{name} has no '{key}'.");
    }

    // [mirror] smtp connection string parsing - keep in sync with:
    // - src/LandingPage/Boilerplate.LandingPage.Server/Features/Email/LandingEmailService.cs
    /// <summary>
    /// The `smtp` connection string, shared by the mail sender and <see cref="SmtpHealthCheck"/>. Null when it isn't set.
    /// </summary>
    private static SmtpSettings? GetSmtpSettings(IConfiguration configuration)
    {
        var smtpConnectionString = configuration.GetConnectionString("smtp");
        if (string.IsNullOrWhiteSpace(smtpConnectionString))
            return null;

        if (Uri.TryCreate(GetConnectionStringValue(smtpConnectionString, "Endpoint", string.Empty), UriKind.Absolute, out var endpoint) is false || endpoint.Host is "")
            throw new InvalidOperationException("ConnectionStrings:smtp has no Endpoint that is an address such as smtp://mail.example.com:587.");

        var port = endpoint.Port is -1 ? 25 : endpoint.Port;
        var userName = GetConnectionStringValue(smtpConnectionString, "UserName", string.Empty);
        var password = GetConnectionStringValue(smtpConnectionString, "Password", string.Empty);

        if (port is 465)
            throw new InvalidOperationException("ConnectionStrings:smtp names port 465, whose encryption .NET's SmtpClient doesn't speak. Use the provider's port 587.");

        if ((userName is "") != (password is ""))
            throw new InvalidOperationException("ConnectionStrings:smtp has only one of UserName and Password. Set both, or neither for a server that needs no sign-in.");

        return new(endpoint.Host, port, userName, password,
            EnableSsl: GetConnectionStringValue(smtpConnectionString, "EnableSsl", port is 587 ? "true" : "false").Equals("false", StringComparison.OrdinalIgnoreCase) is false);
    }

    /// <summary>
    /// A feature that holds personal data registers its source here: what is missing from this list is missing from
    /// every export and every erasure. See <see cref="Features.PersonalData.IPersonalDataSource"/>.
    /// </summary>
    private static IServiceCollection AddPersonalDataServices(this IServiceCollection services)
    {
        services.AddScoped<PersonalDataExportService>();

        services.AddScoped<IPersonalDataSource, IdentityPersonalDataSource>();
        services.AddScoped<IPersonalDataSource, UserSessionsPersonalDataSource>();
        services.AddScoped<IPersonalDataSource, AttachmentsPersonalDataSource>();
        services.AddScoped<IPersonalDataSource, Features.Audit.AuditEntriesPersonalDataSource>();
        //#if (signalR == true)
        services.AddScoped<IPersonalDataSource, Features.Chatbot.SupportRequestsPersonalDataSource>();
        //#endif
        //#if (notification == true)
        services.AddScoped<IPersonalDataSource, PushNotificationsPersonalDataSource>();
        //#endif
        //#if (multitenant == true)
        services.AddScoped<IPersonalDataSource, TenantsPersonalDataSource>();
        //#endif
        //#if (module == "Admin" || module == "Sales")
        services.AddScoped<IPersonalDataSource, ProductReviewsPersonalDataSource>();
        //#endif
        //#if (sample == true || offlineDb == true)
        services.AddScoped<IPersonalDataSource, TodoItemsPersonalDataSource>();
        //#endif
        //#if (offlineDb == true)
        services.AddScoped<IPersonalDataSource, OfflineSyncPersonalDataSource>();
        //#endif

        return services;
    }

    private static WebApplicationBuilder AddServerApiHealthChecks(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;

        ServerApiSettings appSettings = new();
        configuration.Bind(appSettings);

        // Every check carries one of HealthCheckCategories as a tag, which /bitfabric/v1/health reports as the entry's category: a
        // monitor groups a check it doesn't know by it. Give a check of your own one too.
        var healthChecksBuilder = builder.AddDefaultHealthChecks()
            .AddDbContextCheck<AppDbContext>(tags: [HealthCheckCategories.Platform])
            .AddHangfire(setup => setup.MinimumAvailableServers = 1, tags: [HealthCheckCategories.Platform])
            .AddCheck<AppCertificateHealthCheck>("appCertificate", tags: [HealthCheckCategories.Platform])
            // Remote dependencies from here on are bounded and report Degraded, which keeps `/health` at 200 (See
            // MapAppHealthChecks): a provider outage must not drain an otherwise healthy instance.
            // Kept for half of a one-minute monitoring interval, as the websites below: the monitors that read the report,
            // and the app's own /health, share one listing of the bucket in it.
            .AddCachedCheck("fileStorage", HealthCheckCategories.Platform, sp => ActivatorUtilities.CreateInstance<FileStorageHealthCheck>(sp), cacheDuration: TimeSpan.FromSeconds(30), timeout: TimeSpan.FromSeconds(5));

        var smtpSettings = GetSmtpSettings(configuration);

        // What each check talks to, so a monitor shows what lies behind a part (See HealthCheckDependencies): names and
        // host names only, never a key, a connection string or a user name. The stand-in of a check whose settings are
        // missing reports none.
        healthChecksBuilder.TalksTo("smtp", "SMTP", smtpSettings?.Host);
        //#if (filesStorage == "Local")
        healthChecksBuilder.TalksTo("fileStorage", "Local disk");
        //#elif (filesStorage == "AzureBlobStorage")
        healthChecksBuilder.TalksTo("fileStorage", "Azure Blob Storage", configuration.GetConnectionString("azureblobstorage") is { Length: > 0 } azureBlobStorage ? new BlobServiceClient(azureBlobStorage).Uri.Host : null);
        //#elif (filesStorage == "S3")
        var s3Host = configuration.GetConnectionString("s3") is { Length: > 0 } s3 ? HealthCheckDependency.HostOf(GetConnectionStringValue(s3, "Endpoint", "")) : null;
        healthChecksBuilder.TalksTo("fileStorage", s3Host switch
        {
            not null when s3Host.EndsWith(".r2.cloudflarestorage.com", StringComparison.OrdinalIgnoreCase) => "Cloudflare R2",
            not null when s3Host.EndsWith(".amazonaws.com", StringComparison.OrdinalIgnoreCase) => "Amazon S3",
            _ => "S3"
        }, s3Host);
        //#endif

        // Whether the mail reaches inboxes: SPF and DMARC of the sender's domain, read from DNS with no setting of its own.
        // Left out where mail is caught rather than delivered (See EmailDeliverySettings.For).
        var appleSignIn = string.IsNullOrWhiteSpace(configuration["Authentication:Apple:ClientId"]) is false;

        if (EmailDeliverySettings.For(appSettings.Email?.DefaultFromEmail, smtpSettings?.Host, appleSignIn, builder.Environment.IsDevelopment()) is { } emailDelivery)
        {
            // DNS records rarely change. A failing result is never reused, and the lookups keep each answer for its TTL.
            healthChecksBuilder.AddCachedCheck("emailDelivery", HealthCheckCategories.Messaging, _ => new EmailDeliveryHealthCheck(emailDelivery, EmailDeliveryHealthCheck.LookupTxtWithDnsClient),
                cacheDuration: TimeSpan.FromMinutes(30), timeout: TimeSpan.FromSeconds(10));
        }

        // The project's other sites, such as its landing page or a blog, so a monitor reading /health watches them too. Optional,
        // so with none listed there's no entry rather than a missing configuration. No retries: the check reports the first answer.
        if (WebsiteHealthCheck.Read(configuration.GetSection("HealthChecks:Websites")) is { Length: > 0 } websites)
        {
#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers is still marked experimental.
            builder.Services.AddHttpClient(WebsiteHealthCheck.HttpClientName, httpClient => httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(WebsiteHealthCheck.UserAgent))
                .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001

            // The check bounds itself; the registration's timeout only backs that up, as the report would lose what went wrong.
            // A healthy result is kept for half of a one-minute monitoring interval, so a monitor reading once a minute always gets
            // a run of its own and learns a site is down on its next read, while probes in the same half minute share one request.
            var bypassCache = configuration.GetValue("HealthChecks:BypassWebsitesCache", true);

            foreach (var site in websites)
            {
                var name = WebsiteHealthCheck.NameOf(site);

                healthChecksBuilder.AddCachedCheck(name, HealthCheckCategories.Websites, sp => ActivatorUtilities.CreateInstance<WebsiteHealthCheck>(sp, site, bypassCache),
                        cacheDuration: TimeSpan.FromSeconds(30), timeout: WebsiteHealthCheck.CheckTimeout + TimeSpan.FromSeconds(2))
                    .Describe(name, WebsiteHealthCheck.TitleOf(site), about: "A site in HealthChecks:Websites. It answers a GET with a success status, after its redirects.");
            }
        }

        // Outside development, a dependency without its settings gets a stand-in that /bitfabric/v1/health marks as not configured. It reports
        // Healthy, or Degraded with degradedWhenNotConfigured. A project that doesn't use a dependency should remove its code.
        var reportNotConfigured = builder.Environment.IsDevelopment() is false;
        // addCheck gets the tags to register the check with, so it carries the same category as its stand-in.
        void AddCheckIfConfigured(string name, string category, bool configured, string settings, Action<string[]> addCheck, bool degradedWhenNotConfigured = false)
        {
            if (configured)
            {
                addCheck([category]);
            }
            else if (reportNotConfigured)
            {
                healthChecksBuilder.AddNotConfiguredCheck(name, category, settings, degraded: degradedWhenNotConfigured);
            }
        }

        // For checks whose request costs money, a token or a sign in: once per cache period rather than per probe.
        void AddCachedCheckIfConfigured(string name, string category, bool configured, string settings, Func<IServiceProvider, IHealthCheck> factory, TimeSpan cacheDuration, TimeSpan timeout,
            bool degradedWhenNotConfigured = false)
            => AddCheckIfConfigured(name, category, configured, settings, _ => healthChecksBuilder.AddCachedCheck(name, category, factory, cacheDuration, timeout), degradedWhenNotConfigured);

        // Cached, as signing in on every probe can trip the mail provider's brute force protection.
        AddCachedCheckIfConfigured("smtp", HealthCheckCategories.Messaging, smtpSettings is not null, "ConnectionStrings:smtp",
            _ => new SmtpHealthCheck(smtpSettings!), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10), degradedWhenNotConfigured: true);

        // Half a minute, as file storage above: one call to the SMS provider for every monitor reading in it.
        AddCachedCheckIfConfigured("sms", HealthCheckCategories.Messaging, appSettings.Sms?.Configured is true, "Sms",
            sp => ActivatorUtilities.CreateInstance<TwilioHealthCheck>(sp), cacheDuration: TimeSpan.FromSeconds(30), timeout: TimeSpan.FromSeconds(5), degradedWhenNotConfigured: true);
        healthChecksBuilder.TalksTo("sms", "Twilio", "api.twilio.com");

        // Optional, as the SMS still carries the code without them.
        AddCachedCheckIfConfigured("whatsapp", HealthCheckCategories.Messaging, appSettings.WhatsApp?.Configured is true, "WhatsApp",
            sp => ActivatorUtilities.CreateInstance<WhatsAppHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10));
        healthChecksBuilder.TalksTo("whatsapp", "WhatsApp", "graph.facebook.com");

        AddCachedCheckIfConfigured("telegram", HealthCheckCategories.Messaging, appSettings.Telegram?.Configured is true, "Telegram",
            sp => ActivatorUtilities.CreateInstance<TelegramHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10));
        healthChecksBuilder.TalksTo("telegram", "Telegram", "gatewayapi.telegram.org");

        //#if (cloudflare == true)
        AddCachedCheckIfConfigured("cloudflare", HealthCheckCategories.Platform, appSettings.Cloudflare?.Configured is true, "Cloudflare",
            sp => ActivatorUtilities.CreateInstance<CloudflareHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10), degradedWhenNotConfigured: true);
        healthChecksBuilder.TalksTo("cloudflare", "Cloudflare", "api.cloudflare.com");
        //#endif

        //#if (sentry == true)
        AddCachedCheckIfConfigured("sentry", HealthCheckCategories.Integrations, string.IsNullOrWhiteSpace(configuration["Sentry:Dsn"]) is false, "Sentry:Dsn",
            sp => ActivatorUtilities.CreateInstance<SentryHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10), degradedWhenNotConfigured: true);
        // The DSN's host only: its user name is the project's key.
        healthChecksBuilder.TalksTo("sentry", "Sentry", HealthCheckDependency.HostOf(configuration["Sentry:Dsn"]));
        //#endif

        //#if (appInsights == true)
        AddCachedCheckIfConfigured("appInsights", HealthCheckCategories.Integrations, string.IsNullOrWhiteSpace(configuration["ApplicationInsights:ConnectionString"]) is false, "ApplicationInsights:ConnectionString",
            sp => ActivatorUtilities.CreateInstance<AppInsightsHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10), degradedWhenNotConfigured: true);
        // The ingestion endpoint's host only: the connection string's instrumentation key stays out.
        healthChecksBuilder.TalksTo("appInsights", "Azure Application Insights",
            configuration["ApplicationInsights:ConnectionString"] is { Length: > 0 } appInsights ? HealthCheckDependency.HostOf(GetConnectionStringValue(appInsights, "IngestionEndpoint", "")) : null);
        //#endif

        if (string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]) is false || string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_LOGS_ENDPOINT"]) is false
            || configuration.GetBelemetryOtlpEndpoint() is not null)
        {
            healthChecksBuilder.AddCachedCheck("otlp", HealthCheckCategories.Integrations, sp => ActivatorUtilities.CreateInstance<OtlpHealthCheck>(sp),
                cacheDuration: TimeSpan.FromMinutes(1), timeout: TimeSpan.FromSeconds(10))
                .TalksTo("otlp", "OpenTelemetry", HealthCheckDependency.HostOf(configuration["OTEL_EXPORTER_OTLP_LOGS_ENDPOINT"])
                                                  ?? HealthCheckDependency.HostOf(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"])
                                                  ?? HealthCheckDependency.HostOf(configuration.GetBelemetryOtlpEndpoint()));
        }

        if (string.IsNullOrWhiteSpace(configuration["AspireDashboard:Url"]) is false)
        {
            healthChecksBuilder.AddCachedCheck("aspireDashboard", HealthCheckCategories.Integrations, sp => ActivatorUtilities.CreateInstance<AspireDashboardHealthCheck>(sp),
                cacheDuration: TimeSpan.FromMinutes(1), timeout: TimeSpan.FromSeconds(10))
                .TalksTo("aspireDashboard", "Aspire dashboard", HealthCheckDependency.HostOf(configuration["AspireDashboard:Url"]));
        }

        var keycloakBaseUrl = configuration["Authentication:Keycloak:KeycloakUrl"];
        AddCheckIfConfigured("keycloakIdentity", HealthCheckCategories.Identity, string.IsNullOrWhiteSpace(keycloakBaseUrl) is false, "Authentication:Keycloak", tags =>
        {
            healthChecksBuilder.AddUrlGroup(
                new Uri($"{keycloakBaseUrl!.TrimEnd('/')}/realms/{configuration["Authentication:Keycloak:Realm"]}/.well-known/openid-configuration"),
                name: "keycloakIdentity",
                failureStatus: HealthStatus.Degraded,
                tags: tags,
                timeout: TimeSpan.FromSeconds(10),
                configureClient: (_, client) => client.Timeout = TimeSpan.FromSeconds(10));
        });
        healthChecksBuilder.TalksTo("keycloakIdentity", "Keycloak", HealthCheckDependency.HostOf(keycloakBaseUrl));

        // Each asks the provider's token endpoint with the app's own credentials, and a code that doesn't exist where one is needed.
        AddCachedCheckIfConfigured("googleSignIn", HealthCheckCategories.Identity, string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientId"]) is false, "Authentication:Google",
            sp => ActivatorUtilities.CreateInstance<GoogleSignInHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10));
        AddCachedCheckIfConfigured("gitHubSignIn", HealthCheckCategories.Identity, string.IsNullOrWhiteSpace(configuration["Authentication:GitHub:ClientId"]) is false, "Authentication:GitHub",
            sp => ActivatorUtilities.CreateInstance<GitHubSignInHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10));
        AddCachedCheckIfConfigured("twitterSignIn", HealthCheckCategories.Identity, string.IsNullOrWhiteSpace(configuration["Authentication:Twitter:ConsumerKey"]) is false, "Authentication:Twitter",
            sp => ActivatorUtilities.CreateInstance<TwitterSignInHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10));
        AddCachedCheckIfConfigured("facebookSignIn", HealthCheckCategories.Identity, string.IsNullOrWhiteSpace(configuration["Authentication:Facebook:AppId"]) is false, "Authentication:Facebook",
            sp => ActivatorUtilities.CreateInstance<FacebookSignInHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10));

        AddCachedCheckIfConfigured("entraId", HealthCheckCategories.Identity, string.IsNullOrWhiteSpace(configuration["Authentication:AzureAD:ClientId"]) is false, "Authentication:AzureAD",
            sp => ActivatorUtilities.CreateInstance<EntraIdHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10));

        AddCachedCheckIfConfigured("appleSignIn", HealthCheckCategories.Identity, string.IsNullOrWhiteSpace(configuration["Authentication:Apple:ClientId"]) is false, "Authentication:Apple",
            sp => ActivatorUtilities.CreateInstance<AppleSignInHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10));

        // The token endpoints the sign-in checks ask.
        var gitHubDomain = configuration["Authentication:GitHub:EnterpriseDomain"]?.Trim().TrimEnd('/');
        healthChecksBuilder.TalksTo("googleSignIn", "Google", HealthCheckDependency.HostOf(Microsoft.AspNetCore.Authentication.Google.GoogleDefaults.TokenEndpoint))
            .TalksTo("gitHubSignIn", "GitHub", string.IsNullOrWhiteSpace(gitHubDomain) ? "github.com" : HealthCheckDependency.HostOf(gitHubDomain))
            .TalksTo("twitterSignIn", "X", "api.x.com")
            .TalksTo("facebookSignIn", "Facebook", HealthCheckDependency.HostOf(Microsoft.AspNetCore.Authentication.Facebook.FacebookDefaults.TokenEndpoint))
            .TalksTo("entraId", "Microsoft Entra ID", HealthCheckDependency.HostOf(configuration["Authentication:AzureAD:Instance"] ?? "https://login.microsoftonline.com/"))
            .TalksTo("appleSignIn", "Apple", "appleid.apple.com");

        //#if (captcha == "reCaptcha")
        healthChecksBuilder.AddCachedCheck("reCaptcha", HealthCheckCategories.Identity, sp => ActivatorUtilities.CreateInstance<GoogleRecaptchaHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10))
            .TalksTo("reCaptcha", "Google reCAPTCHA", "www.google.com");
        //#endif

        //#if (signalR == true)
        // Azure SignalR is optional in every environment: without it the app serves SignalR itself, so it has no stand-in.
        if (string.IsNullOrWhiteSpace(configuration["Azure:SignalR:ConnectionString"]) is false)
        {
            healthChecksBuilder.AddCachedCheck("azureSignalR", HealthCheckCategories.Messaging, sp => ActivatorUtilities.CreateInstance<Infrastructure.SignalR.AzureSignalRHealthCheck>(sp),
                cacheDuration: TimeSpan.FromMinutes(1), timeout: TimeSpan.FromSeconds(10))
                // The connection string's endpoint only: its access key stays out.
                .TalksTo("azureSignalR", "Azure SignalR Service", HealthCheckDependency.HostOf(GetConnectionStringValue(configuration["Azure:SignalR:ConnectionString"]!, "Endpoint", "")));
        }
        else if (appSettings.ServerApiUrl is { Length: > 0 } serverApiUrl)
        {
            // The check bounds itself; the registration's timeout only backs that up, as the report would lose what went wrong.
            healthChecksBuilder.AddCachedCheck("appHub", HealthCheckCategories.Messaging, _ => new Infrastructure.SignalR.AppHubHealthCheck(serverApiUrl),
                cacheDuration: TimeSpan.FromMinutes(5), timeout: Infrastructure.SignalR.AppHubHealthCheck.CheckTimeout + TimeSpan.FromSeconds(2));
        }
        //#endif

        //#if (notification == true)
        // Of the web push services, only FCM, which Chrome uses, checks the VAPID signature for a subscription it never issued.
        AddCachedCheckIfConfigured("webPush", HealthCheckCategories.Messaging, string.IsNullOrWhiteSpace(appSettings.AdsPushVapid?.PrivateKey) is false, "AdsPushVapid",
            sp => ActivatorUtilities.CreateInstance<WebPushHealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10));

        AddCachedCheckIfConfigured("firebase", HealthCheckCategories.Messaging, string.IsNullOrWhiteSpace(appSettings.AdsPushFirebase?.PrivateKey) is false, "AdsPushFirebase",
            sp => ActivatorUtilities.CreateInstance<PushNotificationHealthCheck>(sp, AdsPushTarget.Android), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10));

        // TestFlight and App Store installs get no push from APNs' sandbox (See PushNotificationHealthCheck).
        var apnsSandbox = builder.Environment.IsDevelopment() is false && appSettings.AdsPushAPNS?.EnvironmentType is APNSEnvironmentType.Development;
        AddCachedCheckIfConfigured("apns", HealthCheckCategories.Messaging, string.IsNullOrWhiteSpace(appSettings.AdsPushAPNS?.P8PrivateKey) is false, "AdsPushAPNS",
            sp => ActivatorUtilities.CreateInstance<PushNotificationHealthCheck>(sp, AdsPushTarget.Ios, apnsSandbox), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10));

        healthChecksBuilder.TalksTo("webPush", "Firebase Cloud Messaging", "fcm.googleapis.com")
            .TalksTo("firebase", "Firebase Cloud Messaging", "fcm.googleapis.com")
            .TalksTo("apns", "Apple Push Notification service", builder.Environment.IsDevelopment() ? "api.sandbox.push.apple.com" : "api.push.apple.com");
        //#endif

        //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
        // Each sends a real, minimal request through the client its feature uses.
        var ai = appSettings.AI;
        void AddAICheck<THealthCheck>(string name, bool configured, string settings) where THealthCheck : IHealthCheck
            => AddCachedCheckIfConfigured(name, HealthCheckCategories.AI, configured, settings, sp => ActivatorUtilities.CreateInstance<THealthCheck>(sp), cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(20));

        AddAICheck<AIChatAgentHealthCheck>("aiChat", string.IsNullOrWhiteSpace(ai?.OpenAI?.ChatApiKey) is false, "AI:OpenAI:ChatApiKey");
        AddAICheck<AIEmbeddingHealthCheck>("aiEmbedding", string.IsNullOrWhiteSpace(ai?.OpenAI?.EmbeddingApiKey) is false || string.IsNullOrWhiteSpace(ai?.HuggingFace?.EmbeddingEndpoint) is false, "AI:OpenAI:EmbeddingApiKey or AI:HuggingFace:EmbeddingEndpoint");
        //#if (signalR == true)
        AddAICheck<SpeechToTextHealthCheck>("aiSpeechToText", string.IsNullOrWhiteSpace(ai?.OpenAI?.SpeechToTextApiKey) is false, "AI:OpenAI:SpeechToTextApiKey");
        AddAICheck<TextToSpeechHealthCheck>("aiTextToSpeech", string.IsNullOrWhiteSpace(ai?.OpenAI?.TextToSpeechApiKey) is false, "AI:OpenAI:TextToSpeechApiKey");
        AddAICheck<Features.Chatbot.VoiceCall.RealtimeHealthCheck>("aiRealtime", string.IsNullOrWhiteSpace(ai?.OpenAI?.RealtimeApiKey) is false, "AI:OpenAI:RealtimeApiKey");
        //#endif

        // Each speaks the OpenAI API: to OpenAI itself, unless its endpoint is set to another service that speaks it.
        void TalksToOpenAI(string name, Uri? endpoint, string? model)
        {
            var host = HealthCheckDependency.HostOf(endpoint) ?? "api.openai.com";
            healthChecksBuilder.TalksTo(name, host.Equals("api.openai.com", StringComparison.OrdinalIgnoreCase) ? "OpenAI" : "OpenAI-compatible API", host, model);
        }

        TalksToOpenAI("aiChat", ai?.OpenAI?.ChatEndpoint, ai?.OpenAI?.ChatModel);
        if (string.IsNullOrWhiteSpace(ai?.OpenAI?.EmbeddingApiKey) is false)
        {
            TalksToOpenAI("aiEmbedding", ai?.OpenAI?.EmbeddingEndpoint, ai?.OpenAI?.EmbeddingModel);
        }
        else
        {
            healthChecksBuilder.TalksTo("aiEmbedding", "Hugging Face", HealthCheckDependency.HostOf(ai?.HuggingFace?.EmbeddingEndpoint));
        }
        //#if (signalR == true)
        TalksToOpenAI("aiSpeechToText", ai?.OpenAI?.SpeechToTextEndpoint, ai?.OpenAI?.SpeechToTextModel);
        TalksToOpenAI("aiTextToSpeech", ai?.OpenAI?.TextToSpeechEndpoint, ai?.OpenAI?.TextToSpeechModel);
        TalksToOpenAI("aiRealtime", ai?.OpenAI?.RealtimeEndpoint, ai?.OpenAI?.RealtimeModel);
        //#endif
        //#endif

        return builder;
    }
}
