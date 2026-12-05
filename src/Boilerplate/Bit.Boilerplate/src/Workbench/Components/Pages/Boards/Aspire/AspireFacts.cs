//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Aspire;

/// <summary>
/// A resource of the app host's application model: its name in the dashboard, what it is, whether it is the project's own
/// code (run natively), a container or a file, whether it waits to be started from the dashboard, and whether it exists only
/// while the app runs on a developer's machine.
/// </summary>
public sealed record AspireResource(string Name, string What, AspireResourceKind Kind, bool StartsByHand = false, bool RunOnly = false);

/// <summary>How a resource of the application model runs on a developer's machine.</summary>
public enum AspireResourceKind
{
    Project,
    Container,
    File
}

/// <summary>A moment in the life of the persistent containers: when, and what happens to the containers then.</summary>
public sealed record AspireLifeStep(string IconName, string When, string What, bool IsStop = false);

/// <summary>
/// What the .NET Aspire board shows, read from the app host (`src/Server/Boilerplate.Server.AppHost`), its packages and bit
/// CLI's commands. The excerpts are the project's code, trimmed to the lines a block is about, in the template's conditions of
/// what they describe: the database, Redis, the files storage, a standalone api and Cloudflare.
/// </summary>
public static class AspireFacts
{
    public const string AppHostFolder = "src/Server/Boilerplate.Server.AppHost";
    public const string ProgramFile = AppHostFolder + "/Program.cs";
    public const string ExtensionsFile = AppHostFolder + "/Infrastructure/Extensions/IDistributedApplicationBuilderExtensions.cs";
    public const string PublishingFile = AppHostFolder + "/Infrastructure/Extensions/DockerComposePublishingExtensions.cs";
    public const string KeeperFile = AppHostFolder + "/Infrastructure/Services/ContainersKeeper.cs";
    public const string RuntimeFile = AppHostFolder + "/Infrastructure/Services/ContainerRuntime.cs";
    public const string ProjectFile = AppHostFolder + "/Boilerplate.Server.AppHost.csproj";
    public const string SettingsFile = AppHostFolder + "/appsettings.Development.json";
    public const string LaunchSettingsFile = AppHostFolder + "/Properties/launchSettings.json";
    public const string AspireConfigFile = "aspire.config.json";
    public const string PackagesFile = "src/Directory.Packages.props";
    public const string DevContainerFile = ".devcontainer/devcontainer.json";
    public const string DeploySkillFile = ".github/agents/deploy.agent.md";
    public const string TemplateDiffSkillFile = ".github/agents/template-diff.agent.md";

    //#if (aspire == true)
    /// <summary>What opens the board: nothing, as the project has the app host it describes.</summary>
    public static readonly GuidePart[] Intro = [];

    public static readonly GuideRecap[] IntroRecap = [];
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    /// <summary>What opens the board in a project created without the app host it describes.</summary>
    public static readonly GuidePart[] Intro =
    [
        new GuideCallout(true, "This project has no app host",
            "It was created with `--aspire false`, so it has no `Boilerplate.Server.AppHost` project and no `aspire.config.json`: every file of the app host this board names is not in your tree. The board stays as the reference for what .NET Aspire would add, so you can decide whether to adopt it later: the `template-diff` skill (`.github/agents/template-diff.agent.md`) brings it in, or create the project again with `--aspire true`, or add an app host project by hand.")
    ];

    public static readonly GuideRecap[] IntroRecap =
    [
        new(BitIconName.Info, "This project was created without .NET Aspire; the template-diff skill brings it in.")
    ];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    // The project that hosts the api: Server.Web itself, unless the api runs on its own.
    //#if (api == "Integrated")
    public const string ApiProject = "serverWebProject";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string ApiProject = "serverApiProject";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    // The database the app host runs, and how a developer reaches it.
    //#if (database == "SqlServer")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DatabaseVariable = "sqlDatabase";
    public const string DatabaseAdd = "AddSqlServer";

    public static readonly AspireResource[] DatabaseResources =
    [
        new("sqlserver", "SQL Server 2025, which has vector search, with the database mssqldb", AspireResourceKind.Container)
    ];

    public static readonly string[] DatabaseSettings =
    [
        "    \"sqlserver-password\": \"P@ssw0rd\",",
        "    \"sqlserver__Comment\": \"The username is `sa` by default\","
    ];

    public static readonly string[][] DatabasePackages =
    [
        ["`Aspire.Hosting.SqlServer`", "SQL Server, as a container"],
        ["`CommunityToolkit.Aspire.Hosting.SqlServer.Extensions`", "`WithDbGate` for SQL Server"]
    ];

    public static readonly string[] DatabaseConnect =
    [
        "Any database tool connects too: SSMS, Azure Data Studio, DBeaver and the like.",
        "Server: `localhost`, on the port the dashboard shows for `sqlserver`. Aspire allocates the host port, so read it from the resource's connection string in the dashboard rather than assuming `1433`, which is only right if you pinned it yourself.",
        "Username: `sa`; password: `sqlserver-password` below, `P@ssw0rd` unless you change it."
    ];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#elif (database == "PostgreSQL")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DatabaseVariable = "postgresDatabase";
    public const string DatabaseAdd = "AddPostgreSQL";

    public static readonly AspireResource[] DatabaseResources =
    [
        new("postgresserver", "PostgreSQL with pgvector for vector search, with the database postgresdb", AspireResourceKind.Container)
    ];

    public static readonly string[] DatabaseSettings =
    [
        "    \"postgresserver-password\": \"P@ssw0rd\",",
        "    \"postgresserver__Comment\": \"The username is `postgres` by default\","
    ];

    public static readonly string[][] DatabasePackages =
    [
        ["`Aspire.Hosting.PostgreSQL`", "PostgreSQL, as a container"],
        ["`CommunityToolkit.Aspire.Hosting.PostgreSQL.Extensions`", "`WithDbGate` for PostgreSQL"]
    ];

    public static readonly string[] DatabaseConnect =
    [
        "Any database tool connects too: pgAdmin, Azure Data Studio, DBeaver and the like.",
        "Server: `localhost`, on the port the dashboard shows for `postgresserver`. Aspire allocates the host port, so read it from the resource's connection string in the dashboard rather than assuming `5432`, which is only right if you pinned it yourself.",
        "Username: `postgres`; password: `postgresserver-password` below, `P@ssw0rd` unless you change it."
    ];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#elif (database == "MySql")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DatabaseVariable = "mySqlDatabase";
    public const string DatabaseAdd = "AddMySql";

    public static readonly AspireResource[] DatabaseResources =
    [
        new("mysqlserver", "MySQL, with the database mysqldb", AspireResourceKind.Container)
    ];

    public static readonly string[] DatabaseSettings =
    [
        "    \"mysqlserver-password\": \"P@ssw0rd\",",
        "    \"mysqlserver__Comment\": \"The username is `root` by default\","
    ];

    public static readonly string[][] DatabasePackages =
    [
        ["`Aspire.Hosting.MySql`", "MySQL, as a container"],
        ["`MySqlConnector`", "pinned past the version `Aspire.Hosting.MySql` brings, which has a known vulnerability"],
        ["`CommunityToolkit.Aspire.Hosting.MySql.Extensions`", "`WithDbGate` for MySQL"]
    ];

    public static readonly string[] DatabaseConnect =
    [
        "Any database tool connects too: MySQL Workbench, DBeaver and the like.",
        "Server: `localhost`, on the port the dashboard shows for `mysqlserver`. Aspire allocates the host port, so read it from the resource's connection string in the dashboard rather than assuming `3306`, which is only right if you pinned it yourself.",
        "Username: `root`; password: `mysqlserver-password` below, `P@ssw0rd` unless you change it."
    ];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#elif (database == "Sqlite")
    public const string DatabaseVariable = "sqlite";
    public const string DatabaseAdd = "AddSqlite";

    public static readonly AspireResource[] DatabaseResources =
    [
        new("sqlite", "SQLite: the file BoilerplateDb.db in your temp folder, not a container", AspireResourceKind.File)
    ];

    public static readonly string[] DatabaseSettings = [];

    public static readonly string[][] DatabasePackages =
    [
        ["`CommunityToolkit.Aspire.Hosting.Sqlite`", "SQLite, as a file"]
    ];

    public static readonly string[] DatabaseConnect =
    [
        "The database is the file `BoilerplateDb.db` in your temp folder (`Path.GetTempPath()`), which DbGate mounts. Any SQLite tool opens it too, and it needs no password."
    ];
    //#elif (database == "Other")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly AspireResource[] DatabaseResources = [];

    public static readonly string[] DatabaseSettings = [];

    public static readonly string[][] DatabasePackages = [];

    public static readonly string[] DatabaseConnect =
    [
        "This project brings its own database, so the app host runs none: reach it the way its connection string says."
    ];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    // The files storage the app host runs, if any.
    //#if (filesStorage == "S3")
    public const string StorageVariable = "s3Storage";
    public const string StorageAdd = "AddS3Storage";
    public const string StorageLocally = "RustFS, an S3-compatible store, in a container";
    public const string StoragePublished = "the `s3` connection string to a store outside the Compose project, such as Cloudflare R2";

    public static readonly AspireResource[] StorageResources =
    [
        new("s3", "RustFS, S3-compatible storage with the bucket files", AspireResourceKind.Container)
    ];

    public static readonly string[] StorageSettings =
    [
        "    \"s3-accessKey\": \"rustfsadmin\",",
        "    \"s3-secretKey\": \"P@ssw0rd\","
    ];

    public static readonly string[][] StoragePackages =
    [
        ["`CommunityToolkit.Aspire.Hosting.RustFs`", "RustFS, S3-compatible storage"]
    ];

    public static readonly GuideExcerpt StorageMethod = new(ExtensionsFile, """
        public IResourceBuilder<IResourceWithConnectionString> AddS3Storage()
        {
            if (builder.ExecutionContext.IsPublishMode)
                return builder.AddConnectionString("s3");

            var rustFs = builder.AddRustFs("s3")
                .WithDataVolume();

            // ...

            rustFs.AddBucket("files");

            return rustFs;
        }
        """, [3, 4, 6]);
    //#elif (filesStorage == "AzureBlobStorage")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string StorageVariable = "azureBlobStorage";
    public const string StorageAdd = "AddAzureStorage";
    public const string StorageLocally = "Azurite, the Azure Storage emulator, in a container";
    public const string StoragePublished = "the `azureblobstorage` connection string to an Azure Storage account outside the Compose project";

    public static readonly AspireResource[] StorageResources =
    [
        new("storage", "Azurite, the Azure Storage emulator, with the blobs azureblobstorage", AspireResourceKind.Container)
    ];

    public static readonly string[] StorageSettings = [];

    public static readonly string[][] StoragePackages =
    [
        ["`Aspire.Hosting.Azure.Storage`", "Azure Storage, run as the Azurite emulator locally"]
    ];

    public static readonly GuideExcerpt StorageMethod = new(ExtensionsFile, """
        public IResourceBuilder<IResourceWithConnectionString> AddAzureStorage()
        {
            if (builder.ExecutionContext.IsPublishMode)
                return builder.AddConnectionString("azureblobstorage");

            return builder.AddAzureStorage("storage")
                .RunAsEmulator(azurite =>
                {
                    azurite
                        .WithOtlpExporter()
                        .WithDataVolume();
                })
                .AddBlobs("azureblobstorage");
        }
        """, [3, 4, 7]);
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly AspireResource[] StorageResources = [];

    public static readonly string[] StorageSettings = [];

    public static readonly string[][] StoragePackages = [];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    /// <summary>A few lines of code, with the lines that match <paramref name="highlight"/> lit, numbered from 1.</summary>
    private static GuideExcerpt Excerpt(string file, Func<string, bool> highlight, string[] lines)
        => new(file, string.Join('\n', lines), [.. lines.Select((line, index) => (line, index)).Where(pair => highlight(pair.line)).Select(pair => pair.index + 1)]);

    /// <summary>The application model, one line per resource.</summary>
    public static readonly GuideExcerpt ProgramResources = Excerpt(ProgramFile,
        line => line.StartsWith("var ") && line.Contains("builder.Add") && line.Contains("CreateBuilder") is false && line.Contains("Compose") is false,
        [
            "var builder = DistributedApplication.CreateBuilder(args);",
            "",
            "var compose = builder.AddDockerComposeEnvironment(\"compose\");",
            "",
            //#if (redis == true)
            "var redisCache = builder.AddRedisCache();",
            "var redisPersistent = builder.AddRedisPersistent();",
            //#endif
            //#if (database != "Other")
            $"var {DatabaseVariable} = builder.{DatabaseAdd}();",
            //#endif
            //#if (filesStorage == "S3" || filesStorage == "AzureBlobStorage")
            $"var {StorageVariable} = builder.{StorageAdd}();",
            //#endif
            "var keycloak = builder.ExecutionContext.IsRunMode ? builder.AddKeycloak() : null;",
            //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
            "var embedding = builder.ExecutionContext.IsRunMode ? builder.AddTextEmbeddingsInference() : null;",
            //#endif
            "",
            "var serverWebProject = builder.AddProject(\"serverweb\", \"../Boilerplate.Server.Web/Boilerplate.Server.Web.csproj\")",
            "    .WithExternalHttpEndpoints();",
            //#if (api == "Standalone")
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            "var serverApiProject = builder.AddProject(\"serverapi\", \"../Boilerplate.Server.Api/Boilerplate.Server.Api.csproj\")",
            "    .WithExternalHttpEndpoints();",
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            "// ..."
        ]);

    /// <summary>One resource's extension method: how Keycloak is configured.</summary>
    public static readonly GuideExcerpt KeycloakMethod = new(ExtensionsFile, """
        public IResourceBuilder<KeycloakResource> AddKeycloak()
        {
            var keycloak = builder.AddKeycloak("keycloak")
                .WithDataVolume();

            if (builder.ExecutionContext.IsRunMode)
            {
                keycloak.WithRealmImport("./Infrastructure/Realms");
            }

            return keycloak;
        }
        """, [3, 4, 8]);

    /// <summary>How the projects are wired to what they need.</summary>
    public static readonly GuideExcerpt Wiring = Excerpt(ProgramFile,
        line => line.Contains(".WaitFor("),
        [
            //#if (api == "Standalone")
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            "serverWebProject.WithReference(serverApiProject);",
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            //#if (database != "Other")
            $"{ApiProject}.WithReference({DatabaseVariable}).WaitFor({DatabaseVariable});",
            //#endif
            //#if (filesStorage == "S3" || filesStorage == "AzureBlobStorage")
            $"{ApiProject}.WithReference({StorageVariable});",
            //#endif
            "if (keycloak is not null)",
            "{",
            $"    {ApiProject}.WithReference(keycloak);",
            "}",
            //#if (redis == true)
            $"{ApiProject}.WithReference(redisCache).WaitFor(redisCache);",
            $"{ApiProject}.WithReference(redisPersistent).WaitFor(redisPersistent);",
            //#endif
            "// ...",
            "if (builder.ExecutionContext.IsRunMode)",
            "{",
            "    var mailpit = builder.AddMailPit(\"smtp\")",
            "        .WithOtlpExporter()",
            "        .WithDataVolume(\"mailpit\");",
            "",
            $"    {ApiProject}.WithReference(mailpit);",
            "}"
        ]);

    /// <summary>What a project gets from a reference, and whether it waits for it.</summary>
    public static readonly string[][] WiringRows =
    [
        //#if (database != "Other")
        ["the database", "its connection string", "yes"],
        //#endif
        //#if (redis == true)
        ["both Redis instances", "their connection strings", "yes"],
        //#endif
        //#if (filesStorage == "S3" || filesStorage == "AzureBlobStorage")
        ["the files storage", "its connection string", "no"],
        //#endif
        ["Keycloak", "its address", "no"],
        ["MailPit (`smtp`)", "its SMTP connection string", "no"],
        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["Server.Api, from Server.Web", "its address, through service discovery", "no"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
    ];

    /// <summary>What exists only while the app runs on a developer's machine.</summary>
    public static readonly GuideExcerpt RunModeBlock = new(ProgramFile, """
        var keycloak = builder.ExecutionContext.IsRunMode ? builder.AddKeycloak() : null;
        // ...
        if (builder.ExecutionContext.IsRunMode) // The following project is only added for testing purposes.
        {
            builder.AddProject("clientwebwasm", "../../Client/Boilerplate.Client.Web/Boilerplate.Client.Web.csproj")
                // ...
                .WithExplicitStart();

            var mailpit = builder.AddMailPit("smtp") // For testing purposes only, in production, you would use a real SMTP server.
                .WithOtlpExporter()
                .WithDataVolume("mailpit");
            // ...
            builder.RunWithoutContainerRuntime();

            builder.UsePersistentContainers();

            builder.RemoveWildcardEndpoints();
        }
        """, [1, 3]);

    /// <summary>Each resource as `aspire run` runs it and as `aspire publish` ships it.</summary>
    public static readonly string[][] ModeRows =
    [
        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["Server.Web, Server.Api and the landing page", "your code, run natively", "an image each, in the Compose project"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#else
        ["Server.Web and the landing page", "your code, run natively", "an image each, in the Compose project"],
        //#endif
        //#if (database == "SqlServer" || database == "PostgreSQL" || database == "MySql")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["The database", "a container", "the same container, with a health check"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#elif (database == "Sqlite")
        ["The SQLite file", "in your temp folder", "in the app's `/container_volume` volume"],
        //#endif
        //#if (redis == true)
        ["Both Redis instances", "containers", "the same containers, with a health check"],
        //#endif
        //#if (filesStorage == "S3" || filesStorage == "AzureBlobStorage")
        ["The files storage", StorageLocally, StoragePublished],
        //#endif
        ["Keycloak", "a container with a development realm", "left out: its realm seeds accounts with well-known passwords"],
        //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
        ["`embedding`", "a text embeddings container", "left out: the server uses the OpenAI-compatible provider its settings name"],
        //#endif
        ["MailPit (`smtp`)", "catches the app's emails", "left out: the server sends through a real SMTP server"],
        ["The WebAssembly and Windows apps", "started from the dashboard", "left out: the CD builds the apps"],
        ["The Aspire dashboard", "on your machine", "on the server's loopback, its telemetry kept on a volume"],
        //#if (database != "Other" || redis == true)
        ["DbGate", "started from the dashboard", "on the server's loopback, port `3000`"],
        //#endif
        //#if (cloudflare == true)
        ["Cloudflare Tunnel", "none: `bit share` gives a link", "a `cloudflared` container, so no inbound port opens"],
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["Caddy", "none", "a `reverse-proxy` container on ports 80 and 443"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        ["Migrations", "applied as the app starts", "a one-shot `migrations` service, run before the new version starts"]
    ];

    /// <summary>Where the app host's resources run, on a developer's machine.</summary>
    public static readonly AspireResource[] Resources =
    [
        new("serverweb", "Server.Web: the app's server and Blazor's host", AspireResourceKind.Project),
        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        new("serverapi", "Server.Api: the api, on its own", AspireResourceKind.Project),
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        new("landingpage", "The landing page", AspireResourceKind.Project, StartsByHand: true),
        new("clientwebwasm", "The Blazor WebAssembly standalone client, to test it", AspireResourceKind.Project, StartsByHand: true, RunOnly: true),
        new("clientwindows", "The Windows app, on Windows only", AspireResourceKind.Project, StartsByHand: true, RunOnly: true),
        .. DatabaseResources,
        //#if (redis == true)
        new("redis-cache", "Redis for the cache (FusionCache's L2) and SignalR's backplane, kept in memory only", AspireResourceKind.Container),
        new("redis-persistent", "Redis for Hangfire's jobs and the distributed locks, written to disk on every change", AspireResourceKind.Container),
        //#endif
        .. StorageResources,
        new("keycloak", "Keycloak, an identity server with a development realm", AspireResourceKind.Container, RunOnly: true),
        //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
        new("embedding", "Hugging Face's text embeddings, for the AI features", AspireResourceKind.Container, StartsByHand: true, RunOnly: true),
        //#endif
        new("smtp", "MailPit: catches every email the app sends, in an inbox", AspireResourceKind.Container, RunOnly: true),
        //#if (database != "Other" || redis == true)
        new("dbgate", "DbGate: one web UI for the database and Redis", AspireResourceKind.Container, StartsByHand: true),
        //#endif
    ];

    /// <summary>The development passwords, in the app host's own settings.</summary>
    public static readonly GuideExcerpt Passwords = Excerpt(SettingsFile,
        line => line.Contains("password") || line.Contains("Key\""),
        [
            "\"Parameters\": {",
            .. DatabaseSettings,
            .. StorageSettings,
            "    \"keycloak-password\": \"P@ssw0rd\",",
            //#if (redis == true)
            "    \"redis-cache-password\": \"P@ssw0rd\",",
            "    \"redis-persistent-password\": \"P@ssw0rd\",",
            //#endif
            "    \"Comment\": \"You might need to delete the docker volumes to apply changes to the passwords\"",
            "}"
        ]);

    /// <summary>The dashboard's address and its sign-in on a developer's machine.</summary>
    public static readonly GuideExcerpt LaunchProfile = new(LaunchSettingsFile, """
        "https": {
            "commandName": "Project",
            "launchBrowser": true,
            "applicationUrl": "https://localhost:2030",
            "environmentVariables": {
                "ASPNETCORE_ENVIRONMENT": "Development",
                // ...
                "DOTNET_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS": "true",
                "ASPIRE_DASHBOARD_TELEMETRY_OPTOUT": "true"
            }
        }
        """, [3, 4, 8]);

    /// <summary>How the containers are kept between runs.</summary>
    public static readonly GuideExcerpt PersistentContainers = new(ExtensionsFile, """
        public IDistributedApplicationBuilder UsePersistentContainers(int idleMinutes = 15)
        {
            if (ContainerRuntime.IsRunning(builder) is false || ContainersKeeper.Start(builder, TimeSpan.FromMinutes(idleMinutes)) is false)
                return builder;

            foreach (var container in builder.Resources.OfType<ContainerResource>().ToArray())
            {
                builder.CreateResourceBuilder(container)
                    // ...
                    .WithLifetime(ContainerLifetime.Persistent);
            }

            return builder;
        }
        """, [1, 3, 10]);

    /// <summary>A run without Docker or Podman.</summary>
    public static readonly GuideExcerpt WithoutRuntime = new(ExtensionsFile, """
        public IDistributedApplicationBuilder RunWithoutContainerRuntime()
        {
            if (builder.ExecutionContext.IsRunMode is false || ContainerRuntime.IsRunning(builder))
                return builder;

            foreach (var container in builder.Resources.OfType<ContainerResource>())
            {
                foreach (var volume in container.Annotations.OfType<ContainerMountAnnotation>().Where(mount => mount.Type is ContainerMountType.Volume).ToArray())
                {
                    container.Annotations.Remove(volume);
                }
            }

            return builder;
        }
        """, [3, 10]);

    /// <summary>The life of the persistent containers, from the first run to the next one after a break.</summary>
    public static readonly AspireLifeStep[] Life =
    [
        new(BitIconName.Play, "First run", "The containers boot from scratch, and a small keeper process starts outside the app host."),
        new(BitIconName.Refresh, "Every run after", "The same containers are reused: no boot, so F5 and the tests start fast."),
        new(BitIconName.Pause, "App host stopped", "The containers keep running, ready for the next run."),
        new(BitIconName.Clock, "15 minutes idle", "No app host has run: the keeper stops the containers and exits.", IsStop: true),
        new(BitIconName.Play, "Next run", "The containers boot again; the data waits in their volumes.")
    ];

    /// <summary>The hosting packages of the app host, for the options this project was created with.</summary>
    public static readonly string[][] Packages =
    [
        ["`Aspire.AppHost.Sdk`", "the first line of the project file: the hosting packages every app host needs"],
        ["`Aspire.Hosting.Docker`", "publishes the application model as a Docker Compose project"],
        ["`Aspire.Hosting.Keycloak`", "Keycloak, the development identity server"],
        ["`CommunityToolkit.Aspire.Hosting.MailPit`", "MailPit, the email testing inbox"],
        .. DatabasePackages,
        //#if (redis == true)
        ["`Aspire.Hosting.Redis`", "both Redis instances"],
        ["`CommunityToolkit.Aspire.Hosting.Redis.Extensions`", "`WithDbGate` for Redis"],
        //#endif
        //#if (database != "Other" || redis == true)
        ["`CommunityToolkit.Aspire.Hosting.DbGate`", "DbGate, one management UI for the database and Redis"],
        //#endif
        .. StoragePackages,
        //#if (cloudflare == true)
        ["`Shirubasoft.Aspire.CloudflareTunnels`", "the Cloudflare Tunnel in front of the published server projects, on your own domain"],
        //#endif
    ];

    /// <summary>The publishing step of the application model.</summary>
    public static readonly GuideExcerpt Publishing = Excerpt(ProgramFile,
        line => line.Contains("ConfigureDockerComposePublishing") || line.Contains("AddDockerComposeEnvironment"),
        [
            "var compose = builder.AddDockerComposeEnvironment(\"compose\");",
            "// ...",
            "builder.ConfigureDockerComposePublishing(compose, serverWebProject, landingPageProject",
            //#if (api == "Standalone")
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            "    , serverApiProject",
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            "    );"
        ]);

    public static readonly BoardSource[] Sources =
    [
        new(ProgramFile),
        new(ExtensionsFile),
        new(PublishingFile),
        new(KeeperFile),
        new(RuntimeFile),
        new(ProjectFile),
        new(SettingsFile),
        new(LaunchSettingsFile),
        new(AspireConfigFile),
        new(PackagesFile),
        new(DevContainerFile),
        new(DeploySkillFile),
        new("bit db, bit clean, bit setup and bit share: bit --help"),
        new(".NET Aspire's documentation", "https://aspire.dev"),
        new("Aspire's integration gallery", "https://aspire.dev/integrations/gallery/"),
        new("Getting started with Aspire", "https://aspire.dev/get-started/welcome/"),
        new("The .NET Aspire Community Toolkit", "https://github.com/CommunityToolkit/Aspire"),
        new("Aspire's Discord community", "https://discord.com/invite/raNPcaaSj8"),
        new("Ask your own question: bitplatform.dev's AI wiki", "https://bitplatform.dev/ask")
    ];
}
