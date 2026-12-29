//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Configuration;

/// <summary>What a source of configuration is, which decides how the stack draws it.</summary>
public enum ConfigurationLayerKind
{
    /// <summary>An appsettings file every environment reads.</summary>
    File,

    /// <summary>The appsettings file of the environment the app runs in; {environment} in its name is that environment.</summary>
    EnvironmentFile,

    /// <summary>A source only a developer's machine has.</summary>
    DevelopmentOnly,

    /// <summary>What the place the app runs in hands it: environment variables, arguments, a file fetched at start.</summary>
    Runtime
}

/// <summary>A source of configuration in a host's stack, and what it brings.</summary>
public sealed record ConfigurationLayer(string Source, string Adds, ConfigurationLayerKind Kind = ConfigurationLayerKind.File);

/// <summary>An app or server that builds its configuration, and its sources from the lowest priority to the highest.</summary>
public sealed record ConfigurationHost(string Key, string Name, string Runs, ConfigurationLayer[] Layers);

/// <summary>A settings class, the project it lives in and how deep it sits under SharedSettings.</summary>
public sealed record ConfigurationClass(string Name, string Project, int Depth, string Reads);

/// <summary>
/// What the Configuration (appsettings.json) board shows, read from the appsettings files, the two
/// IConfigurationBuilderExtensions that stack them and the settings classes that read them. Each part sits in the
/// template's conditions of the files it describes, so a project sees only its own options.
/// </summary>
public static class ConfigurationFacts
{
    public const string ClientBuilderFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Extensions/IConfigurationBuilderExtensions.cs";
    public const string SharedBuilderFile = "src/Shared/Infrastructure/Extensions/IConfigurationBuilderExtensions.cs";
    public const string ServerAddressFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Extensions/IConfigurationExtensions.cs";
    public const string SharedSettingsFile = "src/Shared/appsettings.json";
    public const string SharedDevelopmentFile = "src/Shared/appsettings.Development.json";
    public const string ClientCoreSettingsFile = "src/Client/Boilerplate.Client.Core/appsettings.json";
    public const string ClientMauiSettingsFile = "src/Client/Boilerplate.Client.Maui/appsettings.json";
    public const string ServerApiSettingsFile = "src/Server/Boilerplate.Server.Api/appsettings.json";
    public const string ServerApiDevelopmentFile = "src/Server/Boilerplate.Server.Api/appsettings.Development.json";
    public const string ServerApiSettingsClassFile = "src/Server/Boilerplate.Server.Api/ServerApiSettings.cs";
    public const string ServerApiServicesFile = "src/Server/Boilerplate.Server.Api/Program.Services.cs";
    public const string EmailJobsFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Services/EmailServiceJobsRunner.cs";
    public const string CspFile = "src/Client/Boilerplate.Client.Core/Components/Layout/ContentSecurityPolicy.razor.cs";
    public const string ServerWebProgramFile = "src/Server/Boilerplate.Server.Web/Program.cs";
    public const string AppEnvironmentFile = "src/Shared/Infrastructure/Services/AppEnvironment.cs";
    public const string BuildPropsFile = "src/Directory.Build.props";
    public const string CdFile = ".github/workflows/cd-template.yml";
    public const string SecretScanningFile = ".github/secret_scanning.yml";
    public const string GitleaksFile = ".gitleaks.toml";
    //#if (aspire == true)
    public const string AppHostDevelopmentFile = "src/Server/Boilerplate.Server.AppHost/appsettings.Development.json";
    //#endif

    //#if (api == "Integrated")
    public const string ServerAddress = "http://localhost:5030/";
    public const string WebAppUrlValue = "null";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string ServerAddress = "http://localhost:5031/";
    public const string WebAppUrlValue = "\"http://localhost:5030/\"";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    /// <summary>Each project's appsettings files and who reads them.</summary>
    public static readonly string[][] Projects =
    [
        ["`Shared`", "every client and every server"],
        ["`Client.Core`", "every client, and Server.Web"],
        ["`Client.Web`", "the browser app, and Server.Web for Blazor Server and pre-rendering"],
        ["`Client.Maui`", "the Android, iOS and Mac app, and the MAUI app on Windows"],
        ["`Client.Windows`", "the Windows app"],
        ["`Client.Linux`", "the Linux app, which builds Client.Maui's code but reads these instead of Client.Maui's files"],
        //#if (api == "Integrated")
        ["`Server.Api`", "Server.Web, which hosts the api"],
        ["`Server.Web`", "nobody: it has no files of its own and reads Server.Api's"],
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["`Server.Api`", "the api server"],
        ["`Server.Web`", "the web server"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        //#if (aspire == true)
        ["`Server.AppHost`", "only the app host, which starts everything locally; it has no Production file"],
        //#endif
    ];

    private const string SharedAdds = "what every app and server shares: your company, logging, telemetry, the memory cache";
    private const string ClientCoreAdds = "what every client reads: ServerAddress, the status page";
    private const string EnvironmentAdds = "this environment's overrides of the file above it";
    private const string UserSecretsAdds = "in Development only: values only your machine has, kept outside the repository";
    private const string EnvironmentVariablesAdds = "a deployment's values: ConnectionStrings__smtp sets ConnectionStrings:smtp";

    /// <summary>The apps and servers, each with its sources from the lowest priority to the highest.</summary>
    public static readonly ConfigurationHost[] Hosts =
    [
        new("server-web", "Server.Web", "Blazor Server, pre-rendering" + ServerWebRunsToo, [
            new("Shared/appsettings.json", SharedAdds),
            new("Shared/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Client.Core/appsettings.json", ClientCoreAdds),
            new("Client.Core/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Client.Web/appsettings.json", "the web client's own, which the server renders too"),
            new("Client.Web/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            //#if (api == "Integrated")
            new("Server.Api/appsettings.json, linked into Server.Web", "the server's: connection strings, identity, email, sign-in providers, the render mode"),
            new("Server.Api/appsettings.{environment}.json, linked", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new("Server.Web/appsettings.json", "the web server's: the render mode, trusted origins, forwarded headers"),
            new("Server.Web/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new("dotnet user-secrets", UserSecretsAdds, ConfigurationLayerKind.DevelopmentOnly),
            new("Environment variables", EnvironmentVariablesAdds, ConfigurationLayerKind.Runtime),
            new("Command-line arguments", "--Key=value as it starts", ConfigurationLayerKind.Runtime)
        ]),
        //#if (api == "Standalone")
        new("server-api", "Server.Api", "the api, on a server of its own", [
            new("Shared/appsettings.json", SharedAdds),
            new("Shared/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Server.Api/appsettings.json", "the api's: connection strings, identity, email, sign-in providers"),
            new("Server.Api/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("dotnet user-secrets", UserSecretsAdds, ConfigurationLayerKind.DevelopmentOnly),
            new("Environment variables", EnvironmentVariablesAdds, ConfigurationLayerKind.Runtime),
            new("Command-line arguments", "--Key=value as it starts", ConfigurationLayerKind.Runtime)
        ]),
        //#endif
        new("client-web", "Client.Web", "the browser app (Blazor WebAssembly)", [
            new("Shared/appsettings.json", SharedAdds),
            new("Shared/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Client.Core/appsettings.json", ClientCoreAdds),
            new("Client.Core/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Client.Web/appsettings.json", "the browser app's own"),
            new("Client.Web/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Client.Web/wwwroot/appsettings.json", "none by default; one you add is fetched as the app starts", ConfigurationLayerKind.Runtime),
            new("Client.Web/wwwroot/appsettings.{environment}.json", "the same, for one environment", ConfigurationLayerKind.Runtime)
        ]),
        new("client-maui", "Client.Maui", "Android, iOS, Mac and the MAUI app on Windows", [
            new("Shared/appsettings.json", SharedAdds),
            new("Shared/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Client.Core/appsettings.json", ClientCoreAdds),
            new("Client.Core/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Client.Maui/appsettings.json", "the MAUI app's own: WebAppUrl"),
            new("Client.Maui/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile)
        ]),
        new("client-windows", "Client.Windows", "the Windows app", [
            new("Shared/appsettings.json", SharedAdds),
            new("Shared/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Client.Core/appsettings.json", ClientCoreAdds),
            new("Client.Core/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Client.Windows/appsettings.json", "the Windows app's own: WebAppUrl, updates"),
            new("Client.Windows/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Environment variables", "of the PC it runs on", ConfigurationLayerKind.Runtime)
        ]),
        new("client-linux", "Client.Linux", "the Linux app", [
            new("Shared/appsettings.json", SharedAdds),
            new("Shared/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Client.Core/appsettings.json", ClientCoreAdds),
            new("Client.Core/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile),
            new("Client.Linux/appsettings.json", "the Linux app's own: WebAppUrl, updates; Client.Maui's files aren't read"),
            new("Client.Linux/appsettings.{environment}.json", EnvironmentAdds, ConfigurationLayerKind.EnvironmentFile)
        ])
    ];

    //#if (api == "Integrated")
    private const string ServerWebRunsToo = " and the api";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    private const string ServerWebRunsToo = "";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    /// <summary>The settings classes, each under the one it extends.</summary>
    public static readonly ConfigurationClass[] Classes =
    [
        new("SharedSettings", "Shared", 0, "what Shared's files hold"),
        new("ClientCoreSettings", "Client.Core", 1, "+ ServerAddress, WebAppUrl, StatusPageSummaryUrl"),
        new("ClientWebSettings", "Client.Web", 2, "+ the web client's own"),
        new("ServerWebSettings", "Server.Web", 3, "+ WebAppRender, TrustedOrigins, llms.txt, security.txt"),
        new("ClientMauiSettings", "Client.Maui", 2, "nothing of its own yet; in the Linux app, + LinuxUpdate, from Client.Linux's ClientMauiSettings.Linux.cs"),
        new("ClientWindowsSettings", "Client.Windows", 2, "+ WindowsUpdate"),
        new("ServerSharedSettings", "Server.Shared", 1, "+ TrustedOrigins, ResponseCaching, AppStores"),
        new("ServerApiSettings", "Server.Api", 2, "+ Identity, Email, Sms, Hangfire, OAuth and the rest")
    ];

    public static readonly GuideExcerpt ClientBuilder = new(ClientBuilderFile, """
        public IConfigurationBuilder AddClientConfigurations(string clientEntryAssemblyName)
        {
            // ...
            configBuilder.AddJsonStream(sharedAssembly.GetManifestResourceStream("Boilerplate.Shared.appsettings.json")!);

            var envSharedAppSettings = sharedAssembly.GetManifestResourceStream($"Boilerplate.Shared.appsettings.{AppEnvironment.Current}.json");
            if (envSharedAppSettings != null)
            {
                configBuilder.AddJsonStream(envSharedAppSettings);
            }

            // ... the same for Client.Core, then for the entry project: Client.Web, Client.Maui, Client.Windows or Client.Linux

            // On a server, ASP.NET Core's own sources go after these, so they win:
            foreach (var source in configBuilder.Sources.Union(originalSources))
            {
                builder.Sources.Add(source);
            }
        }
        """, [4, 6, 15, 17]);

    public static readonly GuideExcerpt ServerWebProgram = new(ServerWebProgramFile, """
        var builder = WebApplication.CreateBuilder(options: new()
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory
        });

        AppEnvironment.Set(builder.Environment.EnvironmentName);

        builder.Configuration.AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web");
        """, [7, 9]);

    public static readonly GuideExcerpt SharedLogging = new(SharedSettingsFile, """
        {
            "Logging": {
                "LogLevel": {
                    "Default": "Warning",
                    "Microsoft.Hosting.Lifetime": "Information",
                    "Microsoft.EntityFrameworkCore.Database.Command": "Information"
                },
                "Console": {
                    "Comment": "Console logging for Server.Web, Server.Api and Client.Maui (Device loggers for Android and iOS)",
                    "LogLevel": {
                        "Default": "Warning",
                        // ...
                    }
                },
                // ... a section like Console's for each logger: Belemetry, EventLog, BevTools, DiagnosticLogger and the rest
            },
            "MemoryCache": {
                "SizeLimit": 268435456,
                "SizeLimit__Comment": "Total capacity of the L1 cache, in bytes (256 MB)."
            }
        }
        """, [4, 11]);

    public static readonly GuideExcerpt SharedDevelopment = new(SharedDevelopmentFile, """
        {
            "Logging": {
                "LogLevel": {
                    "Default": "Information",
                    "Polly": "Warning",
                    "Microsoft.AspNetCore*": "Warning",
                    "System.Net.Http.HttpClient.*.LogicalHandler": "Warning"
                },
                "Console": {
                    "LogLevel": {
                        "Default": "Information",
                        // ...
                    }
                },
                // ... the same for each logger's own section
            }
        }
        """, [4, 11]);

    public static readonly GuideExcerpt ClientCore = new(ClientCoreSettingsFile, $$"""
        {
            "ServerAddress": "{{ServerAddress}}",
            "ServerAddress_Comment": "If you're running Boilerplate.Server.Web project, then you can also use relative urls such as / for Blazor Server and WebAssembly",
            "StatusPageSummaryUrl": null,
            // ...
        }
        """, [2, 3]);

    public static readonly GuideExcerpt AndroidAddress = new(ServerAddressFile, """
        if (AppEnvironment.IsDevelopment() &&
            AppPlatform.IsAndroid &&
            serverAddress.Contains("localhost", StringComparison.InvariantCultureIgnoreCase))
        {
            const string androidEmulatorDevMachineIP = "10.0.2.2"; // Special alias to your host loopback interface in Android Emulators
            serverAddress = serverAddress.Replace("localhost", androidEmulatorDevMachineIP, StringComparison.InvariantCultureIgnoreCase);
        }
        """, [5, 6]);

    public static readonly GuideExcerpt MauiWebAppUrl = new(ClientMauiSettingsFile, $$"""
        {
            "WebAppUrl": {{WebAppUrlValue}},
            "WebAppUrl_Comment": "When the maui app sends a request to the API server, and the API server and web app are hosted on different URLs, the origin of the generated links (e.g., email confirmation links) will depend on `WebAppUrl` value."
        }
        """, [2]);

    public static readonly GuideExcerpt ServerApi = new(ServerApiSettingsFile, """
        {
            "ConnectionStrings": {
                "Development_Comment": "appsettings.Development.json holds the local development values, the passwords of the local containers included. Every other environment sets its own.",
                // ... the database's, the files storage's and the caches'
                "smtp": null,
                "smtp_Comment": "Endpoint=smtp://host:port;UserName=...;Password=... You can also use https://ethereal.email/create for testing purposes."
            },
            "Identity": {
                "Audience": "Boilerplate",
                "BearerTokenExpiration": "0.00:05:00",
                "BearerTokenExpiration_Comment": "BearerTokenExpiration used as JWT's expiration claim, access token's expires in and cookie's max age. Format: D.HH:mm:ss",
                "RefreshTokenExpiration": "14.00:00:00",
                "MaxPrivilegedSessionsCount": 3,
                "MaxPrivilegedSessionsCount_Comment": "Is the maximum number of concurrent privileged sessions a user can have.",
                // ...
            },
            "Email": {
                "DefaultFromEmail": null,
                "DefaultFromEmail_Comment": "The address the app's emails are sent from. It is required, and your SMTP provider has to have verified it."
            },
            // ... AI, Sms, Hangfire, the sign-in providers, TrustedOrigins, ForwardedHeaders and the rest
        }
        """, [5, 10, 18]);

    public static readonly GuideExcerpt ServerApiDevelopment = new(ServerApiDevelopmentFile, """
        {
            "ConnectionStrings": {
                // ... the local database, files storage and caches
                "smtp": "Endpoint=smtp://smtp.ethereal.email:587;UserName=lonie.runolfsson77@ethereal.email;Password=z8GYYmEzGEUvcDmQRU",
                "smtp_Comment": "A sample that shows the format rather than a working mailbox: ethereal.email deletes its accounts after a while, and this one no longer signs in. Create your own at https://ethereal.email/create. When the app host runs, its Mailpit catches every email instead. The server refuses ethereal.email outside Development."
            },
            "DetailedErrors": true,
            "Email": {
                "DefaultFromEmail": "DoNotReply@example.com"
            },
            "Authentication": {
                "Keycloak": {
                    "Realm": "dev",
                    "ClientId": "Boilerplate",
                    "ClientSecret": "secret",
                    "Keycloak_Comment": "The realm the app host's Keycloak container imports (See the app host's Realms folder)."
                }
            }
        }
        """, [4, 5]);

    public static readonly GuideExcerpt LeftOut = new(BuildPropsFile, """
        <!-- src/Directory.Build.props: set for every environment but Development -->
        <DevelopmentAppSettings Condition="'$(Environment)' != 'Development'">appsettings.Development.json</DevelopmentAppSettings>

        <!-- Shared and each client project: the files are built into the app, without it -->
        <Content Remove="appsettings*.json" />
        <EmbeddedResource Include="appsettings*.json" Exclude="$(DevelopmentAppSettings)" />

        <!-- each server project: never published -->
        <Content Update="$(DevelopmentAppSettings)" CopyToPublishDirectory="Never" />
        """, [2, 6, 9]);

    public static readonly GuideExcerpt Refused = new(ServerApiSettingsClassFile, """
        if (AppEnvironment.IsDevelopment() is false)
        {
            // Matched on the host, not on the shipped literal: editing the sample's user name or password still leaves
            // every outgoing mail - confirmation codes and magic links included - in a public shared test mailbox.
            if (ConnectionStrings?.GetValueOrDefault("smtp")?.Contains("ethereal.email", StringComparison.OrdinalIgnoreCase) is true)
            {
                throw new InvalidOperationException("The smtp connection string still points at the shared ethereal.email test mailbox. Please set it in the server's appsettings.json file.");
            }

            // ... the same for the other sample keys
        }
        """, [1, 5, 7]);

    public static readonly GuideExcerpt CdRefuses = new(CdFile, """
        - name: Refuse to deploy as Development
          run: |
            if [[ "${ENV_NAME,,}" == development ]]; then
              echo "::error::An environment to deploy to can't be named Development. Name it Test, Production or another name of its own."
              exit 1
            fi
        """, [3]);

    //#if (aspire == true)
    public static readonly GuideExcerpt AppHostComment = new(AppHostDevelopmentFile, """
        {
            "Parameters": {
                // ... a password per container
                "keycloak-password": "P@ssw0rd",
                "Comment": "You might need to delete the docker volumes to apply changes to the passwords"
            }
        }
        """, [5]);
    //#endif

    //#if (ads == true)
    public static readonly GuideExcerpt AdsComment = new(ClientCoreSettingsFile, """
        {
            "AdUnitPath": "/22639388115/rewarded_web_example",
            "AdUnitPath__Comment": "The advertisement's unit path of the google ads from the Google Ad Manager panel."
        }
        """, [3]);
    //#endif

    public static readonly GuideExcerpt SettingsClass = new(ServerApiSettingsClassFile, """
        public partial class ServerApiSettings : ServerSharedSettings
        {
            [Required]
            [ValidateObjectMembers]
            public AppIdentityOptions Identity { get; set; } = default!;

            [Required]
            [ValidateObjectMembers]
            public EmailOptions Email { get; set; } = default!;

            [Required]
            public string UserProfileImagesDir { get; set; } = default!;

            public HangfireOptions? Hangfire { get; set; }
            // ...
        }

        public partial class EmailOptions
        {
            [Required, EmailAddress]
            public string DefaultFromEmail { get; set; } = default!;
        }
        """, [1, 4, 5, 8, 9, 21]);

    public static readonly GuideExcerpt Registration = new(ServerApiServicesFile, """
        services.AddSingleton<IValidateOptions<ServerApiSettings>, ServerApiSettingsValidator>();
        services.AddOptions<ServerApiSettings>()
            .Bind(configuration)
            .ValidateOnStart();

        services.AddSingleton(sp =>
        {
            ServerApiSettings settings = new();
            configuration.Bind(settings);
            return settings;
        });
        """, [1, 3, 4, 6, 9]);

    public static readonly GuideExcerpt Injected = new(EmailJobsFile, """
        public partial class EmailServiceJobsRunner
        {
            [AutoInject] private ServerApiSettings appSettings = default!;

            public async Task SendEmailJob(string toEmailAddress, string toName, string subject, string body, ...)
            {
                var defaultFromEmail = appSettings.Email!.DefaultFromEmail;
                // ...
            }
        }
        """, [3, 7]);

    public static readonly GuideExcerpt RawConfiguration = new(CspFile, """
        [AutoInject] private ClientCoreSettings settings = default!;
        [AutoInject] private IConfiguration configuration = default!;

        // ...
        var webAppUrl = settings.WebAppUrl?.ToString();
        // ...
        else if (configuration["OTEL_EXPORTER_OTLP_PROTOCOL"]?.Trim().ToLowerInvariant() is not "grpc"
            && Uri.TryCreate(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"], UriKind.Absolute, out var otlpEndpoint))
        """, [1, 2, 5, 7, 8]);

    public static readonly GuideExcerpt Validator = new(ServerApiSettingsClassFile, """
        public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var validationResults = base.Validate(validationContext).ToList();

            if (Identity.UnconfirmedUsersRetention <= TimeSpan.Zero)
            {
                validationResults.Add(new ValidationResult($"{nameof(AppIdentityOptions.UnconfirmedUsersRetention)} must be greater than zero.", [nameof(Identity)]));
            }
            // ...
            return validationResults;
        }

        [OptionsValidator]
        public partial class ServerApiSettingsValidator : IValidateOptions<ServerApiSettings>
        {
        }
        """, [1, 7, 13, 14]);

    public static readonly GuideExcerpt EnvironmentBuild = new(BuildPropsFile, """
        <Environment Condition="'$(Environment)' == '' AND '$(Configuration)' == 'Release'">Production</Environment>
        <Environment Condition="'$(Environment)' == '' AND  $(Configuration.Contains('Debug'))">Development</Environment>

        <DefineConstants>$(DefineConstants);$(Environment);$(Configuration)</DefineConstants>
        """, [1, 2, 4]);

    /// <summary>What each of a project's appsettings.Development.json holds, in this project's options.</summary>
    public static readonly string[][] DevelopmentValues =
    [
        ["`Server.Api`", "local connection strings, with the passwords of the local containers; a sample ethereal.email login and sender; the Keycloak realm's client; `DetailedErrors`"],
        //#if (captcha == "reCaptcha")
        ["`Server.Api` and `Client.Core`", "the reCAPTCHA secret and site keys that work on `localhost`"],
        //#endif
        //#if (notification == true)
        ["`Server.Api` and `Client.Web`", "the sample web push key pair"],
        //#endif
        //#if (api == "Integrated")
        ["`Server.Api`", $"the render mode, `BlazorServer`, where the other environments get `{BlazorModesFacts.DeployedBlazorMode}`"],
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["`Server.Web`", $"the render mode, `BlazorServer`, where the other environments get `{BlazorModesFacts.DeployedBlazorMode}`; `DetailedErrors`"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        //#if (aspire == true)
        ["`Server.AppHost`", "the passwords of the containers it starts"],
        //#endif
        ["`Shared`", "more detailed logging: `Information` where the others log `Warning`"]
    ];

    public static readonly BoardSource[] Sources =
    [
        new(SharedSettingsFile),
        new(SharedDevelopmentFile),
        new(ClientCoreSettingsFile),
        new(ClientMauiSettingsFile),
        new(ServerApiSettingsFile),
        new(ServerApiDevelopmentFile),
        //#if (aspire == true)
        new(AppHostDevelopmentFile),
        //#endif
        new(ClientBuilderFile),
        new(SharedBuilderFile),
        new(ServerWebProgramFile),
        new(ServerAddressFile),
        new(ServerApiSettingsClassFile),
        new(ServerApiServicesFile),
        new(EmailJobsFile),
        new(CspFile),
        new(AppEnvironmentFile),
        new(BuildPropsFile),
        new(CdFile),
        new(SecretScanningFile),
        new(GitleaksFile),
        new("Configuration in ASP.NET Core", "https://learn.microsoft.com/aspnet/core/fundamentals/configuration/"),
        new("Options validation source generator", "https://learn.microsoft.com/dotnet/core/extensions/options-validation-generator")
    ];
}
