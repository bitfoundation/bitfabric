using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;
using Bit.Cli.Keys;
using Bit.Cli.Projects;
using Spectre.Console;

namespace Bit.Cli.Pipelines;

public sealed record PipelineOptions(IReadOnlyList<string> Environments, bool Check, bool Yes, bool RotateCertificate)
{
    // What only Google and Apple give, for push notifications and Sign in with Apple. Each one is stored even where it's set.
    public string? FirebaseServiceAccount { get; init; }

    public string? GoogleServicesJson { get; init; }

    public string? ApnsKey { get; init; }

    public string? SignInWithAppleKey { get; init; }

    public string? AppleServicesId { get; init; }

    public string? AppleTeamId { get; init; }

    public string? Project { get; init; }

    public ProjectParts Parts { get; init; } = ProjectParts.None;
}

public sealed partial class PipelineSetup(CliServices cli, PipelineOptions options, HttpMessageHandler? appleHttp = null)
{
    public const string PublicVapidKey = "PUBLIC_VAPIDKEY";
    public const string PrivateVapidKey = "PRIVATE_VAPIDKEY";
    public const string VapidSubject = "VAPID_SUBJECT";
    public const string AppCertificate = "APP_CERTIFICATE";
    public const string RetiredAppCertificate = "APP_CERTIFICATE_RETIRED";
    public const string AndroidKeystoreFile = "ANDROID_RELEASE_KEYSTORE_FILE_BASE64";
    public const string AndroidKeystorePassword = "ANDROID_RELEASE_KEYSTORE_PASSWORD";
    public const string AndroidSigningPassword = "ANDROID_RELEASE_SIGNING_PASSWORD";
    public const string AppleIssuerId = "APPSTORE_API_KEY_ISSUER_ID";
    public const string AppleKeyId = "APPSTORE_API_KEY_ID";
    public const string ApplePrivateKey = "APPSTORE_API_KEY_PRIVATE_KEY";
    public const string AppleCertificateFile = "APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_BASE64";
    public const string AppleCertificatePassword = "APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_PASSWORD";

    /// <summary>
    /// The passwords of the containers the server's Docker Compose project runs, which only the deployment itself uses.
    /// </summary>
    private static readonly string[] containerPasswords = ["DATABASE_PASSWORD", "REDIS_CACHE_PASSWORD", "REDIS_PERSISTENT_PASSWORD"];

    private static readonly string[] createdByBit = [PublicVapidKey, PrivateVapidKey, AppCertificate, AndroidKeystoreFile, AndroidKeystorePassword, AndroidSigningPassword, AppleCertificateFile, AppleCertificatePassword, .. containerPasswords];

    private static readonly string[] apple = [AppleIssuerId, AppleKeyId, ApplePrivateKey, AppleCertificateFile, AppleCertificatePassword];

    /// <summary>The services a deployment does without. bit asks for them along with the others.</summary>
    private static readonly string[] mayStayUnset = ["CLOUDFLARE_TOKEN", "CLOUDFLARE_ZONE", "APPLICATION_INSIGHTS_CONNECTION_STRING", AppId];

    /// <summary>
    /// The retired certificate, and the settings of a service: the CD of a project made from an older template reads
    /// <c>&lt;SERVICE&gt;_SETTINGS</c> for each service the Compose project has, whatever it is called, and an empty one is fine.
    /// A newer one reads a secret per setting through <c>toJSON(secrets)</c>, of which bit lists only the optional ones of push
    /// notifications and Sign in with Apple (See PushAndSignInSecrets.cs).
    /// </summary>
    private static bool IsOptional(string name) => name is RetiredAppCertificate || mayStayUnset.Contains(name) || name.EndsWith("_SETTINGS", StringComparison.OrdinalIgnoreCase) || pushAndSignIn.ContainsKey(name);

    private static readonly Dictionary<string, string> hints = new(StringComparer.Ordinal)
    {
        ["SERVER_ADDRESS"] = "the web app's public address, such as https://shop.contoso.com",
        ["LANDING_PAGE_ADDRESS"] = "the landing page's public address, such as https://contoso.com",
        ["SERVER_API_ADDRESS"] = "the api's public address, such as https://api.contoso.com",
        [AppId] = "the id of this environment's native apps, such as com.contoso.shop",
        [VapidSubject] = "a mailto: address or https URL the browsers' push services can reach you at",
        ["DATABASE_CONNECTION_STRING"] = "the connection string of this environment's database, with the rights to change its schema",
        ["SMTP_CONNECTION_STRING"] = "the SMTP server the app sends email through, as Endpoint=smtp://host:587;UserName=...;Password=...",
        ["S3_CONNECTION_STRING"] = "the S3-compatible storage the files go to, such as Cloudflare R2; appsettings.json has samples",
        ["AZURE_BLOB_STORAGE_CONNECTION_STRING"] = "the connection string of the Azure Storage account the files go to",
        ["CLOUDFLARE_TUNNEL_TOKEN"] = "the connector token of this environment's Cloudflare Tunnel, on its page at https://dash.cloudflare.com",
        ["OPENAI_APIKEY"] = "an OpenAI compatible API key for bit translate; without it a missing translation fails the deploy",
        ["CLOUDFLARE_ZONE"] = "the zone id on your domain's overview page at https://dash.cloudflare.com",
        ["CLOUDFLARE_TOKEN"] = "a Cloudflare API token that can purge the zone's cache, made at https://dash.cloudflare.com/profile/api-tokens",
        ["APPLICATION_INSIGHTS_CONNECTION_STRING"] = "the connection string on your Application Insights resource's Overview page at https://portal.azure.com",
        [AndroidKeystorePassword] = "the password of the key inside the Android keystore",
        [AndroidSigningPassword] = "the password of the Android keystore",
        [AppleIssuerId] = $"the issuer id under Users and Access > Integrations at {AppleSigning.ConnectPage}",
        [AppleKeyId] = "the id of an App Store Connect team API key with the Admin role",
        [ApplePrivateKey] = "the text of that API key's .p8 file",
        ["CODE_SIGNING_CLIENT_ID"] = "the client id of the Microsoft Entra app that signs the Windows app with Azure Artifact Signing",
        ["CODE_SIGNING_TENANT_ID"] = "that app's tenant id",
        ["CODE_SIGNING_SUBSCRIPTION_ID"] = "the id of the Azure subscription with the Artifact Signing account"
    };

    private const string AppId = "APP_ID";

    /// <summary>The variables bit asks for, APP_ID and the addresses the deployment stops without.</summary>
    private static readonly string[] variables = ["SERVER_ADDRESS", "LANDING_PAGE_ADDRESS", "SERVER_API_ADDRESS", AppId];

    private IProcessRunner Runner => cli.Runner;

    private string root = "";
    private string repository = "";
    private IReadOnlyList<string> workflowTexts = [];
    private AndroidKeystore? keystore;
    private AppleApiKey? appleKey;
    private bool appleSkipped;
    private readonly Dictionary<(string BundleId, string Profile), AppleSigningResult> appleSignings = [];
    private readonly List<string> appleCertificates = [];
    /// <summary>The names GitHub has in each environment, and in the repository under "", with the time each was stored.</summary>
    private readonly Dictionary<string, Dictionary<string, DateTimeOffset?>> stored = new(StringComparer.Ordinal);
    private readonly List<string> changedFiles = [];
    private readonly HashSet<string> saidMissing = new(StringComparer.Ordinal);
    private readonly List<string> skipped = [];
    private ProjectContext? project;
    private bool failed;

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var top = await Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["rev-parse", "--show-toplevel"], WorkingDirectory = options.Project ?? cli.Environment.CurrentDirectory, Timeout = TimeSpan.FromSeconds(30) }, cancellationToken);

        if (top.Succeeded is false)
            return cli.UsageError("not-a-repository", options.Project is null ? "Run bit pipeline inside your project's git repository." : $"{options.Project} isn't inside a git repository, and bit pipeline fills the secrets of the project's repository.");

        root = Path.GetFullPath(top.Output.Trim());
        project = await FindProjectAsync(cancellationToken);

        if (Directory.Exists(Path.Combine(root, ".github", "workflows")) is false)
            return cli.UsageError("no-github-workflows", "This repository has no GitHub Actions workflows. bit pipeline fills the secrets of GitHub Actions; for another pipeline, create the keys with bit keys.");

        if (await SignInAsync(cancellationToken) is false)
            return CliApp.ExitFailed;

        var view = await Gh(["repo", "view", "--json", "nameWithOwner", "--jq", ".nameWithOwner"], cancellationToken);
        repository = view.Output.Trim();

        if (view.Succeeded is false || repository.Length == 0 || repository.Contains(' ', StringComparison.Ordinal))
        {
            cli.Console.Fail($"The GitHub CLI found no repository here: {LastLine(view)}. It has to be on GitHub, with git's remote pointing at it, and the account gh auth status shows needs access to it.", view.Spec?.Attempt);
            return CliApp.ExitFailed;
        }

        var scan = await new GitHubWorkflows(root, FetchAsync).ScanAsync(cancellationToken);
        workflowTexts = scan.Texts;

        foreach (var note in scan.Notes)
        {
            cli.Console.Warn(note);
        }

        if (options.Environments.FirstOrDefault(e => scan.Environments.Contains(e, StringComparer.Ordinal) is false) is { } unknown)
            return cli.UsageError("no-such-environment", $"No workflow deploys to the environment {unknown}. The workflows deploy to {(scan.Environments.Count == 0 ? "no environment" : string.Join(", ", scan.Environments))}.");

        var settings = await ReadSettingsAsync(cancellationToken);
        var settingsOff = settings.Where(s => s.On is false).ToList();
        ShowSettings(settings);
        WarnIfPublicWithSelfHostedRunner();

        if (options.Check is false && settingsOff.Count > 0)
        {
            if (options.Yes is false && cli.IsInteractive is false)
                return cli.UsageError("confirmation-needed", $"bit pipeline changes the settings of {repository}, and without a terminal it can't ask first. Pass --yes to go ahead.");

            if (options.Yes || cli.Prompter.Confirm($"Turn on the settings that are off in {repository}?", true))
            {
                await ApplySettingsAsync(settingsOff, cancellationToken);
            }
        }

        var wanted = scan.Secrets.Concat(scan.Variables.Where(v => variables.Contains(v.Name))).Concat(ServerSettingsSecrets(scan)).Where(s => s.Environment is null || options.Environments.Count == 0 || options.Environments.Contains(s.Environment, StringComparer.Ordinal)).ToList();

        foreach (var name in pushAndSignIn.Where(p => p.Value(options) is not null).Select(p => p.Key).Concat(options.RotateCertificate ? [AppCertificate] : []).Where(name => wanted.All(s => s.Name != name)))
        {
            cli.Console.Step(StepStatus.Failed, $"Didn't store {name}");
            cli.Console.StepHint("No job of the workflows that is on reads it, or Server.Api's appsettings.json has no settings for it.");
            failed = true;
        }

        if (wanted.Count == 0)
        {
            cli.Console.Out.MarkupLine("The workflows use no secrets.");
            return options.Check && (settingsOff.Count > 0 || settingsUnread) ? CliApp.ExitCheckFailed : failed ? CliApp.ExitFailed : CliApp.ExitOk;
        }

        if (await ListAsync(null, cancellationToken) is not { } listed)
            return CliApp.ExitFailed;

        stored[""] = listed;

        // Those of the organization, where it has one that shares them.
        if (await Gh(["api", $"repos/{repository}/actions/organization-secrets", "--paginate", "--jq", ".secrets[].name"], cancellationToken) is { Succeeded: true } shared)
        {
            foreach (var name in shared.OutputLines)
            {
                listed.TryAdd(name.Trim(), null);
            }
        }

        var newEnvironments = new List<string>();

        foreach (var environment in wanted.Select(s => s.Environment).OfType<string>().Distinct(StringComparer.Ordinal))
        {
            var read = await Gh(["api", $"repos/{repository}/environments/{Uri.EscapeDataString(environment)}", "--silent"], cancellationToken);

            if (read.Succeeded)
            {
                if (await ListAsync(environment, cancellationToken) is not { } secrets)
                    return CliApp.ExitFailed;

                stored[environment] = secrets;
            }
            else if (read.Output.Contains("HTTP 404", StringComparison.Ordinal))
            {
                stored[environment] = [];
                newEnvironments.Add(environment);
            }
            else
            {
                cli.Console.Fail($"Couldn't read the {environment} environment: {LastLine(read)}", read.Spec?.Attempt);
                return CliApp.ExitFailed;
            }
        }

        bool Has(string? environment, string name) => stored[""].ContainsKey(name) || stored[environment ?? ""].ContainsKey(name);
        bool IsSet(WorkflowSecret secret) => SameSetting(secret.Name).Any(name => Has(secret.Environment, name));

        var missing = wanted.Where(s => IsSet(s) is false).ToList();
        Show(wanted, IsSet);

        if (options.Check)
            return missing.Any(s => IsOptional(s.Name) is false) || settingsOff.Count > 0 || settingsUnread ? CliApp.ExitCheckFailed : CliApp.ExitOk;

        var rotating = options.RotateCertificate ? wanted.Where(s => s.Name is AppCertificate && IsSet(s)).ToList() : [];
        var filling = wanted.Where(s => pushAndSignIn.TryGetValue(s.Name, out var given) && (given(options) is not null || (CanAsk && IsSet(s) is false))).ToList();

        if (missing.All(s => IsOptional(s.Name)) && rotating.Count == 0 && filling.Count == 0)
        {
            cli.Console.Out.MarkupLine($"Every secret the workflows use is set in {Markup.Escape(repository)}.");
            return failed ? CliApp.ExitFailed : CliApp.ExitOk;
        }

        if (options.Yes is false && cli.IsInteractive is false)
            return cli.UsageError("confirmation-needed", $"bit pipeline changes the secrets of {repository}, and without a terminal it can't ask first. Pass --yes to go ahead.");

        var replaced = rotating.Concat(filling.Where(IsSet)).Select(s => s.Name).Distinct(StringComparer.Ordinal).ToList();

        if (options.Yes is false && cli.Prompter.Confirm($"Store the missing secrets in {repository}{(replaced.Count > 0 ? $", and replace {string.Join(", ", replaced)}" : "")}?", true) is false)
            return failed ? CliApp.ExitFailed : CliApp.ExitOk;

        foreach (var environment in newEnvironments)
        {
            var created = await Gh(["api", "-X", "PUT", $"repos/{repository}/environments/{Uri.EscapeDataString(environment)}", "--silent"], cancellationToken);

            if (created.Succeeded is false)
            {
                Fail($"Couldn't create the {environment} environment", created);
                return CliApp.ExitFailed;
            }

            cli.Console.Step(StepStatus.Succeeded, $"Created the {environment} environment");
        }

        foreach (var scope in wanted.GroupBy(s => s.Environment))
        {
            var used = scope.Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var absent = scope.Where(s => IsSet(s) is false).Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (rotating.Any(s => s.Environment == scope.Key))
            {
                await RotateAsync(scope.Key, used, cancellationToken);
            }

            if (absent.Count > 0)
            {
                await FillAsync(scope.Key, used, absent, cancellationToken);
            }
        }

        await FillPushAndSignInAsync(filling, Has, cancellationToken);

        if (keystore is not null)
        {
            cli.Console.Out.MarkupLine($"[grey]The Android signing key is kept in[/] {Markup.Escape(KeystorePath(keystore.Alias))}[grey], with its password in the .password.txt next to it. Save both somewhere safe, like a password manager: GitHub gives neither back. {AndroidKeystore.ForGooglePlay}[/]");
        }

        foreach (var certificate in appleCertificates)
        {
            cli.Console.Out.MarkupLine($"[grey]{Markup.Escape(certificate)}[/]");
        }

        if (skipped.Count > 0)
        {
            cli.Console.Warn($"Still missing: {string.Join(", ", skipped)}. Run bit pipeline again once you have them.");
        }

        if (changedFiles.Count > 0)
        {
            cli.Console.Out.MarkupLine($"[grey]Changed in the repository, to commit:[/] {Markup.Escape(string.Join(", ", changedFiles.Distinct(StringComparer.Ordinal).Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))))}");
        }

        return failed ? CliApp.ExitFailed : CliApp.ExitOk;
    }

    private async Task FillAsync(string? environment, HashSet<string> used, HashSet<string> absent, CancellationToken cancellationToken)
    {
        // First, since the keys below are made for APP_ID.
        foreach (var name in variables.Where(absent.Remove))
        {
            var suggested = name is AppId && project is not null ? await project.ReadAppIdAsync(cli.Runner, cancellationToken) : null;
            var value = CanAsk ? cli.Prompter.Text($"{name} for {Scope(environment)}: {hints[name]} (empty skips it)", suggested ?? "").Trim() : "";

            if (value.Length > 0)
            {
                await SetVariableAsync(environment, name, value, cancellationToken);
            }
            else
            {
                Skip(name, environment);
            }
        }

        if (absent.Contains(PublicVapidKey) || absent.Contains(PrivateVapidKey))
        {
            var keys = VapidKeys.Create();

            foreach (var (name, value) in new[] { (PublicVapidKey, keys.PublicKey), (PrivateVapidKey, keys.PrivateKey) }.Where(k => used.Contains(k.Item1)))
            {
                await SetAsync(environment, name, value, absent.Contains(name) ? "created by bit" : "replaced, to match the new pair", cancellationToken);

                if (absent.Contains(name) is false)
                {
                    cli.Console.StepWarning("Browsers that subscribed to notifications with the old pair have to subscribe again");
                }
            }

            if (used.Contains(PrivateVapidKey) is false)
            {
                cli.Console.Out.MarkupLine($"    [grey]The workflows don't use {PrivateVapidKey}, so put this private key where the server reads AdsPushVapid:PrivateKey:[/] {keys.PrivateKey}");
            }
        }

        if (absent.Contains(AppCertificate))
        {
            var folder = BackupFolder(environment);
            var pair = AppCertificates.CreateProduction();

            if (AppCertificates.Read(folder, AppCertificates.ActiveName) is not null)
            {
                cli.Console.StepWarning($"bit had a copy of an earlier {AppCertificate} of {Scope(environment)}", $"It is {AppCertificates.Retire(folder, DateTimeOffset.UtcNow)}.crt and .key in {folder} now. Store it as {RetiredAppCertificate} if a server still uses it, or everyone signs in again.");
            }

            AppCertificates.Write(folder, AppCertificates.ActiveName, pair);

            if (await SetAsync(environment, AppCertificate, pair.Pem, "created by bit", cancellationToken))
            {
                SayWhereTheCertificateIs(folder);
            }
        }

        // Letters and digits only: DbGate gets the Redis ones inside a URL that nothing encodes, and StackExchange.Redis
        // can't take a comma.
        foreach (var name in containerPasswords.Where(absent.Contains))
        {
            await SetAsync(environment, name, KeyFolder.NewPassword(), "created by bit", cancellationToken);
        }

        if (absent.Contains(AndroidKeystoreFile) || ((absent.Contains(AndroidKeystorePassword) || absent.Contains(AndroidSigningPassword)) && KeptKeystore() is not null))
        {
            keystore ??= KeptKeystore() ?? CreateKeystore();

            // The app link files need the key and one password as soon as the server is deployed, and the app's job, off until
            // the app ships, the other one too.
            await SetAllAsync(environment, cancellationToken,
                (AndroidKeystorePassword, keystore.Password, "created by bit"),
                (AndroidSigningPassword, keystore.Password, "created by bit"),
                (AndroidKeystoreFile, Convert.ToBase64String(keystore.Content), "created by bit"));

            await AddFingerprintAsync(environment, keystore, cancellationToken);
            absent.Remove(AndroidKeystorePassword);
            absent.Remove(AndroidSigningPassword);
        }

        if (used.Contains(AppleCertificateFile) && used.Contains(AppleCertificatePassword) && (absent.Contains(AppleCertificateFile) || absent.Contains(AppleCertificatePassword)))
        {
            await AppleAsync(environment, used, absent, cancellationToken);
        }

        foreach (var name in absent.Order(StringComparer.Ordinal))
        {
            if ((createdByBit.Contains(name) && name is not AndroidKeystorePassword and not AndroidSigningPassword) || (IsOptional(name) && mayStayUnset.Contains(name) is false))
                continue;

            if (await AskAsync(environment, name, cancellationToken) is { Length: > 0 } value)
            {
                await SetAsync(environment, name, value, name is VapidSubject && CanAsk is false ? $"{value}, from git's settings" : null, cancellationToken);
            }
            else
            {
                Skip(name, environment);
            }
        }
    }

    private void SayWhereTheCertificateIs(string folder) => cli.Console.StepHint($"bit keeps a copy in {folder}, since GitHub doesn't give it back. It ends on {DateTimeOffset.UtcNow.AddDays(365):yyyy-MM-dd}: replace it before that with bit pipeline --rotate-certificate.");

    private void Skip(string name, string? environment)
    {
        cli.Console.Step(StepStatus.Skipped, $"Skipped {name}", Scope(environment));

        if (IsOptional(name) is false)
        {
            skipped.Add($"{name} of {Scope(environment)}");
        }
    }

    private async Task RotateAsync(string? environment, HashSet<string> used, CancellationToken cancellationToken)
    {
        var folder = BackupFolder(environment);
        var what = $"{Scope(environment)}'s {AppCertificate}";
        var storedOn = StoredOn(environment, AppCertificate);

        // An unfinished rotation, run again, finds the retired one newer than the certificate.
        if (StoredOn(environment, RetiredAppCertificate) is { } retiredOn && retiredOn <= storedOn && retiredOn > DateTimeOffset.UtcNow.AddDays(-90))
        {
            var early = $"It was replaced on {retiredOn:yyyy-MM-dd} already, and what the one before it signed stops working once {RetiredAppCertificate} is replaced.";

            if (CanAsk ? cli.Prompter.Confirm($"Replace {what} again? {early}", false) is false : true)
            {
                cli.Console.Step(StepStatus.Failed, $"Didn't replace {what}");
                cli.Console.StepHint($"{early} To replace it anyway, delete that secret first.");
                failed = true;
                return;
            }
        }

        var current = AppCertificates.Read(folder, AppCertificates.ActiveName);

        // A colleague's rotation on another computer leaves an outdated copy here.
        if (current is null || storedOn > File.GetLastWriteTimeUtc(Path.Combine(folder, $"{AppCertificates.ActiveName}.crt")).AddHours(1))
        {
            var why = $"bit has no copy of {what}{(current is null ? "" : ", which changed since the one it has")}";
            var path = CanAsk ? cli.Prompter.Text($"{why}. Its PEM file, so tokens it signed keep working (empty: everyone signs in again)", "").Trim('"') : null;
            current = File.Exists(path) ? AppCertificates.Parse(await File.ReadAllTextAsync(path, cancellationToken)) : null;

            if (current is null && path is not "")
            {
                cli.Console.Step(StepStatus.Failed, $"Didn't replace {what}");
                cli.Console.StepHint(path is null
                    ? $"{why}, and without one everyone would sign in again. Run this on the computer that created it, or at a terminal, where bit asks for its PEM file."
                    : $"{path} doesn't hold a certificate and its private key.");
                failed = true;
                return;
            }
        }

        var next = AppCertificates.CreateProduction();

        if (current is not null && used.Contains(RetiredAppCertificate))
        {
            if (await SetAsync(environment, RetiredAppCertificate, current.Pem, "the certificate it replaces", cancellationToken) is false)
                return;
        }
        else
        {
            cli.Console.StepWarning(current is null
                ? $"Tokens signed by {Scope(environment)}'s old app certificate stop working, so everyone signs in again"
                : $"The workflows don't use {RetiredAppCertificate}, so tokens signed by the old app certificate stop working and everyone signs in again");
        }

        // bit's copy stays the one in use until GitHub has the new one: the next rotation retires that copy.
        if (await SetAsync(environment, AppCertificate, next.Pem, "a new one", cancellationToken) is false)
            return;

        if (AppCertificates.Read(folder, AppCertificates.ActiveName) is not null)
        {
            AppCertificates.Retire(folder, DateTimeOffset.UtcNow);
        }

        AppCertificates.Write(folder, AppCertificates.ActiveName, next);
        SayWhereTheCertificateIs(folder);
        cli.Console.StepHint($"The next deployment uses it, and the server trusts the old one as long as {RetiredAppCertificate} is there. If the old one leaked, delete that secret before you deploy: everyone then signs in again.");
    }

    private async Task AppleAsync(string? environment, HashSet<string> used, HashSet<string> absent, CancellationToken cancellationToken)
    {
        appleKey ??= appleSkipped ? null : await AskAppleKeyAsync(cancellationToken);
        absent.ExceptWith(apple);

        if (appleKey is null)
        {
            appleSkipped = true;
            Skip("the App Store signing", environment);

            if (CanAsk is false && saidMissing.Add(AppleCertificateFile))
            {
                cli.Console.StepHint("bit creates it with an App Store Connect API key, which it asks for at a terminal. bit keys apple takes the key as options.");
            }

            return;
        }

        var bundleId = await AppIdAsync(environment, cancellationToken);

        if (string.IsNullOrWhiteSpace(bundleId))
        {
            cli.Console.StepWarning("Skipped the App Store signing", $"bit doesn't know the app's bundle id: set the APP_ID variable of {Scope(environment)} and run bit pipeline again. {WhereTheAppIdIs}");
            return;
        }

        var configuredProfile = await VariableAsync(environment, "IOS_CODE_SIGN_PROVISION", cancellationToken);
        var profileName = configuredProfile ?? AppleSigning.DefaultProfileName(bundleId);

        if (appleSignings.TryGetValue((bundleId, profileName), out var signing) is false)
        {
            if (cli.Prompter.Confirm($"Create a certificate and the profile {profileName} at Apple for {bundleId}, and register that id if the team doesn't have it? Builds with an earlier certificate for this profile stop working.", true) is false)
            {
                Skip("the App Store signing", environment);
                return;
            }

            AppleEntitlements? entitlements = null;

            try
            {
                entitlements = project is null ? null : AppleEntitlements.ForProject(project);
                signing = await cli.Console.RunWithStatusAsync($"Creating the App Store signing of {bundleId}", _ => new AppleSigning(appleHttp).CreateAppStoreSigningAsync(appleKey, bundleId, profileName, entitlements, cancellationToken));
            }
            catch (AppleSigningException exp)
            {
                cli.Console.Step(StepStatus.Failed, "Couldn't create the App Store signing", Scope(environment));
                cli.Console.StepHint(exp.Message);
                cli.Console.StepAttempt($"{AppleSigning.Attempt(appleKey, bundleId, profileName)} {AppleCertificateFile} gets the .p12 in base64, and {AppleCertificatePassword} its password.");
                failed = true;
                return;
            }

            appleSignings[(bundleId, profileName)] = signing;

            if (entitlements is null)
            {
                cli.Console.StepWarning("bit didn't check the bundle id's capabilities", project is null
                    ? $"it found no entitlements file the iOS app signs with in the repository. {NoProject}"
                    : File.Exists(Path.Combine(project.Directory, project.MauiProject))
                        ? $"{project.MauiProject} names no entitlements file for iOS"
                        : $"{project.MauiProject}, which names the iOS app's entitlements, isn't there. --maui names the iOS app's .csproj.");
            }
            else if (signing.EnabledCapabilities.Count > 0)
            {
                cli.Console.Step(StepStatus.Succeeded, $"Turned on {string.Join(", ", signing.EnabledCapabilities)}", $"for {bundleId}, which {Path.GetFileName(entitlements.FilePath)} needs");
            }

            if (entitlements?.UnknownWarning is { } unknown)
            {
                cli.Console.StepWarning(unknown);
            }

            var copy = Path.Combine(KeyFolder.For(cli.Environment, repository), string.Create(CultureInfo.InvariantCulture, $"{bundleId}.{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.p12"));
            KeyFolder.WriteSecret(copy, signing.Pkcs12, signing.Pkcs12Password);
            appleCertificates.Add($"The App Store certificate is kept in {copy}, with its password in the .password.txt next to it; it expires on {signing.CertificateExpiry:yyyy-MM-dd}. To replace it, delete the secret {AppleCertificateFile} and run bit pipeline again.");

            if (signing.TeamId is { } teamId)
            {
                ChangeWellKnown(WellKnownFiles.AppleAppSiteAssociation, "the app", "its Universal Links", $"the app is {teamId}.{bundleId}", file => WellKnownFiles.AddAppleApp(file, teamId, bundleId));
            }
        }

        (string Name, string Value, string? Detail)[] secrets =
        [
            (AppleIssuerId, appleKey.IssuerId, null),
            (AppleKeyId, appleKey.KeyId, null),
            (ApplePrivateKey, appleKey.PrivateKey, null),
            (AppleCertificatePassword, signing.Pkcs12Password, "created by bit"),
            (AppleCertificateFile, Convert.ToBase64String(signing.Pkcs12), "created by bit")
        ];
        await SetAllAsync(environment, cancellationToken, [.. secrets.Where(s => used.Contains(s.Name))]);

        if (configuredProfile is null)
        {
            await SetVariableAsync(environment, "IOS_CODE_SIGN_PROVISION", profileName, cancellationToken);
        }
    }

    private async Task<AppleApiKey?> AskAppleKeyAsync(CancellationToken cancellationToken)
    {
        if (cli.IsInteractive is false || options.Yes)
            return null;

        cli.Console.Out.MarkupLine($"[grey]bit creates the App Store signing with an App Store Connect team API key with the Admin role, made under Users and Access > Integrations at {AppleSigning.ConnectPage}.[/]");

        var issuerId = cli.Prompter.Text("Its issuer id (empty skips the App Store signing)", "");

        if (issuerId.Length == 0)
            return null;

        var keyId = cli.Prompter.Text("Its key id", "", AppleP8Key.IdError);
        string FullPath(string file) => Path.GetFullPath(file.Trim('"'), cli.Environment.CurrentDirectory);
        var path = cli.Prompter.Text("Its .p8 file", "", file => file.Length == 0 || File.Exists(FullPath(file)) ? null : $"{FullPath(file)} doesn't exist");

        return keyId.Length == 0 || path.Length == 0 ? null : new AppleApiKey(issuerId, keyId, await File.ReadAllTextAsync(FullPath(path), cancellationToken));
    }

    private string KeystorePath(string alias) => KeyFolder.Keystore(cli.Environment, repository, alias);

    private string KeyAlias => workflowTexts.Select(t => KeyAliasRegex().Match(t)).FirstOrDefault(m => m.Success)?.Groups["alias"].Value ?? project?.Name ?? "release";

    /// <summary>The key bit pipeline or bit keys android made before, so an environment added later signs with the same one.</summary>
    private AndroidKeystore? KeptKeystore() => new[] { KeystorePath(KeyAlias), KeyFolder.Keystore(cli.Environment, project?.Name ?? KeyAlias, KeyAlias) }
        .Select(path => AndroidKeystore.Read(path, KeyAlias, KeyFolder.ReadPassword(path)))
        .FirstOrDefault(kept => kept is not null);

    private AndroidKeystore CreateKeystore()
    {
        var alias = KeyAlias;
        var path = KeystorePath(alias);
        var created = AndroidKeystore.Create(alias);

        if (File.Exists(path))
        {
            File.Move(path, Path.Combine(Path.GetDirectoryName(path)!, string.Create(CultureInfo.InvariantCulture, $"{alias}.{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.keystore")));
        }

        KeyFolder.WriteSecret(path, created.Content, created.Password);
        return created;
    }

    private async Task AddFingerprintAsync(string? environment, AndroidKeystore created, CancellationToken cancellationToken)
    {
        var packageName = await AppIdAsync(environment, cancellationToken);

        if (packageName is { Length: > 0 })
        {
            ChangeWellKnown(WellKnownFiles.AssetLinks, "the key's fingerprint", "its Android App Links", $"the fingerprint of {packageName} is {created.Sha256Fingerprint}", file => WellKnownFiles.AddAndroidFingerprint(file, packageName, created.Sha256Fingerprint));
        }
        else if (saidMissing.Add("APP_ID"))
        {
            cli.Console.StepWarning($"Didn't add the key's fingerprint to {WellKnownFiles.AssetLinks}", $"bit doesn't know the app's id: set the APP_ID variable of {Scope(environment)}. {WhereTheAppIdIs} To add it by hand, the key's fingerprint is {created.Sha256Fingerprint}.");
        }
    }

    private async Task<string?> AppIdAsync(string? environment, CancellationToken cancellationToken)
    {
        return await VariableAsync(environment, "APP_ID", cancellationToken) ?? (project is null ? null : await project.ReadAppIdAsync(cli.Runner, cancellationToken));
    }

    private string NoProject => $"bit found no bit Boilerplate project in {root}, and --project names its folder.";

    private string WhereTheAppIdIs => project is null
        ? NoProject
        : $"{project.MauiProject} {(File.Exists(Path.Combine(project.Directory, project.MauiProject)) ? "has no <ApplicationId> bit could read" : "isn't there")}, and --maui names the app's .csproj.";

    private void ChangeWellKnown(string fileName, string what, string links, string byHand, Func<string, bool> change)
    {
        var files = project is null ? [] : WellKnownFiles.Files(project, fileName);

        if (files.Count == 0 && saidMissing.Add(fileName))
        {
            cli.Console.StepWarning($"Didn't add {what} to {fileName}", $"{(project is null ? $"so {links} won't verify. {NoProject}" : WellKnownFiles.NoneIn(project, links))} To add it by hand, {byHand}.");
        }

        var (changed, unreadable) = WellKnownFiles.Change(files, change);
        changedFiles.AddRange(changed);

        foreach (var file in unreadable.Where(saidMissing.Add))
        {
            cli.Console.StepWarning($"Didn't add {what} to {fileName}", $"{project!.Relative(file)} isn't the JSON bit expects, so bit left it as it is and {links} won't verify. To add it by hand, {byHand}.");
        }
    }

    private async Task<ProjectContext?> FindProjectAsync(CancellationToken cancellationToken)
    {
        var directory = options.Project;

        if (directory is null && ProjectContext.FindProjectDirectory(cli.Environment.CurrentDirectory) is { } nearest && await IsInRepositoryAsync(nearest, cancellationToken))
        {
            directory = nearest;
        }

        directory ??= root;

        return ProjectContext.FindProjectName(directory) is { } name ? ProjectContext.At(directory, name, options.Parts) : null;
    }

    private async Task<bool> IsInRepositoryAsync(string directory, CancellationToken cancellationToken)
    {
        if (Path.GetRelativePath(root, directory) is var relative && relative.StartsWith("..", StringComparison.Ordinal) is false && Path.IsPathRooted(relative) is false)
            return true;

        var top = await Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["rev-parse", "--show-toplevel"], WorkingDirectory = directory, Timeout = TimeSpan.FromSeconds(30) }, cancellationToken);

        return top.Succeeded && top.Output.Trim() is { Length: > 0 } itsRoot && string.Equals(Path.GetFullPath(itsRoot), root, cli.Environment.IsLinux ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string?> AskAsync(string? environment, string name, CancellationToken cancellationToken)
    {
        var hint = hints.GetValueOrDefault(name);

        if (name is VapidSubject)
        {
            var email = (await Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["config", "user.email"], WorkingDirectory = root, Timeout = TimeSpan.FromSeconds(30) }, cancellationToken)).Output.Trim();
            var suggested = email.Contains('@', StringComparison.Ordinal) ? $"mailto:{email}" : "";

            if (cli.IsInteractive is false || options.Yes)
                return suggested;

            var subject = cli.Prompter.Text($"{name} for {Scope(environment)}: {hint}", suggested);
            return subject.Length == 0 || subject.StartsWith("mailto:", StringComparison.Ordinal) || subject.StartsWith("https://", StringComparison.Ordinal) ? subject : $"mailto:{subject}";
        }

        if (cli.IsInteractive is false || options.Yes)
            return null;

        var answer = cli.Prompter.Secret($"{name} for {Scope(environment)}{(hint is null ? "" : $": {hint}")} (@file reads a file, empty skips it)");

        if (answer.StartsWith('@') && answer.Length > 1)
        {
            var path = Path.GetFullPath(answer[1..].Trim().Trim('"'), cli.Environment.CurrentDirectory);

            if (File.Exists(path) is false)
            {
                cli.Console.Warn($"The file after @ doesn't exist, so {name} is skipped. A value that starts with @ has to come from a file.");
                return null;
            }

            return await File.ReadAllTextAsync(path, cancellationToken);
        }

        return answer;
    }

    private async Task<bool> SetAsync(string? environment, string name, string value, string? detail, CancellationToken cancellationToken)
    {
        string[] arguments = environment is null
            ? ["secret", "set", name, "--repo", repository]
            : ["secret", "set", name, "--repo", repository, "--env", environment];

        var result = await Runner.RunAsync(new ProcessSpec { FileName = "gh", Arguments = arguments, WorkingDirectory = root, StandardInput = value, Timeout = TimeSpan.FromMinutes(2) }, cancellationToken);

        if (result.Succeeded is false)
        {
            Fail($"Couldn't store {name}", result);
            return false;
        }

        cli.Console.Step(StepStatus.Succeeded, $"Stored {name}", string.Join(", ", new[] { Scope(environment), detail }.OfType<string>()));

        if (environment is null)
        {
            stored[""][name] = DateTimeOffset.UtcNow;
        }

        return true;
    }

    private async Task SetVariableAsync(string? environment, string name, string value, CancellationToken cancellationToken)
    {
        string[] scope = environment is null ? [] : ["--env", environment];
        var result = await Runner.RunAsync(new ProcessSpec { FileName = "gh", Arguments = ["variable", "set", name, "--repo", repository, .. scope, "--body", value], WorkingDirectory = root, Timeout = TimeSpan.FromMinutes(2) }, cancellationToken);

        if (result.Succeeded)
        {
            cli.Console.Step(StepStatus.Succeeded, $"Set the variable {name}", $"{Scope(environment)}, {value}");
        }
        else
        {
            Fail($"Couldn't set the variable {name}", result);
        }
    }

    private void Fail(string what, ProcessResult result)
    {
        cli.Console.Step(StepStatus.Failed, what);
        cli.Console.StepHint(LastLine(result));
        cli.Console.StepAttempt(result.Spec!.Attempt);
        failed = true;
    }

    private void Show(IReadOnlyList<WorkflowSecret> wanted, Func<WorkflowSecret, bool> isSet)
    {
        var width = wanted.Max(s => s.Name.Length) + 2;

        foreach (var scope in wanted.GroupBy(s => s.Environment))
        {
            cli.Console.Out.MarkupLine($"[bold]{Markup.Escape(Scope(scope.Key))}[/]");

            foreach (var secret in scope)
            {
                var set = isSet(secret);
                var state = set && secret.Name is AppCertificate or AppleCertificateFile && StoredOn(secret.Environment, secret.Name) is { } on ? $"[green]set[/] [grey]on {on:yyyy-MM-dd}, and bit's last a year[/]"
                    : set ? "[green]set[/]"
                    : IsOptional(secret.Name) ? "[grey]not set, optional[/]"
                    : createdByBit.Contains(secret.Name) && (hints.ContainsKey(secret.Name) is false || isSet(secret with { Name = AndroidKeystoreFile }) is false) ? "[yellow]missing[/] [grey]bit creates it[/]"
                    : "[yellow]missing[/]";

                cli.Console.Out.MarkupLine($"  {Markup.Escape(secret.Name.PadRight(width))}{state}");

                if (state is "[yellow]missing[/]" && CanAsk is false && hints.TryGetValue(secret.Name, out var hint) && saidMissing.Add(secret.Name))
                {
                    cli.Console.StepHint(hint);
                }
            }
        }
    }

    private async Task<bool> SignInAsync(CancellationToken cancellationToken)
    {
        if (Runner.FindExecutable("gh") is null)
        {
            cli.Console.Fail("bit pipeline stores the secrets with the GitHub CLI, which isn't installed. Install it from https://cli.github.com, or with bit doctor --fix in a project created with --github-repo.");
            return false;
        }

        var status = await Gh(["auth", "status", "--hostname", "github.com"], cancellationToken);

        if (status.Succeeded)
            return true;

        if (CanAsk && options.Check is false)
        {
            cli.Console.Dim("Sign in to GitHub in your browser, so that bit can store the secrets.");
            await Runner.RunAsync(new ProcessSpec { FileName = "gh", Arguments = ["auth", "login", "--web", "--git-protocol", "https", "--hostname", "github.com"], WorkingDirectory = root, Interactive = true, Timeout = TimeSpan.FromMinutes(15) }, cancellationToken);

            status = await Gh(["auth", "status", "--hostname", "github.com"], cancellationToken);

            if (status.Succeeded)
                return true;
        }

        cli.Console.Fail($"The GitHub CLI isn't signed in: {LastLine(status)} Run gh auth login --web, then bit pipeline again.");
        return false;
    }

    private DateTimeOffset? StoredOn(string? environment, string name) => stored[environment ?? ""].GetValueOrDefault(name);

    private async Task<Dictionary<string, DateTimeOffset?>?> ListAsync(string? environment, CancellationToken cancellationToken)
    {
        var names = new Dictionary<string, DateTimeOffset?>(StringComparer.OrdinalIgnoreCase);
        string[] scope = environment is null ? [] : ["--env", environment];

        foreach (var kind in new[] { "secret", "variable" })
        {
            var result = await Gh([kind, "list", "--repo", repository, .. scope, "--json", "name,updatedAt", "--jq", ".[] | .name + \" \" + .updatedAt"], cancellationToken);

            if (result.Succeeded is false)
            {
                cli.Console.Fail($"Couldn't read the {kind}s of {Scope(environment)}: {LastLine(result)}. Storing secrets needs admin rights on {repository}.", result.Spec?.Attempt);
                return null;
            }

            foreach (var line in result.OutputLines.Select(l => l.Trim().Split(' ')))
            {
                names[line[0]] = line.Length > 1 && DateTimeOffset.TryParse(line[1], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var on) ? on : null;
            }
        }

        return names;
    }

    private async Task<string?> VariableAsync(string? environment, string name, CancellationToken cancellationToken)
    {
        if (environment is not null && await Gh(["variable", "get", name, "--repo", repository, "--env", environment], cancellationToken) is { Succeeded: true } scoped && scoped.Output.Trim().Length > 0)
            return scoped.Output.Trim();

        return await Gh(["variable", "get", name, "--repo", repository], cancellationToken) is { Succeeded: true } shared && shared.Output.Trim().Length > 0 ? shared.Output.Trim() : null;
    }

    private async Task<string?> FetchAsync(string uses, CancellationToken cancellationToken)
    {
        var at = uses.LastIndexOf('@');
        var parts = uses[..at].Split('/', 3);

        if (parts.Length < 3)
            return null;

        var result = await Gh(["api", $"repos/{parts[0]}/{parts[1]}/contents/{parts[2]}?ref={Uri.EscapeDataString(uses[(at + 1)..])}", "--jq", ".content"], cancellationToken);

        try
        {
            return result.Succeeded ? Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(result.Output.Where(c => char.IsWhiteSpace(c) is false)))) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private string BackupFolder(string? environment) => KeyFolder.For(cli.Environment, $"{repository}/{environment ?? "repository"}");

    private static string Scope(string? environment) => environment ?? "the repository";

    private static string LastLine(ProcessResult result) => result.OutputLines.LastOrDefault()?.Trim() ?? $"exit code {result.ExitCode}";

    private Task<ProcessResult> Gh(string[] arguments, CancellationToken cancellationToken)
    {
        return Runner.RunAsync(new ProcessSpec { FileName = "gh", Arguments = arguments, WorkingDirectory = root, Timeout = TimeSpan.FromMinutes(2) }, cancellationToken);
    }

    [GeneratedRegex(@"AndroidSigningKeyAlias=[""']?(?<alias>[A-Za-z0-9._-]+)")]
    private static partial Regex KeyAliasRegex();
}
