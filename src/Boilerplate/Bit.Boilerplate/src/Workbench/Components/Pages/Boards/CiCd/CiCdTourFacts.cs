//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.CiCd;

/// <summary>
/// How the project builds, tests and deploys itself with GitHub Actions, stop by stop, read from the workflows and the code
/// each stop points at, in the template's conditions of what each part describes.
/// </summary>
public static class CiCdTourFacts
{
    public static readonly GuideStop Environments = new("environments", "Environments", BitIconName.WebEnvironment, "Environments: one name for every app",
        "AppEnvironment tells the server and every app where it runs, and for the native apps the build decides it.",
        [
            new GuideText("`AppEnvironment` tells every part of the app - the server, the web app and the Android, iOS, Windows, macOS and Linux apps - which environment it runs in: `Development`, `Test`, `Staging` or `Production`. ASP.NET Core reads its environment from a variable when it starts; a phone or a desktop app has no such variable, so the build fixes it."),
            new GuideTable(["You build with", "It runs as"],
            [
                ["`-c Debug`", "`Development`"],
                ["`-c Release`", "`Production`"],
                ["`-c Release -p:Environment=Test`", "`Test`, or whichever name you pass, such as `Staging`; only Test and Production have workflows"]
            ]),
            new GuideCode(CiCdFacts.EnvironmentBuild),
            new GuideText("The name is also a compile-time constant, so C# can check the `Development` symbol in a conditional compilation block. The servers then set it from `ASPNETCORE_ENVIRONMENT` as they start, over the built-in name, which a deployment sets to the environment it deploys, and the web app in the browser takes it from the server it loads from."),
            new GuideText("Code asks with `AppEnvironment.IsDevelopment()`, `IsTest()`, `IsStaging()` or `IsProduction()`, or reads `AppEnvironment.Current`:"),
            new GuideCode(CiCdFacts.EnvironmentApi),
            new GuideCallout(true, "Development is never deployed", "It's a developer's machine: a build for any other environment leaves `appsettings.Development.json` out of the apps it ships (the Configuration board, `/boards/configuration`), and the CD's first job refuses an environment named Development.")
        ],
        new("android", "You publish the Android app with dotnet publish -c Release to try it on Test, and it says it runs in Production. Why?",
        [
            new("name", "Nothing named the environment: add -p:Environment=Test", true, "A Release build is Production unless -p:Environment names another; the CD passes the one it deploys."),
            new("variable", "The phone has no ASPNETCORE_ENVIRONMENT set", false, "A native app never reads it: its environment is fixed when it's built."),
            new("debug", "Test needs -c Debug", false, "Debug means Development. Test is a Release build with -p:Environment=Test.")
        ]));

    public static readonly GuideStop Workflows = new("workflows", "Workflows", BitIconName.Flow, "Five workflows, one shared set of jobs",
        "A tag starts a deployment, and cd-template.yml runs the jobs both environments share, CI first.",
        [
            new GuideTable(["Workflow", "What it does, and what runs it"],
            [
                ["`cd-test.yml`", "Deploys a commit to the Test environment. Runs on the tag `test-<short commit id>` pushed on the commit to try, or by hand on such a tag to go back to it."],
                ["`cd-production.yml`", "Deploys a version to the Production environment. Runs on the tag `v<Version>` pushed on a commit of `main`, or by hand: on such a tag to roll back, or on `main` to run one part of a release again."],
                ["`cd-template.yml`", "The jobs both deployments share, with `ENV_NAME` naming the environment. Called by the two above."],
                ["`ci.yml`", "Checks the formatting, builds the whole solution with the code style enforced, checks the api's compatibility and runs the tests, but the Workbench's. Called by `cd-template.yml` before every deployment; by hand only when truly needed."],
                ["`ci-workbench.yml`", "Runs the Workbench's tests, which no deployment waits on. By hand only: `gh workflow run ci-workbench.yml --ref <branch>`."]
            ]),
            new GuideVisual(CiCdVisuals.Pipeline),
            new GuideText("The two CD workflows only check their tag, then call `cd-template.yml` with that commit and `ENV_NAME` set to `Test` or `Production`. So a job you add, or one you turn on, goes in `cd-template.yml`, and both environments get it; an `if:` on `inputs.ENV_NAME` keeps it to one."),
            new GuideText("The runs of one workflow queue up instead of overlapping, and one that has started is never cancelled halfway: two tags pushed close together would otherwise finish out of order and leave the older commit deployed."),
            new GuideCode(CiCdFacts.Queue),
            new GuideText("Two steps use short composite actions from [bitfoundation/bitfabric](https://github.com/bitfoundation/bitfabric/tree/main/.github/actions/bit-bp), at the release tag of the template version `bit.json` records, so the workflows stay short and get their fixes with each upgrade:"),
            new GuideList(
                "`bit-setup` installs the bit CLI and runs `bit setup`, which installs only what the runner is missing, such as Node.js, the .NET workloads or the Android SDK.",
                "`artifact-signing` lets `vpk pack` sign the Windows app with Azure Artifact Signing.",
                "Each is a few lines of YAML. To stop depending on that repository, copy one into this repository and point its step at the copy.")
        ],
        new("workflow", "You want the Android app built in every deployment, next to the server. Which workflow do you change?",
        [
            new("template", "cd-template.yml, where its job is", true, "The jobs both environments run live there; cd-test.yml and cd-production.yml only check the tag and call it."),
            new("production", "cd-production.yml", false, "It checks the version tag and calls cd-template.yml; it has no build of its own."),
            new("ci", "ci.yml", false, "CI only checks the code; nothing it builds ships.")
        ]));

    public static readonly GuideStop Test = new("test", "Test", BitIconName.TestBeaker, "Test: try any commit by its tag",
        "Every change lives on a branch off main; push a test- tag on its commit and Test runs it.",
        [
            new GuideText("`main` is the project's only long-lived branch, where finished work comes together. Every change, a feature or a hotfix, is made on a branch of its own off `main`, deployed to Test to try it there, and merged into `main` through a pull request, which deploys nothing."),
            new GuideVisual(CiCdVisuals.Lanes),
            new GuideText("Test deploys a tag too, one that names the commit it deploys, pushed by hand:"),
            new GuideCode(CiCdFacts.TestTag),
            new GuideText("`cd-test.yml` refuses any other tag and a branch:"),
            new GuideCode(CiCdFacts.TestTagCheck),
            new GuideList(
            [
                "So each version on Test shows the commit it came from: in its tag, in its run, and on the About page of each app it builds, which links to the run and the commit on Test even in a private repository.",
                "Test runs the commit of the tag deployed to it last, from whichever branch.",
                "To go back, run it by hand on an older tag: `gh workflow run cd-test.yml --ref test-1a2b3c4`.",
                //#if (aspire == true)
                "When the commit Test ran has migrations the one deployed next doesn't, the deployment undoes them with the image that was running, the way it does for an older commit (`DeploymentMigrations.cs`, stop 8); Production never undoes them.",
                //#endif
                "Test's Android, iOS, Windows and Linux apps take the run's number as their build number, so each Test deployment installs as an update."
            ])
        ],
        new("last", "A teammate pushes test-1a2b3c4 on their branch; a minute later you push test-9f8e7d6 on yours. What does Test run afterwards?",
        [
            new("yours", "Your commit: the tag deployed last", true, "The runs queue, so theirs deploys first and yours replaces it. Tell each other, or one of you tries the wrong commit."),
            new("both", "Both branches, merged", false, "Nothing merges anything: Test runs exactly the commit its last tag names."),
            new("theirs", "Theirs: yours waits until their branch is merged", false, "A tag deploys as soon as the run before it ends; merging has nothing to do with Test.")
        ]));

    public static readonly GuideStop Production = new("production", "Production", BitIconName.Rocket, "Production: ship a version",
        "Raise the version in a pull request, merge it, then push the tag v<Version> on main's commit.",
        [
            new GuideText("Production deploys a version, not a branch. The version is `<Version>` in `src/Directory.Build.props`: the first release ships `0.0.1`, and each later one raises it."),
            new GuideCode(CiCdFacts.Version),
            new GuideList(
                "A pull request raises `<Version>` and runs `bit api release`, which keeps the api it ships as `openapi/<version>.json`.",
                "It is merged into `main`, which deploys nothing.",
                "Then you push the tag of that version on `main`'s commit:"),
            new GuideCode(CiCdFacts.VersionTag),
            new GuideText("`cd-production.yml` refuses any tag other than `v` and the version its commit holds, a commit that isn't on `main`, and a version `bit api release` kept no document of:"),
            new GuideCode(CiCdFacts.VersionTagCheck),
            new GuideList(
            [
                "To roll back, run it by hand on an older tag: `gh workflow run cd-production.yml --ref v1.2.2`.",
                "Each CD runs `ci.yml` first, alongside the server's build, and deploys or publishes nothing until it passes.",
                //#if (aspire == true)
                "Production deploys only a recorded api: `bit api check --release` stops the deployment unless the release kept the api it ships as `openapi/<version>.json` and that api still works for every app version the server supports (the Force update board, `/boards/force-update`)."
                //#endif
            ]),
            new GuideText("When only one part of a release failed, such as the Android app, run that part alone, by hand on `main`. The workflows are then `main`'s and the code is the tag's, so a fix to a workflow needs no new tag:"),
            new GuideCode(CiCdFacts.OnePart)
        ],
        new("branch", "You pushed v1.4.0 on your branch's last commit, the one the pull request squashed into main. What happens?",
        [
            new("refused", "The run stops: that commit isn't on main", true, "A squash merge makes a new commit on main. Tag that one."),
            new("deploys", "It deploys, since the version matches", false, "The version is only half the check; the commit must also be on main."),
            new("waits", "It waits until the commit reaches main", false, "Nothing waits: it fails at once, and you push the tag again on main's commit.")
        ]));

    public static readonly GuideStop Ci = new("ci", "CI in CD", BitIconName.Build, "CI runs inside each deployment",
        "No workflow runs on a pull request: you run bit check before it, and every test but the Workbench's runs in the next deployment.",
        [
            new GuideText("A private repository's Actions minutes are limited, so CI never runs on its own, only on GitHub as part of each CD: a pull request or a merge starts no workflow, and only a `test-` or a version tag starts one by itself."),
            new GuideCode(CiCdFacts.CiSteps),
            new GuideText("Before opening a pull request, and after each round of changes, run the checks CI runs that a change can break:"),
            new GuideCode(CiCdFacts.Check),
            new GuideText("`bit check` checks the code style of the changed C# files and the formatting, runs `bit api check`, and runs the tests that cover the change in each test project, found by the types and components the changed files declare."),
            new GuideList(
                "Every test but the Workbench's then runs in the CI of the next deployment, the Test CD of the branch's commit included, which deploys nothing until it passes.",
                "A deployment doesn't test the same files twice: when a run of the last 90 days passed them, on Test or in an earlier try of the release, CI skips its steps and links to that run.",
                "To run CI on GitHub without deploying, only when it is truly needed: `gh workflow run ci.yml --ref <branch>`, since it spends the minutes the deployments need.",
                "In a public repository, every build also gets a signed attestation of the commit and the run that made it, which `gh attestation verify` checks, and the About page links to them.")
        ],
        new("nocheck", "You opened a pull request and no check runs on it. What do you do?",
        [
            new("bitcheck", "Nothing is wrong: run bit check yourself before asking for a review", true, "Pull requests start no workflow on purpose; every test but the Workbench's runs in the next deployment's CI."),
            new("enable", "Turn GitHub Actions on for pull requests", false, "That would spend the minutes the deployments need, on every push of every pull request."),
            new("broken", "The workflow file is broken: fix ci.yml", false, "ci.yml runs only when a CD calls it, or by hand.")
        ]));

    //#if (aspire == true)
    public static readonly GuideStop Server = new("server", "The server", BitIconName.Server, "The server: built on GitHub, run on yours",
        "GitHub builds the images; a runner on your own Linux server pulls them and swaps the containers.",
        [
            new GuideText("The server is a Docker Compose project that .NET Aspire publishes from the app host, running on your own Linux server. `build_server`, on a GitHub-hosted runner, builds its images, pushes them to GitHub Container Registry tagged with the environment and the commit, and publishes the Compose files. `deploy_server`, on a self-hosted runner on the server labeled with the environment's name, does the rest:"),
            new GuideVisual(CiCdVisuals.Deploy),
            //#if (cloudflare == true)
            new GuideText("The server holds only Docker, the runner and `jq`, no SDK and no source code, and it keeps every inbound port closed: the runner pulls its jobs from GitHub, and the Cloudflare Tunnel dials out. The `deploy` skill (`.github/agents/deploy.agent.md`) sets it all up: the server, the runner, the tunnel and the secrets."),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("The server holds only Docker, the runner and `jq`, no SDK and no source code, and only 80 and 443 reach it: Caddy takes them and gets each public address its certificate, and the runner pulls its jobs from GitHub. The `deploy` skill (`.github/agents/deploy.agent.md`) sets it all up: the server, the runner, the DNS and the secrets."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideText("Users see no downtime: each new container starts next to the running one with no visitor reaching it. Once every new one is healthy, they take over together and the old ones stop, so all the apps change at once or none does, to a newer version or an older one."),
            new GuideCode(CiCdFacts.Swap),
            new GuideList(
                "Healthy is Docker's health check of the container, its `/alive`. A new container gets ten minutes to reach it.",
                "`/health` also runs every dependency's check. A failing one is reported as a warning and doesn't stop the swap: a dependency both versions share, such as an outside service that is down, would then block the deployment that fixes it.",
                "Old images older than 72 hours are removed from the server; those of the running containers stay.",
                "The Aspire dashboard and DbGate run on the server too, reachable only through SSH; the `deploy` skill says how.")
        ],
        new("unhealthy", "A new container never gets healthy. What do users get?",
        [
            new("old", "The old version, which keeps serving on the new schema", true, "The old containers stop only after every new one is healthy, so the failed ones go and the old ones stay."),
            new("error", "An error page until you fix it", false, "Nothing stops before the new version is healthy, so the old one keeps answering."),
            new("half", "The new version, half started", false, "A container that isn't healthy is never left serving; the deployment removes it.")
        ]));

    public static readonly GuideStop Downtime = new("downtime", "Zero downtime", BitIconName.DatabaseSync, "Zero downtime: two versions on one database",
        "A deployment never takes the app down, so for a while the old version and the new one share the database.",
        [
            new GuideText("No deployment stops the app to update it, so users never see it down, whatever the hour. The price is that the old version keeps running on the database the new version changes: it serves while the migrations run and until every new container is healthy, and for good when a new container fails after it started. So each migration has to keep the version before it working."),
            new GuideVisual(CiCdVisuals.Required),
            new GuideText("A new required column is the change that breaks this most often. The old version doesn't know the column, so every row it saves leaves it out:"),
            new GuideList(
                "For the rows already there, EF Core gives a new required column a default when it adds the migration: `\"\"`, `0` or `Guid.Empty`. The old version's new rows get it too, so the table fills with values that look real and aren't, and nothing reports them.",
                "A required foreign key, such as a `BrandId` on products, gets `Guid.Empty`, which no brand has, so on a table that has rows the database refuses the key and the migration fails. The deployment stops there, undoes what it applied and leaves the old version serving."),
            new GuideText("So a new required value takes two releases:"),
            new GuideTable(["Release", "The migration", "The code"],
            [
                ["1", "adds the column as optional, or with a default that means something, and fills it for the rows already there", "writes it on every row it saves, and copes with a row without it"],
                ["2, once every running version fills it", "fills the rows the old version saved meanwhile, then makes it required", "relies on it"]
            ]),
            new GuideText("The apps installed on phones and desktops update later than the server, so the api keeps the same promise to them, which `bit api check` holds (the Force update board, `/boards/force-update`).")
        ],
        new("required", "You add a required BrandId foreign key to products in one migration, and the table has rows. What happens when you deploy?",
        [
            new("fails", "The migration fails, and the old version keeps serving", true, "The rows already there get Guid.Empty, which no brand has, so the key can't be added; no new container has started, so users keep the old version."),
            new("empty", "It deploys, and the products already there get no brand", false, "Guid.Empty points at no brand, so the database refuses the key and the migration fails."),
            new("down", "The app is down until you fix the migration", false, "The migrations run while the old version serves, and a failed one starts no new container.")
        ]));

    public static readonly GuideStop Data = new("data", "Migrations", BitIconName.Database, "Migrations, rollbacks and the data",
        "Migrations run while the old version still serves, so each one keeps that version working.",
        [
            new GuideText("Each deployment runs the database migrations on their own, in a one-shot container, before any new app container starts. The old version is still serving then, so each migration has to keep it working: add a column in one release and drop the old one in a later release, instead of renaming it in one go."),
            new GuideTable(["When", "The database"],
            [
                ["a deployment fails before any new container starts", "the deployment runs the `Down` of the migrations it applied, so a migration's `Down` has to really undo it"],
                ["it fails once a new container has started", "stays ahead: its background jobs may have saved something, so the old version runs on the newer database, and undoing the migrations is left to a person"],
                ["you deploy an earlier version to Production to roll back", "keeps the newer version's migrations and what was saved since, so publishing the newer version again finds it there"],
                ["you deploy an earlier commit to Test", "once it is up, the deployment runs the `Down` of the migrations that commit doesn't have, with the image that was running"]
            ]),
            new GuideText("To roll back, deploy an earlier commit again, by its tag; its images are still in the registry. Only the image that was running knows the `Down` of the migrations the earlier one lacks, which is why Test's deployment uses it. `DeploymentMigrations` prints where the database stands for the deploy job:"),
            new GuideCode(CiCdFacts.Migrations),
            new GuideCallout(true, "Some migrations stay applied", "EF Core runs the `Down` of the migrations after the one it goes back to, in the order of their ids, which is the order they were added in and not always the one they reached `main` in. A migration that only one image has before that one stays applied, and the deployment names it in a warning; `DeploymentMigrations` has an example."),
            new GuideList(
                "The data lives in Docker volumes on the server, so back them up off the server.",
                "The database password takes effect only while its volume is still empty.")
        ],
        new("rename", "You need to rename the column Name to Title. What's the safe way?",
        [
            new("expand", "Add Title in one release, and drop Name in a later one", true, "While the migration runs, the old version still reads Name; it is gone only once no running version needs it."),
            new("rename", "Rename it in one migration: its Down renames it back", false, "The old version, still serving while the new one starts, breaks the moment Name is gone."),
            new("night", "Rename it, and deploy when nobody is online", false, "The old version serves throughout the deployment whatever the hour, and a failure after the swap leaves it on the new schema.")
        ]));
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly GuideStop Server = new("server", "The server", BitIconName.Server, "The server isn't deployed yet",
        "This project has no .NET Aspire app host, so the CD builds the apps and doesn't deploy the server.",
        [
            new GuideText("The CD deploys the server as a Docker Compose project that .NET Aspire publishes from the app host, and this project was created without one. Bring .NET Aspire in with the `template-diff` skill (`.github/agents/template-diff.agent.md`), and the `deploy` skill (`.github/agents/deploy.agent.md`) sets up the rest: the server, its runner and the secrets.")
        ],
        new("deploy", "You want the CD to deploy the server. What comes first?",
        [
            new("aspire", "Bring .NET Aspire in with the template-diff skill", true, "The deployment publishes the server from the app host; then the deploy skill sets up the server and its secrets."),
            new("job", "Turn the deploy_server job on", false, "There is none in this project: it comes with .NET Aspire."),
            new("docker", "Write a Dockerfile and a compose file by hand", false, "The CD expects the Compose project Aspire publishes, and its migrations and swap steps rely on it.")
        ]));
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideStop Apps = new("apps", "The apps", BitIconName.Devices3, "The Windows, Linux, Android and iOS apps",
        "The same CD builds the native apps, once you turn their jobs on, and leaves the store to you.",
        [
            new GuideText("The same CD builds the native apps next to the server and leaves them as artifacts of the run for a day, which keeps the runs inside the storage GitHub Free includes; publishing them to the stores is up to you. Each app's job is off until you turn it on for the environments that build it:"),
            new GuideCode(CiCdFacts.AppJobOff),
            new GuideTable(["App", "The CD makes", "Signed with"],
            [
                ["Windows", "an installer with automatic updates (Velopack)", "Azure Artifact Signing, once the `CODE_SIGNING_*` settings are there, so Windows shows your organization as the publisher"],
                ["Linux", "an AppImage with automatic updates (Velopack)", "nothing Linux checks; in a public repository, GitHub's attestation shows which run built it"],
                ["Android", "an `.aab` for Google Play, for the arm64 processors of phones and tablets", "your keystore: `bit pipeline` creates it, and `bit keys android` writes one as a file"],
                ["iOS", "an `.ipa` for the App Store", "a certificate and a provisioning profile, with no Mac: given an App Store Connect API key, `bit pipeline` creates them, and `bit keys apple` writes them as files"]
            ]),
            new GuideCallout(true, "Keep the Android keystore safe", "Without it you can't update the app on Google Play."),
            new GuideText("Each environment builds its apps with an id and a name of its own, `APP_ID` and `APP_TITLE`, so the Test and Production apps install side by side.")
        ],
        new("ios", "You want the iOS app built only when Production deploys. What do you change?",
        [
            new("if", "The false in its job's if becomes inputs.ENV_NAME == 'Production'", true, "Both environments run cd-template.yml; the condition on ENV_NAME keeps the job to one.", IsCode: true),
            new("test", "Remove the job from cd-test.yml", false, "cd-test.yml has no app jobs: it calls cd-template.yml, as cd-production.yml does."),
            new("off", "Nothing: the false in its if only skips Test", false, "false is false in every environment: the job never runs until you change it.")
        ]));

    public static readonly GuideStop Settings = new("settings", "Settings and secrets", BitIconName.SettingsSecure, "Settings and secrets, per environment",
        "Each GitHub environment holds its own variables and secrets, and bit pipeline fills them in.",
        [
            new GuideText("Each GitHub environment, `Test` and `Production`, has its own variables and secrets (the repository's Settings → Environments), so the same workflows deploy each environment with its own values. Before it builds, the CD writes the environment's values, such as `ServerAddress`, into the `appsettings*.json` files, so they are built into that environment's apps:"),
            new GuideCode(CiCdFacts.AppSettingsStep),
            new GuideText("Run `bit pipeline` in the repository. It reads the secrets the workflows use, creates the environments they deploy to, and stores each secret in its environment."),
            new GuideCode(CiCdFacts.PipelineCommand),
            new GuideList(
                "It creates what it can on its own: the app certificate, the VAPID key pair, the database and Redis passwords and the Android signing key, and with an App Store Connect API key you give it, the iOS app's signing.",
                "It asks for the rest, and an empty answer skips one: among them the files only you can make at Google and Apple for push notifications and Sign in with Apple, from which it stores their secrets (the Messaging board, `/boards/messaging`, and the Identity board, `/boards/identity`).",
                "It also locks the repository down: only collaborators open pull requests, the workflows' token is read-only and Dependabot alerts are on."),
            new GuideTable(["Name", "Kind", "Holds"], CiCdFacts.SettingRows),
            new GuideText("A changed value reaches an environment with its next deployment. A value built into the apps, such as `SERVER_ADDRESS`, needs a new build: run the workflow by hand on the tag the environment runs, such as `gh workflow run cd-production.yml --ref v1.2.3`, which builds and deploys that commit again."),
            //#if (aspire == true)
            new GuideText("A setting only the server reads, such as `SMTP_CONNECTION_STRING` or a setting of its own (next stop), needs no build. Set it with the GitHub CLI, then run only the `deploy server` job of the environment's last deployment again, here or with Re-run jobs on the run's page: it reads the environment's values afresh, writes the server's settings files and swaps the containers as every deployment does, with no downtime."),
            new GuideCode(CiCdFacts.ServerSettingOnly),
            new GuideCallout(true, "Within a day", "The job takes the Compose project from its run's artifacts, which are kept for a day. After that, run the workflow on the tag, as above: it builds again, and the setting goes out with it."),
            //#endif
            new GuideText("`cd-template.yml` is the final word on what each job reads.")
        ],
        new("address", "You changed SERVER_ADDRESS in Production, and the Android app still calls the old address. Why?",
        [
            new("built", "The app was built with the old one: deploy again so it's rebuilt", true, "The CD writes the address into appsettings.json before the build, so each app carries the one it was built with."),
            new("cache", "The server caches its settings: restart it", false, "The Android app never asks the server for its address; it's built in."),
            new("secret", "It has to be a secret, not a variable", false, "Secret or variable, it's read when the CD runs; only a new build carries a new value.")
        ]));

    //#if (aspire == true)
    public static readonly GuideStop OnePerSetting = new("setting", "One per setting", BitIconName.Settings, "One secret or variable per setting",
        "Any other setting of the server's apps is a secret or a variable of its own, named after its app and its key.",
        [
            new GuideText("A setting no variable or secret of the last stop carries - an AI key, an external sign-in, the SMS provider, a model name, a feature flag - is a secret or a variable of its own, named after the app it goes to and the setting's key in `appsettings.json`, with `__` between the parts. The deployment writes each one into that app's settings file on the server, so changing one setting changes it and nothing else."),
            new GuideVisual(CiCdVisuals.Setting),
            new GuideCode(CiCdFacts.SetOne),
            //#if (api == "Standalone")
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("The api's settings are in `Boilerplate.Server.Api`'s `appsettings.json` and the web app's in `Boilerplate.Server.Web`'s, and a setting goes to the app whose file has it."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#else
            new GuideText("The api runs inside the web app, so its settings are `SERVERWEB__` secrets too. A `SERVERAPI__` secret goes there as well, rather than nowhere, so the `SERVERAPI__` names `bit pipeline` stores work too."),
            //#endif
            new GuideCallout(false, "A secret for a key, a variable for the rest", "GitHub blanks a secret's value out of every log of the repository's workflows, so a secret holding `true` or a short name hides that word wherever it appears, while a variable can be read back in the repository's settings."),
            new GuideList(
            [
                "GitHub keeps both names in upper case, which .NET's configuration doesn't mind.",
                "An environment holds up to 100 secrets and 100 variables.",
                //#if (cloudflare == true)
                "The api's `Cloudflare` token and zone come from `CLOUDFLARE_TOKEN` and `CLOUDFLARE_ZONE`, so they need no secret of their own.",
                //#endif
                //#if (notification == true)
                "The api's `AdsPushAPNS:AppBundleIdentifier` comes from `APP_ID`, the bundle id the iOS job builds the app with, unless a setting of its own names another, and `AdsPushAPNS:EnvironmentType` is `Production` outside Development, so iOS push needs only the key's three secrets.",
                //#endif
            ]),
            new GuideText("The deployment reads them with `jq`, which the server needs installed, and stops, saying which one and why, when one:"),
            new GuideCode(CiCdFacts.SettingName),
            new GuideList(
            [
                "names no app, such as `SERVERWB__...`;",
                "sets a setting another one sets too, a secret and a variable included, or one the deployment writes itself, such as `TrustedOrigins__100`;",
                "holds a single quote or a line break;",
                "sets `SupportedAppVersions` or `APP_VERSION`, which stay in the code, where `bit api check` reads them."
            ])
        ],
        new("flag", "You set the web app's WebAppRender:PrerenderEnabled to true with a secret instead of a variable. What goes wrong?",
        [
            new("logs", "Every \"true\" in the workflows' logs turns into ***", true, "GitHub blanks a secret's value wherever it appears. Make it a variable."),
            new("type", "The app reads it as text and fails to start", false, "Secret or variable, it lands as true in the settings file, which .NET reads as a bool."),
            new("same", "Nothing: a secret and a variable are the same to the deployment", false, "The app gets the same value, but the logs don't.")
        ]));
    //#endif

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops =
    [
        Environments, Workflows, Test, Production, Ci, Server,
        //#if (aspire == true)
        Downtime, Data,
        //#endif
        Apps, Settings,
        //#if (aspire == true)
        OnePerSetting
        //#endif
    ];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.WebEnvironment, "AppEnvironment names the environment; for the native apps the build fixes it (-c Release -p:Environment=Test)."),
        new(BitIconName.Flow, "A tag starts cd-test.yml or cd-production.yml; both call cd-template.yml, where the jobs live."),
        new(BitIconName.TestBeaker, "A branch off main reaches Test through a test-<commit id> tag; Test runs the tag deployed last."),
        new(BitIconName.Rocket, "Production: raise <Version> and run bit api release in a pull request, merge, tag v<Version> on main."),
        new(BitIconName.Build, "No workflow runs on a pull request: run bit check; every test but the Workbench's runs in the next deployment's CI."),
        //#if (aspire == true)
        new(BitIconName.Server, "The server's images build on GitHub; your server's runner pulls them and swaps the containers with no downtime."),
        new(BitIconName.DatabaseSync, "The old version runs on the new database for a while: a new required column is optional in one release, required in the next."),
        new(BitIconName.Database, "Migrations run while the old version serves: keep each one compatible, and its Down a real undo."),
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        new(BitIconName.Server, "The server deploys once .NET Aspire is in the project (template-diff), and the deploy skill sets it up."),
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        new(BitIconName.Devices3, "The app jobs are off until you turn them on per environment; keep the Android keystore safe."),
        //#if (aspire == true)
        new(BitIconName.SettingsSecure, "Each environment has its own variables and secrets; bit pipeline makes or asks for each. A server-only one goes out by re-running deploy server, with no build."),
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        new(BitIconName.SettingsSecure, "Each environment has its own variables and secrets; bit pipeline makes or asks for each."),
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        //#if (aspire == true)
        new(BitIconName.Settings, "Any other setting is <APP>__<Section>__<Key>: a secret for a key, a variable for the rest.")
        //#endif
    ];
}
