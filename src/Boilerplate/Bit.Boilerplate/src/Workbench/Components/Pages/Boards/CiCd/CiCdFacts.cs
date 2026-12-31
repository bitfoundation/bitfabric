//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.CiCd;

/// <summary>A job of the pipeline: its name in the workflow, where it runs or what starts it, what it does in a few words, and whether it is off until turned on.</summary>
public sealed record CiCdJob(string Name, string Where, string Note, bool IsOff = false);

/// <summary>A row of the pipeline's jobs: the ones that run at the same point, under a label of what they wait for.</summary>
public sealed record CiCdTier(string Label, CiCdJob[] Jobs);

/// <summary>A step on the way from a change to an environment: a label, and the tag, command or result under it.</summary>
public sealed record CiCdStep(string Label, string? Detail = null);

/// <summary>A way to an environment, from the change to the environment running it, or a way a change goes, warned against when it breaks something.</summary>
public sealed record CiCdLane(string Title, string IconName, CiCdStep[] Steps, bool IsWarning = false);

/// <summary>Which version of the apps users reach while a step of the server's deployment runs.</summary>
public enum CiCdServing
{
    Old,
    OldThenNew,
    New
}

/// <summary>A step of the server's deployment, in the order the jobs run them: its name in the workflow, what it does and which version serves meanwhile.</summary>
public sealed record CiCdDeployStep(string IconName, string Name, string Note, CiCdServing Serving);

/// <summary>A setting of an app's appsettings.json set by a secret or a variable of its own: the app, its file, its key, the name and whether it is a secret, with a value to set a variable to.</summary>
public sealed record CiCdSetting(string App, string File, string Key, string Name, bool IsSecret, string? Value = null);

/// <summary>
/// What the CI/CD board shows, read from .github/workflows, the code it points at and bit CLI's commands. The excerpts are the
/// project's code, trimmed to the lines a block is about. Each part is in the template's conditions of what it describes: the
/// server's deployment with .NET Aspire, Cloudflare or Caddy in front of it, a standalone api, and the options' secrets.
/// </summary>
public static class CiCdFacts
{
    public const string AppEnvironmentFile = "src/Shared/Infrastructure/Services/AppEnvironment.cs";
    public const string BuildPropsFile = "src/Directory.Build.props";
    public const string CiFile = ".github/workflows/ci.yml";
    public const string CdTestFile = ".github/workflows/cd-test.yml";
    public const string CdProductionFile = ".github/workflows/cd-production.yml";
    public const string CdTemplateFile = ".github/workflows/cd-template.yml";
    public const string DeploymentMigrationsFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Data/DeploymentMigrations.cs";
    public const string BitJsonFile = "bit.json";
    public const string DeploySkillFile = ".github/agents/deploy.agent.md";
    public const string TemplateDiffSkillFile = ".github/agents/template-diff.agent.md";
    public const string Terminal = "Terminal, in the repository";

    // The api's settings: in Server.Web's file when it serves the api too, in Server.Api's when the api runs on its own.
    //#if (api == "Integrated")
    public const string ApiPrefix = "SERVERWEB";
    public const string ApiSettingsFile = "src/Server/Boilerplate.Server.Web/appsettings.json";
    public const string ApiApp = "The app";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string ApiPrefix = "SERVERAPI";
    public const string ApiSettingsFile = "src/Server/Boilerplate.Server.Api/appsettings.json";
    public const string ApiApp = "The api";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public const string WebSettingsFile = "src/Server/Boilerplate.Server.Web/appsettings.json";
    public const string LandingPageSettingsFile = "src/LandingPage/Boilerplate.LandingPage.Server/appsettings.json";

    /// <summary>The jobs a deployment runs, from the tag that starts it to what it builds and deploys.</summary>
    public static readonly CiCdTier[] Pipeline =
    [
        new("A tag starts it",
        [
            new("check_test_tag", "cd-test.yml", "a test- tag named after its commit, for Test"),
            new("check_version_tag", "cd-production.yml", "the tag v<Version> of a commit on main, for Production")
        ]),
        new("cd-template.yml, given ENV_NAME",
        [
            new("check_environment", "GitHub-hosted", "refuses an environment named Development")
        ]),
        new("Side by side",
        [
            new("ci", "ci.yml", "formatting, the build, the api, the tests"),
            //#if (aspire == true)
            new("build_server", "GitHub-hosted", "the server's images to GitHub Container Registry, and its Compose files")
            //#endif
        ]),
        new("Once CI passes",
        [
            //#if (aspire == true)
            new("deploy_server", "your server's own runner", "pulls the images, migrates, swaps the containers"),
            //#endif
            new("build_blazor_hybrid_windows", "Windows runner", "an installer that updates itself", IsOff: true),
            new("build_blazor_hybrid_linux", "Linux runner", "an AppImage that updates itself", IsOff: true),
            new("build_blazor_hybrid_android", "Linux runner", "an .aab for Google Play", IsOff: true),
            new("build_blazor_hybrid_iOS", "macOS runner", "an .ipa for the App Store", IsOff: true)
        ])
    ];

    /// <summary>The two ways a change reaches an environment.</summary>
    public static readonly CiCdLane[] Lanes =
    [
        new("Try it on Test", BitIconName.TestBeaker,
        [
            new("A branch off main", "a feature or a hotfix"),
            new("Tag its commit", "test-1a2b3c4"),
            new("cd-test.yml", "CI, then the deployment"),
            new("Test runs it", "its About page shows the commit")
        ]),
        new("Ship it to Production", BitIconName.Rocket,
        [
            new("A pull request", "raises <Version>, runs bit api release"),
            new("Merged into main", "deploys nothing"),
            new("Tag main's commit", "v1.2.3"),
            new("cd-production.yml", "CI, then the deployment"),
            new("Production runs it")
        ])
    ];

    //#if (aspire == true)
    /// <summary>A new required column, added in one release and in two, while the old version still serves.</summary>
    public static readonly CiCdLane[] RequiredLanes =
    [
        new("In one release", BitIconName.Warning,
        [
            new("The migration adds Sku, required", "EF gives the rows already there \"\""),
            new("The old version still serves", "the rows it saves leave Sku out: \"\" too"),
            new("The new version starts", "and finds products with an empty Sku")
        ], IsWarning: true),
        new("In two releases", BitIconName.CheckMark,
        [
            new("Release 1 adds Sku, optional", "and fills it for the rows already there"),
            new("Old and new serve together", "the old one leaves it empty, the new one fills it"),
            new("Release 2 fills what's left", "then makes it required")
        ])
    ];

    /// <summary>The server's deployment, step by step, with the version users reach meanwhile.</summary>
    public static readonly CiCdDeployStep[] DeploySteps =
    [
        new(BitIconName.Package, "Build and push the images", "build_server, on a GitHub-hosted runner, tags them with the environment and the commit", CiCdServing.Old),
        new(BitIconName.Settings, "Write the Compose project", "its .env, each app's settings file and the AppCertificate, from the environment's secrets", CiCdServing.Old),
        new(BitIconName.Broom, "Remove old images", "older than 72 hours; the running ones stay", CiCdServing.Old),
        new(BitIconName.CloudDownload, "Pull the images", "up to three tries", CiCdServing.Old),
        new(BitIconName.Database, "Migrate the database", "a one-shot migrations container checks the settings first, while the old version still serves", CiCdServing.Old),
        new(BitIconName.Play, "Start everything but the apps", "the database and the other services the Compose project has", CiCdServing.Old),
        new(BitIconName.Sync, "Replace the apps", "each new container starts beside the old one; once every new one is healthy, they take over together and the old ones stop", CiCdServing.OldThenNew),
        new(BitIconName.Undo, "Undo what this version lacks", "on Test, deploying an older commit: the Down of the migrations it doesn't have, with the image that was running", CiCdServing.New),
        //#if (cloudflare == true)
        new(BitIconName.Cloud, "Purge Cloudflare's cache", "so users get the new version at once", CiCdServing.New),
        //#endif
        new(BitIconName.Globe, "Check the public addresses", "once the swap is done, each address's /alive must answer within five minutes; /health is reported", CiCdServing.New)
    ];

    /// <summary>Settings set one each, as the guide's examples have them.</summary>
    public static readonly CiCdSetting[] Settings =
    [
        new(ApiApp, ApiSettingsFile, "Sms:Providers:Twilio:AuthToken", $"{ApiPrefix}__SMS__PROVIDERS__TWILIO__AUTHTOKEN", true),
        new(ApiApp, ApiSettingsFile, "Authentication:Google:ClientSecret", $"{ApiPrefix}__AUTHENTICATION__GOOGLE__CLIENTSECRET", true),
        new(ApiApp, ApiSettingsFile, "AI:OpenAI:ChatApiKey", $"{ApiPrefix}__AI__OPENAI__CHATAPIKEY", true),
        new(ApiApp, ApiSettingsFile, "AI:OpenAI:ChatModel", $"{ApiPrefix}__AI__OPENAI__CHATMODEL", false, "gpt-6-luna"),
        new("The web app", WebSettingsFile, "WebAppRender:PrerenderEnabled", "SERVERWEB__WEBAPPRENDER__PRERENDERENABLED", false, "true"),
        new(ApiApp, ApiSettingsFile, "TrustedOrigins:1", $"{ApiPrefix}__TRUSTEDORIGINS__1", false, "https://www.example.com"),
        new("The landing page", LandingPageSettingsFile, "AI:OpenAI:ChatApiKey", "LANDINGPAGE__AI__OPENAI__CHATAPIKEY", true)
    ];
    //#endif

    public static readonly GuideExcerpt EnvironmentBuild = new(BuildPropsFile, """
        <Environment Condition="'$(Environment)' == '' AND '$(Configuration)' == 'Release'">Production</Environment>
        <Environment Condition="'$(Environment)' == '' AND  $(Configuration.Contains('Debug'))">Development</Environment>
        <DevelopmentAppSettings Condition="'$(Environment)' != 'Development'">appsettings.Development.json</DevelopmentAppSettings>
        <!-- ... -->
        <DefineConstants>$(DefineConstants);$(Environment);$(Configuration)</DefineConstants>
        """, [1, 2, 5]);

    public static readonly GuideExcerpt EnvironmentApi = new(AppEnvironmentFile, """
        public static bool IsDevelopment()
        {
            return Is(Development);
        }

        // IsTest(), IsStaging() and IsProduction() alike, and Is(name) for any other

        public static void Set(string name)
        {
            Current = name;
        }
        """, [1, 8]);

    public static readonly GuideExcerpt Queue = new(CdTestFile, """
        on:
          push:
            tags: [ "test-*" ]
          workflow_dispatch:

        concurrency:
          group: cd-${{ github.workflow }}
          cancel-in-progress: false
        """, [3, 6, 7, 8]);

    public const string TestTagCommand = "git tag test-$(git rev-parse --short HEAD) && git push origin test-$(git rev-parse --short HEAD)";

    public static readonly GuideExcerpt TestTag = new(Terminal, TestTagCommand, []);

    public static readonly GuideExcerpt TestTagCheck = new(CdTestFile, """
        id="${REF_NAME#test-}"
        if [ "$REF_TYPE" != tag ] || [ "$id" = "$REF_NAME" ] || [ "${#id}" -lt 7 ] || [[ "$GITHUB_SHA" != "$id"* ]]; then
          echo "::error::Test deploys a tag named after its commit, test-${GITHUB_SHA::7} for this one, and this run is on $REF_TYPE $REF_NAME."
          exit 1
        fi
        """, [2]);

    public static readonly GuideExcerpt TestBack = new(Terminal, "gh workflow run cd-test.yml --ref test-1a2b3c4", []);

    public static readonly GuideExcerpt Version = new(BuildPropsFile, """
        <Version>0.0.1</Version>
        """, []);

    public static readonly GuideExcerpt VersionTag = new(Terminal, "git tag v1.2.3 && git push origin v1.2.3", []);

    public static readonly GuideExcerpt VersionTagCheck = new(CdProductionFile, """
        version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/Directory.Build.props | head -n 1)"
        if [ "$REF_TYPE" != tag ] || [ "$REF_NAME" != "v$version" ]; then
          echo "::error::Production deploys the tag v$version, the version in src/Directory.Build.props, and this run is on $REF_TYPE $REF_NAME."
          exit 1
        fi
        sha="$(git rev-parse HEAD)"
        if ! git merge-base --is-ancestor "$sha" origin/main; then
          echo "::error::$REF_NAME points to $sha, which isn't on main. Tag a commit of main."
          exit 1
        fi
        if [ ! -f "openapi/$version.json" ]; then
          echo "::error::openapi/$version.json isn't in the repository. Run bit api release, commit the file it writes, and tag that commit of main."
          exit 1
        fi
        """, [2, 7, 11]);

    public static readonly GuideExcerpt RollBack = new(Terminal, "gh workflow run cd-production.yml --ref v1.2.2", []);

    public static readonly GuideExcerpt OnePart = new(Terminal, "gh workflow run cd-production.yml --ref main -f version=v1.2.3 -f parts=<part>", []);

    public static readonly GuideExcerpt CiSteps = new(CiFile, """
        - name: Verify formatting
          run: dotnet format whitespace --folder . --verify-no-changes

        - name: Set up and build with bit setup
          # ...
          with:
            arguments: --platforms android -p:EnforceCodeStyleInBuild=true

        - name: Check that the api still works for the app versions it supports
          run: bit api check

        - name: Test
          run: cd src/Tests && dotnet test
        """, [2, 7, 10, 13]);

    public static readonly GuideExcerpt Check = new(Terminal, """
        bit check                                   # the code style, the formatting, bit api check and the tests that cover the change
        bit check --fix                             # fixes the code style and formats the code instead of only checking them
        bit check --filter "TestCategory=UITest"    # other tests than the ones that cover the change
        """, []);

    public static readonly GuideExcerpt CiAlone = new(Terminal, "gh workflow run ci.yml --ref <branch>", []);

    public static readonly GuideExcerpt AppJobOff = new(CdTemplateFile, """
        build_blazor_hybrid_android:
          name: build blazor hybrid (android)
          # Off until the app ships on this platform: every run spends Actions minutes. Turn it on by changing the false to the
          # environments that build it, such as `inputs.ENV_NAME == 'Production'`, set the secrets its steps read, and put its
          # line back under `parts` in cd-production.yml.
          if: false && (inputs.PARTS == 'everything' || inputs.PARTS == 'android')
          needs: ci
        """, [6, 7]);

    public static readonly GuideExcerpt AppSettingsStep = new(CdTemplateFile, """
        - name: Update core appsettings.json
          # ...
          with:
            files: 'src/**/appsettings*json'
          env:
            StatusPageSummaryUrl: ${{ vars.STATUS_PAGE_SUMMARY_URL }}
            ServerAddress: '/' # SERVER_API_ADDRESS, where the api has an address of its own
            Belemetry.OtlpEndpoint: ${{ vars.SERVER_ADDRESS }}
        """, [4, 6, 7, 8]);

    public static readonly GuideExcerpt PipelineCommand = new(Terminal, """
        bit pipeline            # creates the environments, makes what it can, asks for the rest
        bit pipeline --check    # only lists what's missing
        """, []);

    //#if (aspire == true)
    public static readonly GuideExcerpt Swap = new(CdTemplateFile, """
        # No downtime: each new container is made next to the running one and starts under no name ...
        docker compose up --no-start --no-deps --no-recreate --scale "$service=$(( ${#running[@]} + 1 ))" "$service"
        # ... once every new container is healthy, each takes its service's name, and the old ones stop:
        docker network connect --alias "$(service_of "$container")" "$(network entrance)" "$container"
        docker stop --time 30 "${old[@]}" > /dev/null
        """, [2, 4, 5]);

    public static readonly GuideExcerpt Migrations = new(DeploymentMigrationsFile, """
        var applied = (await dbContext.Database.GetAppliedMigrationsAsync()).ToArray();
        var ofThisImage = dbContext.Database.GetMigrations().ToArray();
        var unknown = applied.Except(ofThisImage).ToArray();

        // Where the deploy job takes the database back to when this deployment fails before its apps start.
        var undoTo = applied.LastOrDefault();
        Console.WriteLine($"LastAppliedMigration={undoTo}");

        // An older commit, or another branch on Test, is being deployed: ...
        if (unknown.Any())
        {
            undoTo = applied.Intersect(ofThisImage).LastOrDefault();
            Console.WriteLine($"LastSharedMigration={undoTo}");
            // ...
        }
        """, [6, 12]);

    public static readonly GuideExcerpt SettingName = new(CdTemplateFile, """
        prefix="${name%%__*}"
        file=""
        if [[ -n "$prefix" && -n "${name#*__}" ]]; then
          file="${settings_file[${prefix^^}]:-}"
        fi
        if [[ -z "$file" ]]; then
          echo "::error::The $kind $name isn't <SERVICE>__<Section>__<Key> with a SERVICE of this deployment: ${!settings_file[*]}."
          exit 1
        fi
        setting "$file" "${name#*__}" "$(printf '%s' "$value" | base64 -d)" "the $kind $name"
        """, [1, 4, 10]);

    public static readonly GuideExcerpt ServerSettingOnly = new(Terminal, """
        gh secret set SMTP_CONNECTION_STRING --env Production                     # asks for the value
        gh run list --workflow cd-production.yml --status success --limit 1       # the run Production came from, and its id
        gh run view <run id> --json jobs --jq '.jobs[] | {name, databaseId}'    # its jobs' ids
        gh run rerun <run id> --job <the deploy server job's databaseId>
        """, [4]);

    public static readonly GuideExcerpt SetOne = new(Terminal, """
        gh secret set LANDINGPAGE__AI__OPENAI__CHATAPIKEY --env Production   # asks for the value
        gh variable set SERVERWEB__WEBAPPRENDER__PRERENDERENABLED --env Production --body true
        """, []);
    //#endif

    /// <summary>Every variable and secret the workflows read, in the conditions of the options that need it.</summary>
    public static readonly string[][] SettingRows =
    [
        //#if (api == "Integrated")
        ["`SERVER_ADDRESS`", "variable", "The web app's public address. The Android, iOS, Windows and macOS apps are built with it as `ServerAddress`, every app posts its telemetry there, and the deployment adds it to the app's `TrustedOrigins`"],
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["`SERVER_ADDRESS`", "variable", "The web app's public address. Every app posts its telemetry there, and the deployment adds it to the `TrustedOrigins`"],
        ["`SERVER_API_ADDRESS`", "variable", "The api's public address. Every app is built with it as `ServerAddress`, and the deployment stops if it is missing"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        ["`APP_TITLE`, `APP_ID`", "variable", "The app's name and id, each environment's own, so the Test and Production apps install side by side"],
        ["`STATUS_PAGE_SUMMARY_URL`", "variable, optional", "The `summary.json` of the app's status page, such as bit Fabric's. Every app is built with it as `StatusPageSummaryUrl` and tells its users when the page reports a problem (the Logging, OpenTelemetry and health checks board, `/boards/logging-telemetry-health`); without it the apps ask no status page"],
        ["`OPENAI_APIKEY`", "secret, optional", "The key `bit translate` fills missing translations with, at the endpoint `OPENAI_ENDPOINT` names; without it a missing translation fails the deploy"],
        //#if (aspire == true)
        ["`SMTP_CONNECTION_STRING`", "secret", "The SMTP server the app and the landing page send email through"],
        ["`APP_CERTIFICATE`", "secret", "The environment's own `AppCertificate`, its `.crt` and `.key` in one PEM, never the development one"],
        ["`APP_CERTIFICATE_RETIRED`", "secret, optional", "The certificate it replaced, while tokens it signed are still alive (`src/Server/Boilerplate.Server.Api/AppCertificate.md`)"],
        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["`SERVERAPI__<Section>__<Key>`, `SERVERWEB__<Section>__<Key>`, `LANDINGPAGE__<Section>__<Key>`", "secret or variable, optional", "Any other setting of the api, the web app or the landing page, one each (the next stop)"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#else
        ["`SERVERWEB__<Section>__<Key>`, `LANDINGPAGE__<Section>__<Key>`", "secret or variable, optional", "Any other setting of the app or the landing page, one each (the next stop)"],
        //#endif
        ["`LANDING_PAGE_ADDRESS`", "variable", "The landing page's public address, which the deployment checks answers and adds to its `TrustedOrigins`"],
        //#if (database == "SqlServer" || database == "PostgreSQL" || database == "MySql")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["`DATABASE_PASSWORD`", "secret", "The database server's password"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#elif (database == "Other")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["`DATABASE_CONNECTION_STRING`", "secret", "The connection string the app reads as `otherdb`"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        //#if (filesStorage == "S3")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["`S3_CONNECTION_STRING`", "secret", "The S3-compatible storage, such as Cloudflare R2"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#elif (filesStorage == "AzureBlobStorage")
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["`AZURE_BLOB_STORAGE_CONNECTION_STRING`", "secret", "The Azure Storage account the files go to"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        //#if (redis == true)
        ["`REDIS_CACHE_PASSWORD`, `REDIS_PERSISTENT_PASSWORD`", "secret", "The passwords of the two Redis containers, letters and digits only (`specs/workarounds.md`)"],
        //#endif
        //#if (cloudflare == true)
        ["`CLOUDFLARE_TUNNEL_TOKEN`", "secret", "The connector token of the environment's Cloudflare Tunnel"],
        ["`CLOUDFLARE_ZONE`, `CLOUDFLARE_TOKEN`", "secret", "The zone, and an API token that may purge its cache. The deployment purges it with them, and gives them to the api, which purges by cache tag"],
        //#endif
        //#if (notification == true)
        ["`PUBLIC_VAPIDKEY`, `PRIVATE_VAPIDKEY`", "secret", "The environment's web push key pair"],
        ["`VAPID_SUBJECT`", "secret", "The contact the push services see, such as `mailto:you@example.com`"],
        ["`SERVERAPI__ADSPUSHFIREBASE__*`, `SERVERAPI__ADSPUSHAPNS__*`", "secret, optional", "The server's credentials for Android and iOS push, which `bit pipeline` stores from a Firebase service account and an APNs key (the Messaging board, `/boards/messaging`)"],
        //#endif
        ["`SERVERAPI__AUTHENTICATION__APPLE__*`", "secret, optional", "Sign in with Apple's Services ID, key id, team id and key, which `bit pipeline` stores from the key's `.p8` (the Identity board, `/boards/identity`)"],
        //#endif
        //#if (notification == true)
        ["`GOOGLE_SERVICES_JSON_FILE_BASE64`", "secret, optional", "The Android app's `google-services.json` in base64. Without it the Android app gets no push notifications (the Messaging board, `/boards/messaging`)"],
        //#endif
        //#if (appInsights == true)
        ["`APPLICATION_INSIGHTS_CONNECTION_STRING`", "secret", "The Application Insights resource's connection string. Every app is built with it as `ApplicationInsights:ConnectionString`, the server and the clients alike. Environments can share a resource: each shows as a cloud role of its own, such as `[Production]/serverapi` and `[Test]/serverapi`"],
        //#endif
        ["`ANDROID_RELEASE_*`, `APPSTORE_*`, `IOS_CODE_SIGN_PROVISION`", "secret, variable", "Signing the Android and iOS apps"],
        ["`CODE_SIGNING_*`, `WINDOWS_UPDATE_FILES_URL`", "secret, variable", "Signing the Windows app, and where it looks for updates"],
        ["`LINUX_UPDATE_FILES_URL`", "variable", "Where the Linux app looks for updates"]
    ];

    public static readonly BoardSource[] Sources =
    [
        new(AppEnvironmentFile),
        new(BuildPropsFile),
        new(CiFile),
        new(CdTestFile),
        new(CdProductionFile),
        new(CdTemplateFile),
        //#if (aspire == true)
        new(DeploymentMigrationsFile),
        //#endif
        new(BitJsonFile),
        new(DeploySkillFile),
        //#if (aspire != true)
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        new(TemplateDiffSkillFile),
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        new("bit check, bit pipeline and bit keys (bit --help)"),
        //#if (aspire == true)
        new("Re-running workflows and jobs", "https://docs.github.com/en/actions/how-tos/manage-workflow-runs/re-run-workflows-and-jobs", "2026-12-13"),
        //#endif
    ];
}
