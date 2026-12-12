//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Configuration;

/// <summary>
/// How the project's configuration is laid out, stacked and read, stop by stop, read from the code each stop points at, in
/// the template's conditions of what each part describes.
/// </summary>
public static class ConfigurationTourFacts
{
    public static readonly GuideStop Files = new("files", "The files", BitIconName.FabricFolder, "A set of appsettings files per project",
        "Each project has its own appsettings files, and each app reads the ones of every project it is built from.",
        [
            new GuideText("Settings are layered: what everything shares is written once, low in the stack, and a project or an environment overrides only what differs. Each project carries `appsettings.json`, read in every environment, and next to it `appsettings.Development.json` and `appsettings.Production.json`, read only in that environment."),
            new GuideTable(["Project", "Its files are read by"], ConfigurationFacts.Projects),
            //#if (api == "Integrated")
            new GuideCallout(true, "Server.Web has no appsettings files of its own", "`Boilerplate.Server.Web.csproj` links Server.Api's `appsettings*.json` into its output folder, so those are the files it reads when it runs. Don't create `src/Server/Boilerplate.Server.Web/appsettings.json`: it would be copied to the same path in the output, and which of the two wins would depend on the build order."),
            //#endif
            new GuideText("The client projects build their files into the app itself, as resources of its assemblies; the servers read theirs from disk, from the folder they run in."),
            new GuideCallout(true, "The Linux app reads its own files", "Client.Linux builds Client.Maui's code, but its own `appsettings*.json`, not Client.Maui's. A setting the MAUI code reads on Linux too goes in both, as `WebAppUrl` does.")
        ],
        new("ship", "You need a setting only the MAUI app reads, on Android, iOS and the rest. Where do you put it?",
        [
            new("maui", "Client.Maui/appsettings.json", true, "Only the MAUI app reads it, so the other apps never see it, the Linux app included: it reads Client.Linux's.", IsCode: true),
            new("core", "Client.Core/appsettings.json", false, "Every client reads Client.Core's, and Server.Web too: the browser, Windows and Linux apps would get it."),
            new("shared", "Shared/appsettings.json", false, "Every app and every server reads it.")
        ]));

    public static readonly GuideStop Stack = new("stack", "Which wins", BitIconName.Stack, "Which file wins",
        "Each app reads its sources in one order, and for the same key a later source wins over an earlier one.",
        [
            new GuideText("Pick an app or a server, and an environment: its sources, from the lowest priority at the top to the highest at the bottom. An environment's file is read only in that environment, and each file overrides only the keys it sets."),
            new GuideVisual(ConfigurationVisuals.Stack),
            new GuideText("Two methods build the stack: `AddClientConfigurations` for Server.Web and the four clients, `AddSharedConfigurations` for Server.Api, which reads only Shared's files and its own. Server.Web passes `Boilerplate.Client.Web`, so it reads Client.Web's files too: Blazor Server and pre-rendering run the web client's code on the server."),
            new GuideCode(ConfigurationFacts.ClientBuilder),
            new GuideCode(ConfigurationFacts.ServerWebProgram),
            new GuideText("On a server, ASP.NET Core's own sources go above the files: user secrets in Development, environment variables and the command line. An environment variable names a nested key with `__` for `:`, so `ConnectionStrings__smtp` sets `ConnectionStrings:smtp`, and `OAuth__Clients__0__ClientId` the first client's id.")
        ],
        new("web", "You add \"Beta\": true to Client.Web/appsettings.json. Which of them see it?",
        [
            new("both", "The browser app and Server.Web", true, "Server.Web reads Client.Web's files for Blazor Server and pre-rendering, so they agree."),
            new("browser", "Only the browser app", false, "Server.Web passes Boilerplate.Client.Web to AddClientConfigurations, so it reads them too."),
            new("all", "Every client", false, "The MAUI, Windows and Linux apps read Client.Core's and their own files, not Client.Web's.")
        ]));

    public static readonly GuideStop Override = new("override", "Override", BitIconName.SettingsAdd, "Override a value, worked once",
        "Write the value where everything shares it, then override it only where it differs.",
        [
            new GuideText("Shared's `appsettings.json` logs `Warning` and above, for every app and server:"),
            new GuideCode(ConfigurationFacts.SharedLogging),
            new GuideText("Its `appsettings.Development.json` raises it to `Information` while you develop, without touching any other environment:"),
            new GuideCode(ConfigurationFacts.SharedDevelopment),
            new GuideCallout(true, "A section of its own wins over the general one", "Each logger, like `Console`, has its own `LogLevel` section, which beats `Logging:LogLevel` for that logger. That's why the Development file sets `Default` in each of them: changing only the general one would leave them at `Warning`."),
            new GuideText("Client.Core's file holds what every client needs, like the address of the api:"),
            new GuideCode(ConfigurationFacts.ClientCore),
            new GuideText("On Android, `localhost` is the emulator itself, so in Development the app swaps it for `10.0.2.2`, the emulator's name for your machine. No file overrides it for that:"),
            new GuideCode(ConfigurationFacts.AndroidAddress),
            new GuideText("A setting only one app needs lives in that app's files alone. `WebAppUrl` is in the MAUI, Windows and Linux apps' files: it sets where the links in the emails the api sends, like an email confirmation, point to, when the api and the web app have different addresses. The browser app needs none: it already runs at the web app's address."),
            new GuideCode(ConfigurationFacts.MauiWebAppUrl),
            new GuideText("Now you place one. Where each kind of setting goes:"),
            new GuideTable(["You want it for", "Put it in the file of"],
            [
                ["every app and every server", "`Shared`"],
                ["every client", "`Client.Core`"],
                ["the browser app, Blazor Server and pre-rendering", "`Client.Web`"],
                ["the MAUI, Windows or Linux app", "`Client.Maui`, `Client.Windows` or `Client.Linux`"],
                //#if (api == "Integrated")
                ["the server only, secrets included", "`Server.Api`"],
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                ["the server only, secrets included", "`Server.Api` for the api, `Server.Web` for the web server"],
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
                ["one environment only", "the same project, in its `.Development.json` or `.Production.json`; a `.Test.json` or `.Staging.json` you add is read there"]
            ]),
            new GuideCallout(true, "Shared's and the clients' files ship inside the apps", "They're built into the assemblies the browser downloads and into the native apps, where anyone can read them. A key, a password or a connection string belongs to the server: its `appsettings.json` names it and leaves it empty, and each environment sets the value (stop 4).")
        ],
        new("console", "You set Logging:LogLevel:Default to Error in Shared/appsettings.Development.json. The console still shows Information. Why?",
        [
            new("section", "Console has its own LogLevel section, which wins for that logger", true, "Set Logging:Console:LogLevel:Default too, as the file does for each logger.", IsCode: false),
            new("cache", "The app caches its configuration until you rebuild", false, "The value is read; the console logger just has a section of its own that sets it."),
            new("production", "Development files are only read in Production", false, "It's the other way round: appsettings.Development.json is read only in Development.")
        ]));

    public static readonly GuideStop Local = new("local", "Your machine", BitIconName.Lock, "Development values stay on your machine",
        "appsettings.json holds what every environment shares; appsettings.Development.json what only works on your machine.",
        [
            new GuideText("Every value that only works on a developer's machine is in an `appsettings.Development.json`, which only Development reads:"),
            new GuideTable(["Project", "Its Development file holds"], ConfigurationFacts.DevelopmentValues),
            new GuideCode(ConfigurationFacts.ServerApiDevelopment),
            new GuideText("The ethereal.email login is a sample of the format: ethereal.email deletes its accounts after a while. Create your own at [ethereal.email/create](https://ethereal.email/create)" + ConfigurationTourText.Mailpit),
            new GuideText("The server's `appsettings.json` leaves those values empty, and every other environment sets its own, as environment variables or through the deployment's secrets (the CI/CD board, `/boards/ci-cd`). A value it leaves empty stops the app at start where it is required."),
            new GuideCode(ConfigurationFacts.ServerApi),
            new GuideText("A build for any environment but Development leaves `appsettings.Development.json` out: the servers don't publish it, and the clients don't build it in."),
            new GuideCode(ConfigurationFacts.LeftOut),
            new GuideText("If a sample still reaches another environment, copied into `appsettings.json` or an environment variable, the server refuses to start:"),
            new GuideCode(ConfigurationFacts.Refused),
            new GuideText("And the CD refuses to deploy to an environment named Development, where those checks are off:"),
            new GuideCode(ConfigurationFacts.CdRefuses),
            new GuideCallout(false, "Secret scanners skip these files", "`.github/secret_scanning.yml` (GitHub) and `.gitleaks.toml` (gitleaks) leave every `appsettings.Development.json` out, as it holds only values the app refuses elsewhere. So a secret they do report is worth a look.")
        ],
        new("smtp", "Your Test environment needs its own mail server. Where does its connection string go?",
        [
            new("env", "In Test's environment variables or deployment secrets, as ConnectionStrings__smtp", true, "Each environment sets its own values; the repository keeps only empty ones and the Development samples."),
            new("dev", "In Server.Api/appsettings.Development.json", false, "Only Development reads it, and a Test build doesn't even publish it."),
            new("shared", "In Shared/appsettings.json", false, "That file ships inside every client app, where anyone can read the password.")
        ]));

    public static readonly GuideStop Comments = new("comments", "Comments", BitIconName.Comment, "Notes go in _Comment keys",
        "JSON has no comments, so a note on a setting is a key of its own that ends in _Comment or __Comment.",
        [
            new GuideText("Editors flag a `//` line in a `.json` file as an error, so the project writes a note next to the setting it explains, under the same name with `_Comment` or `__Comment` at the end. You've seen them already: `ServerAddress_Comment`, `smtp_Comment`, `BearerTokenExpiration_Comment` with its format, `D.HH:mm:ss`."),
            //#if (aspire == true)
            new GuideText("A note can stand alone in a section, too, like this one in the app host's passwords:"),
            new GuideCode(ConfigurationFacts.AppHostComment),
            //#endif
            //#if (ads == true)
            new GuideCode(ConfigurationFacts.AdsComment),
            //#endif
            new GuideList(
                "No settings class has a property by that name, so nothing binds a note: it documents the value where it's set.",
                "The files stay valid JSON, so their `$schema` (`json.schemastore.org/appsettings.json`) keeps the editor's completion and checks working.",
                "A section bound to a dictionary, like `ConnectionStrings` in `ServerApiSettings`, does get its notes as entries; nothing reads them.")
        ],
        new("note", "You add a RetryDelay setting and want to note its format. What do you write?",
        [
            new("key", "\"RetryDelay_Comment\": \"Format: D.HH:mm:ss\"", true, "A key next to it, the way every note in these files is written.", IsCode: true),
            new("slashes", "// Format: D.HH:mm:ss, above the setting", false, "Editors flag it as an error in a .json file, and the files stop being plain JSON.", IsCode: true),
            new("property", "A Comment property on the settings class", false, "Then the note would be bound like a setting; a _Comment key matches no property.")
        ]));

    public static readonly GuideStop Code = new("code", "In code", BitIconName.Code, "Read settings through a settings class",
        "Each app binds its whole configuration to a settings class, and code injects that class.",
        [
            new GuideText("Each project has a settings class, which extends the one of the project under it, so the classes stack like the files. Each app binds its own class to its whole configuration" + ConfigurationTourText.ServerWebBinds),
            new GuideVisual(ConfigurationVisuals.Classes),
            new GuideCode(ConfigurationFacts.SettingsClass),
            new GuideText("It's registered as options, which validate it at start, and as the class itself, which is what code injects:"),
            new GuideCode(ConfigurationFacts.Registration),
            new GuideCode(ConfigurationFacts.Injected),
            new GuideText("Every controller has it already, as `AppSettings` on `AppControllerBase`. It's bound once, the first time it's asked for, so a value changed in a file while the app runs is read at its next start."),
            new GuideText("For a key no class carries, inject `IConfiguration` and read it by its path, `section:key`, or `GetValue<T>`, as `Program.cs` does with `GetValue<bool>(\"MigrateDatabaseAndExit\")`. The content security policy reads both ways:"),
            new GuideCode(ConfigurationFacts.RawConfiguration)
        ],
        new("typed", "You add \"Features\": { \"Beta\": true } to Server.Api's appsettings.json. How does a controller read it typed?",
        [
            new("property", "Add a Features property to ServerApiSettings and read AppSettings.Features.Beta", true, "ServerApiSettings is bound to the whole configuration, so a property of that name picks the section up.", IsCode: false),
            new("ioptions", "Inject IOptions<FeaturesOptions>", false, "Nothing binds FeaturesOptions, so it resolves anyway, with its defaults, and Beta is false without a word.", IsCode: true),
            new("config", "Inject IConfiguration and read configuration[\"Beta\"]", false, "That's untyped, and the path is Features:Beta: Beta alone is null.", IsCode: true)
        ]));

    public static readonly GuideStop Validation = new("validation", "Validation", BitIconName.Shield, "A wrong setting stops the app at start",
        "Data annotations and Validate() are checked as the app starts, by a validator generated when you build.",
        [
            new GuideText("Each settings class has a validator next to it, a `partial` class marked `[OptionsValidator]`. The options source generator writes it when you build, so the data annotations and the `Validate()` override are checked without reflection, which trimming and AOT need."),
            new GuideCode(ConfigurationFacts.Validator),
            new GuideList(
                "`ValidateOnStart()` runs it as the server starts, so a missing `[Required]` value stops the app with the setting's name, not later on the request that needs it.",
                "The browser, MAUI, Windows and Linux apps don't start through ASP.NET Core's host, which is what runs `ValidateOnStart`, so their `Program.cs` runs the same startup validators itself, right after building."),
            new GuideCallout(true, "A nested object needs [ValidateObjectMembers]", "A settings object inside another is validated only when its property has `[ValidateObjectMembers]`, or `[ValidateEnumeratedItems]` for a collection, as `Identity` and `Email` do. The build warns, SYSLIB1212, when a nested type has validation attributes but its property is missing it.")
        ],
        new("nested", "You add a Payments object with a [Required] ApiKey to ServerApiSettings and leave it empty. The app starts. Why?",
        [
            new("missing", "The Payments property lacks [ValidateObjectMembers]", true, "Without it the validator never looks inside; the build's SYSLIB1212 warning said so.", IsCode: false),
            new("dev", "Validation is off in Development", false, "It runs in every environment; only the checks against the Development samples are skipped there."),
            new("runtime", "Validation only runs when the setting is first read", false, "ValidateOnStart runs it as the app starts.")
        ]));

    public static readonly GuideStop Environments = new("environments", "Environments", BitIconName.WebEnvironment, "Environments: Development, Test, Staging, Production",
        "AppEnvironment.Current names the environment, and with it which appsettings.{environment}.json each app reads.",
        [
            new GuideTable(["Environment", "What it is"],
            [
                ["Development", "your machine; reads the `.Development.json` files"],
                ["Test", "a test deployment; add `.Test.json` files next to the others if it needs values of its own"],
                ["Staging", "a deployment that rehearses Production; reads `.Staging.json` files you add"],
                ["Production", "the live app; reads the `.Production.json` files"]
            ]),
            new GuideText("The native apps, on Android, iOS, macOS, Windows and Linux, get no environment variable from a deployment to take their environment from, so `AppEnvironment` gets it from the build: `-c Debug` is Development, `-c Release` is Production, and `-p:Environment=Test` or `Staging` names another."),
            new GuideCode(ConfigurationFacts.EnvironmentBuild),
            new GuideTable(["Build", "Starts as"],
            [
                ["`dotnet publish -c Debug`", "Development"],
                ["`dotnet publish -c Release -p:Environment=Test`", "Test"],
                ["`dotnet publish -c Release -p:Environment=Staging`", "Staging"],
                ["`dotnet publish -c Release`", "Production"]
            ]),
            new GuideText("The servers then set it from ASP.NET Core's environment as they start (`AppEnvironment.Set(builder.Environment.EnvironmentName)`, in the Server.Web code of stop 2): `ASPNETCORE_ENVIRONMENT`, which `launchSettings.json` sets to Development on your machine and the deployment sets elsewhere. The browser app does the same with the environment the server it's loaded from hands it. So there it's the deployment's; the MAUI, Windows and Linux apps keep the one they were built with.")
        ],
        new("hybrid", "A Windows app built with -c Release reads appsettings.Production.json on a PC where ASPNETCORE_ENVIRONMENT is Test. Why?",
        [
            new("build", "Its environment was set when it was built; build it with -p:Environment=Test", true, "The MAUI, Windows and Linux apps keep the environment of their build.", IsCode: false),
            new("restart", "The PC needs a restart to pick up the variable", false, "A restart changes nothing: the app never reads ASPNETCORE_ENVIRONMENT."),
            new("missing", "It has no appsettings.Test.json", false, "It would still be Production, and read Production's files.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Files, Stack, Override, Local, Comments, Code, Validation, Environments];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.FabricFolder, "Each project has appsettings.json and a file per environment; each app reads those of the projects it's built from."),
        new(BitIconName.Stack, "Shared, then Client.Core, then the app's own; on a server, user secrets, environment variables and the command line above them all."),
        new(BitIconName.SettingsAdd, "Write a value once, low in the stack; override it only where it differs. A logger's own section beats Logging:LogLevel."),
        new(BitIconName.PageLock, "Shared's and the clients' files ship inside the apps: secrets go in the server's files or the deployment's variables."),
        new(BitIconName.Lock, "appsettings.Development.json is your machine's alone: other builds leave it out, and the server refuses its samples elsewhere."),
        new(BitIconName.Comment, "A note on a setting is a Name_Comment key next to it."),
        new(BitIconName.Code, "Inject the settings class, ServerApiSettings or ClientCoreSettings; IConfiguration for a key no class carries."),
        new(BitIconName.Shield, "A generated validator checks every setting at start; a nested object needs [ValidateObjectMembers]."),
        new(BitIconName.WebEnvironment, "Servers and the browser take the deployment's environment; the MAUI, Windows and Linux apps keep their build's.")
    ];
}

/// <summary>A line of the tour that depends on the project's options.</summary>
public static class ConfigurationTourText
{
    //#if (api == "Integrated")
    public const string ServerWebBinds = ": Server.Web binds `ServerWebSettings`, and `ServerApiSettings` too, as it hosts the api.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string ServerWebBinds = ": Server.Web binds `ServerWebSettings`, Server.Api `ServerApiSettings`.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif


    //#if (aspire == true)
    public const string Mailpit = ", or run the app host, whose Mailpit catches every email the app sends.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string Mailpit = ".";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif
}
