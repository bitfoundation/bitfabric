//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Aspire;

/// <summary>
/// How .NET Aspire runs the project on a developer's machine and publishes it to a server, stop by stop, read from the app
/// host each stop points at, in the template's conditions of what each part describes.
/// </summary>
public static class AspireTourFacts
{
    // What a run without a container runtime leaves of the app, for the database and Redis this project has.
    //#if (database == "SqlServer" || database == "PostgreSQL" || database == "MySql")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string WithoutRuntimeNote = "This project's server waits for its database, which runs only in a container, so it doesn't start until Docker or Podman runs it. With SQLite and no Redis, the same run would be a working app, only without Keycloak and the MailPit inbox.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#elif (redis == true)
    public const string WithoutRuntimeNote = "This project's server waits for Redis, which runs only in containers, so it doesn't start until Docker or Podman runs it. With SQLite and no Redis, the same run would be a working app, only without Keycloak and the MailPit inbox.";
    //#elif (database == "Sqlite")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string WithoutRuntimeNote = "With SQLite, that is a working app, only without Keycloak and the MailPit inbox. A SQL Server, PostgreSQL or MySQL database and Redis are different: the projects wait for them, so those need Docker or Podman.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string WithoutRuntimeNote = "This project's database isn't one of the app host's containers, so that is a working app, only without Keycloak and the MailPit inbox. A SQL Server, PostgreSQL or MySQL database and Redis are different: the projects wait for them, so those need Docker or Podman.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideStop AppHost = new("apphost", "App host", BitIconName.Org, "The app host: what your app is made of",
        "One C# file lists every part of the app, and one F5 runs them all, wired together.",
        [
            .. AspireFacts.Intro,
            new GuideText(".NET Aspire is an opinionated, cloud-ready stack for building observable, production-ready distributed apps: free, open source and developer-first. You describe your whole stack in C#, type-safe and readable, run it on your machine, and deploy it anywhere without changing the architecture. Here it does two jobs: it runs everything the app needs while you develop, and it publishes the same description to your server."),
            new GuideText("Its project is `src/Server/Boilerplate.Server.AppHost`. `Program.cs` is the list of what your app is made of, one line per resource, and how they depend on each other; `appsettings.json` holds the general settings and `appsettings.Development.json` the development credentials and passwords. `aspire.config.json`, at the repository's root, tells the `aspire` command which app host to run."),
            new GuideCode(AspireFacts.ProgramResources),
            new GuideText("You run it with F5 on the app host project in Visual Studio or VS Code, with `dotnet run` in its folder, or with `aspire run` or `aspire start` anywhere in the repository; each of them is what this board calls run mode."),
            new GuideText("Each of those lines is a small extension method in `Infrastructure/Extensions/IDistributedApplicationBuilderExtensions.cs`, which is where the resource's actual configuration lives: its image, its volume, its arguments. Open the method to see how that resource is set up:"),
            new GuideCode(AspireFacts.KeycloakMethod),
            new GuideVisual(AspireVisuals.Resources),
            new GuideText("Your own projects, Server.Web and the rest, don't run in containers: they run natively, which starts faster, keeps hot reload and the debugger working better, and uses fewer of your machine's resources. Only what they depend on runs in containers."),
            new GuideCallout(false, "Started from the dashboard", "A resource marked `WithExplicitStart` doesn't start with the app: start it from the dashboard's Resources tab when you need it. Everything else starts with the app host.")
        ],
        new("rabbit", "Your feature needs a RabbitMQ while you develop. Where does it go?",
        [
            new("apphost", "An extension method for it, a line in Program.cs and a reference from the project that uses it", true, "That's the project's pattern: Program.cs stays a list, the method holds the configuration, and the reference hands the project its connection string."),
            new("compose", "A docker-compose.yml of your own next to the solution", false, "One more thing everyone must start by hand, with its addresses hard-coded; the app host starts it with the rest and passes its address in."),
            new("install", "Install it on your machine and put its address in appsettings.Development.json", false, "Every teammate would install it too, and it would be missing from the dashboard and the published server.")
        ]));

    public static readonly GuideStop Wiring = new("wiring", "Wiring", BitIconName.Link, "WithReference and WaitFor: the parts find each other",
        "A reference hands a project the address of what it needs; WaitFor holds it until that is healthy.",
        [
            new GuideText("No address is hard-coded. `WithReference` passes a project the resource's connection string, or its address through service discovery, as settings it reads like any other, on whatever port Aspire picked for this run. `WaitFor` holds the project back until the resource reports healthy, so the server never starts against a database that is still booting."),
            new GuideCode(AspireFacts.Wiring),
            new GuideTable(["Referenced", "The project gets", "Waits for it"], AspireFacts.WiringRows),
            new GuideText("In Development, the app host also checks each of your projects on `/alive` (`WithHttpHealthCheck`), so the dashboard shows whether each one is healthy. It adds those checks in Development only, as a health endpoint has security implications elsewhere. The checks themselves are on the Logging, OpenTelemetry and health checks board (`/boards/logging-telemetry-health`).")
        ],
        new("wait", "You add a container the server reads as it starts, wired with WithReference only. Some runs, the server fails to connect to it. Why?",
        [
            new("waitfor", "Nothing makes the server wait for it: add .WaitFor(...)", true, "WithReference only passes the address; WaitFor holds the server until the container reports healthy."),
            new("port", "Its port changes every run: pin it in the extension method", false, "The reference already passes this run's port. A pinned port also fails when two app hosts run at once, like aspire run beside the tests."),
            new("order", "Its line comes too late in Program.cs: move it up", false, "The order of the lines doesn't decide what starts first; WaitFor does.")
        ]));

    public static readonly GuideStop Modes = new("modes", "Run or publish", BitIconName.ToggleRight, "Run mode and publish mode",
        "The same Program.cs runs your machine and writes your server's Compose project; IsRunMode tells them apart.",
        [
            new GuideText("`builder.ExecutionContext.IsRunMode` is true for `aspire run` and F5, and false for `aspire publish` and `aspire deploy`. It is a different axis from the environment: a publish can target Development too, so `IsDevelopment()` keeps nothing off a server. Anything that must never ship goes inside the run-mode block."),
            new GuideCode(AspireFacts.RunModeBlock),
            new GuideText("Keycloak is the clearest case: its development realm (the users, clients and settings imported from `Infrastructure/Realms`) seeds accounts with well-known passwords, and a production Keycloak needs a hostname, TLS and a database of its own."),
            //#if (filesStorage == "S3" || filesStorage == "AzureBlobStorage")
            new GuideText("A SQL Server, PostgreSQL or MySQL database and Redis are plain containers, the same in `aspire run` and in the published Docker Compose project. File storage is the exception: it runs in a container on your machine, and published it is a connection string to a store outside the Compose project."),
            new GuideCode(AspireFacts.StorageMethod),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("A SQL Server, PostgreSQL or MySQL database and Redis are plain containers, the same in `aspire run` and in the published Docker Compose project. File storage, when a project keeps its files in S3 or Azure Blob Storage, is the exception: RustFS or the Azurite emulator on your machine, a connection string to a store outside the Compose project once published."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideTable(["Resource", "`aspire run`", "`aspire publish`"], AspireFacts.ModeRows)
        ],
        new("guard", "You guarded a container of test data with if (builder.Environment.IsDevelopment()), yet a publish put it in the Compose project. Why?",
        [
            new("runmode", "A publish can target Development too: guard it with IsRunMode", true, "Only run mode tells your machine from a publish; the environment is another axis."),
            new("server", "The server's environment variable was set wrong", false, "The app host decides what goes into the Compose project when it publishes, long before the server runs it."),
            new("ignored", "Publishing ignores the conditions in Program.cs", false, "Publishing runs Program.cs just like a run; IsRunMode is what differs between them.")
        ]));

    public static readonly GuideStop Dashboard = new("dashboard", "Dashboard", BitIconName.ViewDashboard, "The Aspire dashboard",
        "One page for every part's logs, traces, metrics and health, on your machine and on the server.",
        [
            new GuideText("The dashboard is built in and powered by OpenTelemetry. Run the app host with F5 and it opens in your browser at `https://localhost:2030`, from the `https` profile of the app host's `launchSettings.json`; `aspire run` prints its address. On your machine it asks for no sign-in, and it needs no configuration."),
            new GuideCode(AspireFacts.LaunchProfile),
            new GuideTable(["Tab", "What it shows", "Go there when"],
            [
                ["Resources", "Every project, container and database, with its state, health and addresses", "You need a port, or to start a resource that waits to be started"],
                ["Console logs", "The combined output of every resource", "A container won't start"],
                ["Structured logs", "Searchable, filterable logs with their context", "You're after an error and what led to it"],
                ["Traces", "A request across the projects, the database and Redis, step by step", "Something is slow and you need to know where"],
                ["Metrics", "Performance counters and the app's own metrics", "You watch the load"]
            ]),
            new GuideList(
                "One place for every part of the app, instead of a terminal per project.",
                "Detailed logs and traces, to find an issue right away.",
                "No configuration: everything works out of the box.",
                "The same OpenTelemetry patterns as Production: published, the dashboard runs on the server too, next to the app, and keeps its telemetry on a volume across restarts (the last stop says how to open it)."),
            new GuideText("What each app logs, traces and measures is on the Logging, OpenTelemetry and health checks board (`/boards/logging-telemetry-health`).")
        ],
        new("slow", "A page is slow and you don't know whether the api or the database is to blame. Where do you look first?",
        [
            new("traces", "Traces", true, "A trace shows the request's every step, the database's queries included, with the time each took."),
            new("console", "Console logs", false, "They're the resources' raw output; a trace puts the whole request's steps side by side."),
            new("metrics", "Metrics", false, "They count and average over time; they don't follow one request.")
        ]));

    public static readonly GuideStop Tools = new("tools", "Data and tools", BitIconName.Database, "The database and the other tools",
        "DbGate, MailPit and the rest run next to the app; their passwords are in the app host's own settings.",
        [
            //#if (database != "Other" || redis == true)
            new GuideText("DbGate is one web UI for the app's data, already connected to the database and Redis, whichever this project has. It doesn't start with the app: start it from the dashboard, or run `bit db open` while the app runs. `bit` is bit CLI, the project's own command line tool: `bit --help` lists its commands."),
            //#endif
            new GuideList(AspireFacts.DatabaseConnect),
            new GuideCode(AspireFacts.Passwords),
            new GuideText("The passwords are for your machine only. A container keeps its data, and the password it was created with, in its volume: after you change one here, you may need to delete that volume (`docker volume rm` or `podman volume rm`, with the name the dashboard shows) before the new password applies."),
            new GuideText("`bit db reset` deletes the development database, so the app's next start creates it again, applies the migrations and seeds it. With the app host, it stops the app first and deletes the database's container and its data volume, or its SQLite file."),
            new GuideList(
            [
                "MailPit (`smtp`): every email the app sends lands in its inbox, which opens from the dashboard; none reaches a real address.",
                //#if (filesStorage == "S3")
                "RustFS (`s3`): S3-compatible storage for the app's files, with the bucket `files`.",
                //#elif (filesStorage == "AzureBlobStorage")
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                "Azurite (`storage`): the Azure Storage emulator for the app's files.",
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
                "Keycloak: an identity server with the development realm of `Infrastructure/Realms` imported, its admin password `keycloak-password`."
            ])
        ],
        new("password", "You changed a password in the app host's appsettings.Development.json, and its container still takes the old one. Why?",
        [
            new("volume", "The container's volume still holds the old one: delete the volume", true, "The password is set when the data is first created; the file's own comment says to delete the volume."),
            new("cache", "The app host caches its settings: restart the IDE", false, "It reads them on every run; the volume is what kept the old password."),
            new("secrets", "That file is ignored: passwords belong in user secrets", false, "The app host reads its parameters from it; the data in the volume is what didn't change.")
        ]));

    public static readonly GuideStop Persistent = new("persistent", "Between runs", BitIconName.History, "Containers between runs",
        "The containers outlive each run, so the next one starts fast, and stop on their own after 15 idle minutes.",
        [
            new GuideText("`builder.UsePersistentContainers()`, at the bottom of `Program.cs`, keeps every container (Keycloak, MailPit, a database server, Redis, the storage, their management UIs and the rest) alive between runs and reuses them, instead of booting them from scratch each time. Starting the project with F5 or `aspire start`, and running the automated tests, which start this same app host, become considerably faster."),
            new GuideVisual(AspireVisuals.Life),
            new GuideCode(AspireFacts.PersistentContainers),
            new GuideText("Under the hood, the first run starts a tiny keeper process outside the app host's process tree: PowerShell on Windows, `/bin/sh` elsewhere. Every running app host keeps it alive and tells it which containers it uses. Once no app host has run for the idle time, it stops them with `docker stop` or `podman stop` and exits. If it can't be started, or no container runtime runs, the containers fall back to Aspire's default: created on each run and removed when the app host stops."),
            new GuideList(
            [
                "Another idle time: `builder.UsePersistentContainers(idleMinutes: 60)`.",
                "Free the memory right away: stop them with `docker stop` (or `podman stop`).",
                "Your data isn't lost with the containers: the resources that need it keep it in volumes (Keycloak, MailPit and a database server among them), and a volume outlives its container until you delete it.",
                //#if (redis == true)
                "The cache's Redis (`redis-cache`) has no volume and keeps nothing on disk, on purpose: the server has its own in-memory cache in front of it. `redis-persistent` keeps Hangfire's jobs in its volume.",
                //#endif
            ]),
            new GuideCallout(false, "The containers' own telemetry stays out", "Aspire hands each container an OpenTelemetry address whose port changes on every run, which would make it create every container again each time. So the app host drops those variables: the dashboard shows your projects' telemetry, not the containers'.")
        ],
        new("still", "You stopped the app five minutes ago, and the Keycloak container is still running. What do you do?",
        [
            new("nothing", "Nothing: it stops on its own after 15 minutes without an app host", true, "It's kept for your next run; docker stop frees its memory now if you need it."),
            new("remove", "Remove it: the app host crashed and left it behind", false, "Nothing crashed. Removing it only costs the next run a full boot."),
            new("data", "Stop it before the 15 minutes, or its data is lost", false, "Stopping, by you or the keeper, keeps the data: it's in the container's volume.")
        ]));

    public static readonly GuideStop Runtime = new("runtime", "Docker or Podman", BitIconName.Stack, "Docker, Podman, or neither",
        "The containers need Docker or Podman; without one, the projects still start.",
        [
            new GuideText("When no container runtime runs, `builder.RunWithoutContainerRuntime()` drops the containers' volumes, which Aspire would otherwise wait for until it ends the whole run. So the run goes on: a project that waits for no container, like `Server.Web` with SQLite, starts as usual, and the dashboard shows the containers as unhealthy."),
            new GuideCode(AspireFacts.WithoutRuntime),
            new GuideText(WithoutRuntimeNote),
            new GuideText("`bit setup` installs one that is free for commercial use: Podman on Windows, Colima with the docker CLI on macOS, and Docker Engine on Linux. Aspire finds Docker or Podman on its own; set `ASPIRE_CONTAINER_RUNTIME` to pick one when both are installed."),
            new GuideCallout(false, "See how the server behaves on Linux", "On Windows, open the project in VS Code with the Dev Containers extension (it needs Docker or Podman; `.devcontainer/devcontainer.json` sets it up), run `bit clean` to delete the Windows build outputs, then run the app host. Aspire and its dashboard work there the same way.")
        ],
        new("nodocker", "Docker and Podman are both stopped, and you press F5. What happens?",
        [
            new("unhealthy", "The dashboard opens, the containers show unhealthy, and what waits for one of them doesn't start", true, "RunWithoutContainerRuntime keeps the run going; only what needs a container misses it."),
            new("error", "The app host stops at once: it needs a container runtime", false, "It drops the volumes Aspire would wait for, so the run goes on without the containers."),
            new("install", "Aspire installs the databases on your machine instead", false, "It installs nothing; bit setup installs Podman, Colima or Docker Engine.")
        ]));

    public static readonly GuideStop Packages = new("packages", "Packages", BitIconName.Package, "The hosting packages",
        "Which ones the app host has depends on the options the project was created with; its project file is the source of truth.",
        [
            new GuideText("`Boilerplate.Server.AppHost.csproj` lists them, and their versions are in `src/Directory.Packages.props`, like every package of the project. The `Aspire.AppHost.Sdk` on the project file's first line brings in the hosting packages every app host needs."),
            new GuideTable(["Package", "What it adds"], AspireFacts.Packages),
            new GuideCallout(false, "Adding a resource", "Find its integration in [Aspire's integration gallery](https://aspire.dev/integrations/gallery/) or the [Community Toolkit](https://github.com/CommunityToolkit/Aspire). Add its hosting package to the app host and its version to `src/Directory.Packages.props`, write its extension method, add its line to `Program.cs`, then reference it from the project that uses it.")
        ],
        new("version", "You add a PackageReference with a Version to the app host, and the build fails. Why?",
        [
            new("central", "The versions are central: the Version goes in src/Directory.Packages.props", true, "Central package management is on, so a project's PackageReference carries no Version."),
            new("sdk", "The Aspire.AppHost.Sdk pins every Aspire package's version", false, "The SDK brings its own packages; every other package's version is in Directory.Packages.props."),
            new("option", "A package can only come with a template option", false, "Any hosting package can be added; the options only decide which ones the project starts with.")
        ]));

    public static readonly GuideStop Publish = new("publish", "Publish", BitIconName.Rocket, "From your machine to your server",
        "The same Program.cs becomes the Docker Compose project the CD deploys.",
        [
            new GuideText("Aspire can turn the application model into deployment artifacts: Docker Compose files for a VPS or a self-hosted server, Kubernetes manifests for any provider (Azure AKS, AWS EKS, Google GKE or on-premises), and Azure Bicep templates for Azure Container Apps, Azure SQL Database and Blob Storage, provisioned for you. The code that runs your machine is what ships, which keeps development and production consistent."),
            new GuideText("This project publishes Docker Compose: `aspire publish` writes the Compose project, and the CD deploys it to your own Linux server. Kubernetes or Azure would take their own hosting packages, which the project doesn't have."),
            new GuideCode(AspireFacts.Publishing),
            new GuideText("`ConfigureDockerComposePublishing`, in `Infrastructure/Extensions/DockerComposePublishingExtensions.cs`, does nothing in run mode. Published, it:"),
            new GuideList(
            [
                "sends the images to the registry the CD names, GitHub Container Registry;",
                "keeps the apps on port 8080, with a restart policy and a health check for every long-running service;",
                "adds a one-shot `migrations` service, run before the new version starts, so a failed migration stops the deployment;",
                //#if (database != "Other" || redis == true)
                "keeps the Aspire dashboard and DbGate on the server's loopback, reachable from the server itself only: for Production, `ssh -L 18888:127.0.0.1:18888 -L 3000:127.0.0.1:3000 <server>`, then `http://localhost:18888` and `http://localhost:3000` (Test listens on `127.0.0.2`);",
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                "keeps the Aspire dashboard on the server's loopback, reachable from the server itself only: for Production, `ssh -L 18888:127.0.0.1:18888 <server>`, then `http://localhost:18888` (Test listens on `127.0.0.2`);",
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
                //#if (cloudflare == true)
                "while `AddCloudflareTunnels` puts the Cloudflare Tunnel in front of the apps, on their own domain."
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                "and puts Caddy on ports 80 and 443 in front of the apps."
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
            ]),
            //#if (cloudflare == true)
            new GuideCallout(false, "Cloudflare Tunnel", "Published, it serves the app on its own domain with no inbound port open on the server. The running app has no public link of its own: `bit share <port> --allowed-mail <email>` gives it one, open only to those addresses, when you want to open it on a phone or send it to a teammate."),
            //#endif
            new GuideText("The CI/CD board (`/boards/ci-cd`) follows a change from here to Test and Production, and the `deploy` skill sets up the server, its runner and its secrets."),
            new GuideText("To go further, [aspire.dev](https://aspire.dev) has the [getting started guides](https://aspire.dev/get-started/welcome/), the [integration gallery](https://aspire.dev/integrations/gallery/) of databases, message brokers and cloud services, the deployment guides and the best practices. The [Community Toolkit](https://github.com/CommunityToolkit/Aspire) has the integrations Aspire doesn't, and [Aspire's Discord](https://discord.com/invite/raNPcaaSj8) its community. Ask your own question in [bitplatform.dev's AI wiki](https://bitplatform.dev/ask).")
        ],
        new("traces", "A user reports an error on Production. How do you see its traces?",
        [
            new("ssh", "Open the server's own dashboard through an SSH tunnel to its loopback", true, "It runs next to the app and listens only on the server's loopback, which SSH reaches."),
            new("local", "Point the dashboard on your machine at Production", false, "Yours shows only your machine's run; the server's dashboard has the server's telemetry."),
            new("public", "Open the dashboard's address on your domain", false, "It gets no public address: it listens only on the server's loopback.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [AppHost, Wiring, Modes, Dashboard, Tools, Persistent, Runtime, Packages, Publish];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        .. AspireFacts.IntroRecap,
        new(BitIconName.Org, "Program.cs lists the app's parts, one line each; each line's method holds its configuration."),
        new(BitIconName.Link, "WithReference passes a connection string or an address; WaitFor holds a project until the resource is healthy."),
        new(BitIconName.ToggleRight, "Only IsRunMode keeps a resource off the server; the environment doesn't."),
        new(BitIconName.ViewDashboard, "The dashboard shows every part's logs, traces, metrics and health, on your machine and on the server."),
        new(BitIconName.Database, "DbGate (bit db open) for the data; bit db reset starts the database over."),
        new(BitIconName.History, "Containers outlive a run and stop after 15 idle minutes; their data stays in volumes."),
        new(BitIconName.Stack, "Without Docker or Podman the run goes on, but what waits for a container doesn't start; bit setup installs one."),
        new(BitIconName.Package, "The project file lists the hosting packages; their versions are in Directory.Packages.props."),
        new(BitIconName.Rocket, "aspire publish turns the same model into the Docker Compose project the CD deploys.")
    ];
}
