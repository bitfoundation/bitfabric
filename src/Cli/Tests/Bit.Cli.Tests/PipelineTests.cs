using System.Security.Cryptography.X509Certificates;
using Bit.Cli.Infrastructure;
using Bit.Cli.Keys;
using Bit.Cli.Pipelines;
using Bit.Cli.Tests.Infrastructure;
using Spectre.Console.Testing;

namespace Bit.Cli.Tests;

[TestClass]
public class PipelineTests
{
    [TestMethod]
    public async Task TheTemplatesWorkflows_Should_NeedTheirSecretsInEachEnvironment()
    {
        var scan = await new GitHubWorkflows(TemplateDirectory()).ScanAsync(CancellationToken.None);

        CollectionAssert.AreEquivalent(new[] { "Production", "Test" }, scan.Environments.ToArray(), $"{string.Join(", ", scan.Secrets.Select(s => $"{s.Environment}:{s.Name}"))} {string.Join(" | ", scan.Notes)}");

        foreach (var environment in scan.Environments)
        {
            var names = scan.Secrets.Where(s => s.Environment == environment).Select(s => s.Name).ToList();

            foreach (var name in new[] { "PUBLIC_VAPIDKEY", "PRIVATE_VAPIDKEY", "VAPID_SUBJECT", "APP_CERTIFICATE", "APP_CERTIFICATE_RETIRED", "SMTP_CONNECTION_STRING", "DATABASE_PASSWORD", "REDIS_CACHE_PASSWORD", "CLOUDFLARE_TUNNEL_TOKEN", "ANDROID_RELEASE_KEYSTORE_FILE_BASE64" })
            {
                CollectionAssert.Contains(names, name, $"{environment}: {string.Join(", ", names)}");
            }
        }

        CollectionAssert.AreEquivalent(new[] { "Production", "Test" }, scan.SettingsEnvironments.ToArray(), "The deployment reads a secret per setting through toJSON(secrets) in each environment.");
        Assert.IsFalse(scan.Secrets.Any(s => s.Name is "GITHUB_TOKEN"));
        Assert.IsFalse(scan.Secrets.Any(s => s.Name is "APPSTORE_API_KEY_ID" or PipelineSetup.GoogleServicesJson), "The jobs of the native apps are off until the app ships.");
        Assert.IsEmpty(scan.Notes, string.Join(Environment.NewLine, scan.Notes));
    }

    [TestMethod]
    public async Task EachSecretOfTheTemplatesJobs_Should_SayWhatItIs()
    {
        using var host = Repository();

        foreach (var file in Directory.GetFiles(Path.Combine(TemplateDirectory(), ".github", "workflows"), "*.yml"))
        {
            Workflow(host, Path.GetFileName(file), File.ReadAllText(file).Replace("if: false && ", "if: ", StringComparison.Ordinal));
        }

        await host.RunAsync("pipeline", "--check");

        var lines = host.Output.Split('\n').Select(l => l.TrimEnd()).ToList();
        var unexplained = lines.Index().Where(l => l.Item.EndsWith(" missing", StringComparison.Ordinal) && lines[l.Index + 1].StartsWith("    ", StringComparison.Ordinal) is false).Select(l => l.Item.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]).ToHashSet(StringComparer.Ordinal);
        var explained = lines.Index().Where(l => l.Item.EndsWith(" missing", StringComparison.Ordinal) && lines[l.Index + 1].StartsWith("    ", StringComparison.Ordinal)).Select(l => l.Item.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]).ToHashSet(StringComparer.Ordinal);

        CollectionAssert.Contains(explained.ToList(), "CODE_SIGNING_TENANT_ID", host.Output);
        Assert.IsEmpty(unexplained.Except(explained), string.Join(", ", unexplained.Except(explained)));
    }

    [TestMethod]
    public async Task AReusableWorkflow_Should_GetItsEnvironmentAndSecretsFromItsCaller()
    {
        using var host = new TestHost();
        Workflow(host, "deploy.yml", """
            on:
              push:
              workflow_dispatch:
                inputs:
                  target:
                    default: Staging
            env:
              SHARED: ${{ secrets.WORKFLOW_WIDE }}
            jobs:
              inherited:
                uses: ./.github/workflows/steps.yml
                with:
                  ENV_NAME: Production
                secrets: inherit
              mapped:
                uses: ./.github/workflows/steps.yml
                with:
                  ENV_NAME: ${{ inputs.target }}
                secrets:
                  TOKEN: ${{ secrets.CALLER_TOKEN }}
              remote:
                uses: contoso/pipelines/.github/workflows/shared.yml@v1
                secrets: inherit
              direct:
                runs-on: ubuntu-latest
                environment:
                  name: ${{ github.ref_name }}
                steps:
                  - run: echo ${{ secrets['INDEXED'] }} ${{ secrets.GITHUB_TOKEN }}
            """);
        Workflow(host, "steps.yml", """
            on:
              workflow_call:
                inputs:
                  ENV_NAME:
                    type: string
            jobs:
              deploy:
                runs-on: ubuntu-latest
                environment: ${{ inputs.ENV_NAME }}
                steps:
                  - run: echo ${{ secrets.TOKEN }}
              notify:
                runs-on: ubuntu-latest
                steps:
                  - run: echo ${{ secrets.TOKEN }}
            """);
        Workflow(host, "broken.yml", "on: [push\njobs: {");

        var fetched = new List<string>();
        var scan = await new GitHubWorkflows(host.WorkingDirectory, (uses, _) =>
        {
            fetched.Add(uses);
            return Task.FromResult<string?>("on:\n  workflow_call:\njobs:\n  remote:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.REMOTE_ONLY }}\n");
        }).ScanAsync(CancellationToken.None);

        var found = scan.Secrets.Select(s => $"{s.Environment ?? "repository"}:{s.Name}").ToList();

        CollectionAssert.AreEquivalent(new[]
        {
            "Production:TOKEN", "Production:REMOTE_ONLY", "Staging:TOKEN",
            "repository:TOKEN", "repository:CALLER_TOKEN", "repository:INDEXED", "repository:WORKFLOW_WIDE"
        }, found, string.Join(", ", found));

        CollectionAssert.AreEqual(new[] { "contoso/pipelines/.github/workflows/shared.yml@v1" }, fetched);
        Assert.IsTrue(scan.Notes.Any(n => n.Contains("broken.yml", StringComparison.Ordinal)), string.Join(Environment.NewLine, scan.Notes));
        Assert.IsTrue(scan.Notes.Any(n => n.Contains("github.ref_name", StringComparison.Ordinal)), string.Join(Environment.NewLine, scan.Notes));
    }

    [TestMethod]
    public async Task Pipeline_Should_CreateTheEnvironmentAndStoreTheKeysItCreates()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", """
            on: push
            jobs:
              deploy:
                runs-on: ubuntu-latest
                environment: Production
                steps:
                  - run: dotnet publish -p:AndroidSigningKeyAlias=Contoso -p:AndroidSigningKeyPass="${{ secrets.ANDROID_RELEASE_KEYSTORE_PASSWORD }}" -p:AndroidSigningStorePass="${{ secrets.ANDROID_RELEASE_SIGNING_PASSWORD }}"
                    env:
                      KEYSTORE: ${{ secrets.ANDROID_RELEASE_KEYSTORE_FILE_BASE64 }}
                      PUBLIC: ${{ secrets.PUBLIC_VAPIDKEY }}
                      PRIVATE: ${{ secrets.PRIVATE_VAPIDKEY }}
                      CERTIFICATE: ${{ secrets.APP_CERTIFICATE }}
                      RETIRED: ${{ secrets.APP_CERTIFICATE_RETIRED }}
                      DATABASE: ${{ secrets.DATABASE_CONNECTION_STRING }}
                      ALREADY: ${{ secrets.SHARED_SECRET }}
            """);

        host.Runner.On("gh", "secret list --repo contoso/shop --json", 0, "SHARED_SECRET\n");
        host.Runner.On("gh", "api repos/contoso/shop/environments/Production --silent", 1, "HTTP 404");

        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));

        Assert.IsTrue(host.Runner.Calls.Any(c => string.Join(' ', c.Arguments) == "api -X PUT repos/contoso/shop/environments/Production --silent"), host.Output);

        var stored = Stored(host);
        CollectionAssert.AreEquivalent(new[] { "PUBLIC_VAPIDKEY", "PRIVATE_VAPIDKEY", "APP_CERTIFICATE", "ANDROID_RELEASE_KEYSTORE_FILE_BASE64", "ANDROID_RELEASE_KEYSTORE_PASSWORD", "ANDROID_RELEASE_SIGNING_PASSWORD" }, stored.Keys.ToArray(), host.Output);

        using var certificate = X509Certificate2.CreateFromPem(stored["APP_CERTIFICATE"], stored["APP_CERTIFICATE"]);
        StringAssert.Contains(certificate.Subject, "OU=Production");
        Assert.IsTrue(certificate.HasPrivateKey);

        Assert.AreEqual(stored["ANDROID_RELEASE_KEYSTORE_PASSWORD"], stored["ANDROID_RELEASE_SIGNING_PASSWORD"]);
        using var key = X509CertificateLoader.LoadPkcs12(Convert.FromBase64String(stored["ANDROID_RELEASE_KEYSTORE_FILE_BASE64"]), stored["ANDROID_RELEASE_KEYSTORE_PASSWORD"]);
        Assert.IsTrue(key.HasPrivateKey);
        Assert.AreEqual("CN=Contoso", key.Subject);

        Assert.IsTrue(host.Runner.Calls.All(c => stored.Values.All(v => c.Arguments.Any(a => a.Contains(v, StringComparison.Ordinal)) is false)), "a secret was passed on a command line");
        Assert.IsTrue(File.Exists(Path.Combine(host.Home, ".bitplatform", "keys", "contoso-shop", "Contoso.keystore")));
        Assert.IsTrue(File.Exists(Path.Combine(host.Home, ".bitplatform", "keys", "contoso-shop-Production", "AppCertificate.key")));
    }

    [TestMethod]
    public async Task Pipeline_Should_CreateTheContainerPasswordsInLettersAndDigits()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.DATABASE_PASSWORD }} ${{ secrets.REDIS_CACHE_PASSWORD }} ${{ secrets.REDIS_PERSISTENT_PASSWORD }} ${{ secrets.SERVERWEB_SETTINGS }} ${{ secrets.LANDINGPAGE_SETTINGS }} ${{ secrets.SERVEROPERATIONS_SETTINGS }}\n");
        host.Runner.On("gh", "api repos/contoso/shop/environments/Production --silent", 0, "");

        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));

        var stored = Stored(host);
        CollectionAssert.AreEquivalent(new[] { "DATABASE_PASSWORD", "REDIS_CACHE_PASSWORD", "REDIS_PERSISTENT_PASSWORD" }, stored.Keys.ToArray(), host.Output);
        Assert.IsTrue(stored.Values.All(password => password.Length >= 32 && password.All(char.IsAsciiLetterOrDigit)), string.Join(", ", stored.Values));
        Assert.AreEqual(3, stored.Values.Distinct().Count());

        foreach (var settings in new[] { "SERVERWEB_SETTINGS", "LANDINGPAGE_SETTINGS", "SERVEROPERATIONS_SETTINGS" })
        {
            Assert.IsFalse(host.FlatOutput.Contains($"Skipped {settings}", StringComparison.Ordinal), $"Any service's settings are optional, so bit doesn't ask for them: {host.Output}");
        }
    }

    [TestMethod]
    public async Task Check_Should_ListWhatIsMissingAndChangeNothing()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.APP_CERTIFICATE }} ${{ secrets.APP_CERTIFICATE_RETIRED }} ${{ secrets.DATABASE_CONNECTION_STRING }}\n");
        host.Runner.On("gh", "secret list --repo contoso/shop --env Production", 0, "APP_CERTIFICATE\n");

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("pipeline", "--check"));

        Assert.IsEmpty(Stored(host));
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.Contains("PUT")));
        StringAssert.Matches(host.FlatOutput, new System.Text.RegularExpressions.Regex("DATABASE_CONNECTION_STRING missing"));
        StringAssert.Matches(host.FlatOutput, new System.Text.RegularExpressions.Regex("APP_CERTIFICATE_RETIRED not set, optional"));
    }

    [TestMethod]
    public async Task Check_Should_TreatAnyServicesSettingsAsOptional()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.SERVEROPERATIONS_SETTINGS }} ${{ secrets.SERVERMANAGEMENT_SETTINGS }}\n");
        host.Runner.On("gh", "secret list --repo contoso/shop --env Production", 0, "");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("pipeline", "--check"));

        StringAssert.Matches(host.FlatOutput, new System.Text.RegularExpressions.Regex("SERVEROPERATIONS_SETTINGS not set, optional"));
        StringAssert.Matches(host.FlatOutput, new System.Text.RegularExpressions.Regex("SERVERMANAGEMENT_SETTINGS not set, optional"));
    }

    [TestMethod]
    public async Task SecretNames_Should_MatchWhateverTheirCase()
    {
        using var host = Repository();
        Workflow(host, "ci.yml", "on: push\njobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - run: echo ${{ secrets.OpenAI__ApiKey }} ${{ secrets.OPENAI__APIKEY }}\n");
        host.Runner.On("gh", "secret list --repo contoso/shop --json", 0, "OPENAI__APIKEY\n");

        Assert.AreEqual(0, await host.RunAsync("pipeline", "--check"));
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(host.Output, "OPENAI__APIKEY", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Count, host.Output);
    }

    [TestMethod]
    public async Task RotatingTheCertificate_Should_KeepTheOldOneAsTheRetiredOne()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.APP_CERTIFICATE }} ${{ secrets.APP_CERTIFICATE_RETIRED }}\n");
        host.Runner.On("gh", "secret list --repo contoso/shop --env Production", 0, "APP_CERTIFICATE\n");

        var backup = Directory.CreateDirectory(Path.Combine(host.Home, ".bitplatform", "keys", "contoso-shop-Production")).FullName;
        var old = AppCertificates.CreateProduction();
        AppCertificates.Write(backup, AppCertificates.ActiveName, old);

        Assert.AreEqual(0, await host.RunAsync("pipeline", "--rotate-certificate", "--yes"));

        var stored = Stored(host);
        Assert.AreEqual(old.Pem, stored["APP_CERTIFICATE_RETIRED"]);
        Assert.AreNotEqual(old.Pem, stored["APP_CERTIFICATE"]);
        Assert.AreEqual(stored["APP_CERTIFICATE"], AppCertificates.Read(backup, AppCertificates.ActiveName)!.Pem);
        Assert.HasCount(1, Directory.GetFiles(backup, "AppCertificate.*.crt"));
    }

    [TestMethod]
    public async Task ThePipeline_Should_CreateTheAppStoreSigningOnceForEveryEnvironment()
    {
        using var apple = new KeysTests.FakeAppStoreConnect();
        var prompter = new ScriptedPrompter();
        using var host = Repository(prompter);
        var p8 = Path.Combine(host.Root, "AuthKey_2X9R4HXF34.p8");
        File.WriteAllText(p8, apple.Key.PrivateKey);
        prompter.On("Its issuer id", apple.Key.IssuerId).On("Its key id", apple.Key.KeyId).On("Its .p8 file", p8);

        Workflow(host, "cd.yml", """
            on: push
            jobs:
              production:
                runs-on: macos-latest
                environment: Production
                steps:
                  - run: echo ${{ secrets.APPSTORE_API_KEY_ISSUER_ID }} ${{ secrets.APPSTORE_API_KEY_ID }} ${{ secrets.APPSTORE_API_KEY_PRIVATE_KEY }} ${{ secrets.APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_BASE64 }} ${{ secrets.APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_PASSWORD }}
              test:
                runs-on: macos-latest
                environment: Test
                steps:
                  - run: echo ${{ secrets.APPSTORE_API_KEY_ISSUER_ID }} ${{ secrets.APPSTORE_API_KEY_ID }} ${{ secrets.APPSTORE_API_KEY_PRIVATE_KEY }} ${{ secrets.APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_BASE64 }} ${{ secrets.APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_PASSWORD }}
            """);
        host.Runner.On("gh", "variable get APP_ID", 0, "com.contoso.shop\n");
        host.Runner.On("gh", "variable get IOS_CODE_SIGN_PROVISION", 1, "variable IOS_CODE_SIGN_PROVISION was not found");
        File.WriteAllText(Path.Combine(host.WorkingDirectory, "Shop.slnx"), "<Solution />");
        var maui = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "src", "Client", "Shop.Client.Maui")).FullName;
        File.WriteAllText(Path.Combine(maui, "Shop.Client.Maui.csproj"), "<Project><PropertyGroup><ApplicationId>com.contoso.shop</ApplicationId></PropertyGroup></Project>");
        KeysTests.Plist(Path.Combine(maui, "Platforms", "iOS"), "Entitlements.plist", KeysTests.AssociatedDomains);

        Assert.AreEqual(0, await new PipelineSetup(host.Services, new PipelineOptions([], false, false, false), apple).RunAsync(CancellationToken.None), host.Output);

        var sets = host.Runner.Calls.Where(c => c.Arguments is ["secret", "set", ..]).ToList();
        Assert.HasCount(10, sets, host.Output);
        Assert.AreEqual(1, apple.Requests.Count(r => r.Line is "POST /v1/certificates"));
        Assert.AreEqual("ASSOCIATED_DOMAINS", (string?)apple.Body("POST /v1/bundleIdCapabilities")["data"]!["attributes"]!["capabilityType"]);
        Assert.IsLessThan(apple.Requests.FindIndex(r => r.Line is "POST /v1/profiles"), apple.Requests.FindIndex(r => r.Line is "POST /v1/bundleIdCapabilities"));

        foreach (var environment in new[] { "Production", "Test" })
        {
            var stored = sets.Where(c => c.Arguments.Contains(environment)).ToDictionary(c => c.Arguments[2], c => c.StandardInput!);
            Assert.AreEqual(apple.Key.PrivateKey, stored["APPSTORE_API_KEY_PRIVATE_KEY"]);

            using var certificate = X509CertificateLoader.LoadPkcs12(Convert.FromBase64String(stored["APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_BASE64"]), stored["APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_PASSWORD"]);
            Assert.IsTrue(certificate.HasPrivateKey);
        }

        Assert.HasCount(1, Directory.GetFiles(Path.Combine(host.Home, ".bitplatform", "keys", "contoso-shop"), "com.contoso.shop.*.p12"));
        CollectionAssert.AreEqual(new[] { "com.contoso.shop App Store", "com.contoso.shop App Store" }, host.Runner.Calls.Where(c => c.Arguments is ["variable", "set", "IOS_CODE_SIGN_PROVISION", ..]).Select(c => c.Arguments[^1]).ToArray());
    }

    [TestMethod]
    public async Task AJobThatIsOff_Should_NeedNoSecrets()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", """
            on: push
            jobs:
              server:
                runs-on: ubuntu-latest
                if: ${{ inputs.PARTS != 'apps' }}
                steps:
                  - run: echo ${{ secrets.ON }}
              ios:
                runs-on: macos-latest
                if: false && (inputs.PARTS == 'everything')
                steps:
                  - run: echo ${{ secrets.OFF }}
              windows:
                runs-on: windows-latest
                if: ${{ false }}
                steps:
                  - run: echo ${{ secrets.OFF }}
              android:
                runs-on: ubuntu-latest
                if: false || inputs.ANDROID
                steps:
                  - run: echo ${{ secrets.ANDROID }}
            """);

        var scan = await new GitHubWorkflows(host.WorkingDirectory).ScanAsync(CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "ANDROID", "ON" }, scan.Secrets.Select(s => s.Name).ToArray());
    }

    [TestMethod]
    [DataRow("SERVER_ADDRESS\n", CliApp.ExitOk)]
    [DataRow("", CliApp.ExitCheckFailed)]
    public async Task Check_Should_FailWithoutTheDeploymentsAddress(string variables, int exitCode)
    {
        using var host = Repository();
        SettingsOn(host);
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ vars.SERVER_ADDRESS }} ${{ vars.APP_ID }} ${{ vars.STATUS_PAGE }} ${{ secrets.CLOUDFLARE_TOKEN }}\n");
        host.Runner.On("gh", "variable list --repo contoso/shop --env Production", 0, variables);

        Assert.AreEqual(exitCode, await host.RunAsync("pipeline", "--check"), host.Output);

        Assert.DoesNotContain("STATUS_PAGE", host.Output);
        StringAssert.Contains(host.FlatOutput, "CLOUDFLARE_TOKEN not set, optional");
        StringAssert.Contains(host.FlatOutput, "APP_ID not set, optional");
    }

    [TestMethod]
    public async Task ThePipeline_Should_SetTheVariablesItIsGiven()
    {
        using var host = Repository(new ScriptedPrompter().On("SERVER_ADDRESS for Production", "https://shop.contoso.com"));
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ vars.SERVER_ADDRESS }} ${{ vars.LANDING_PAGE_ADDRESS }}\n");

        Assert.AreEqual(0, await host.RunAsync("pipeline"));

        CollectionAssert.AreEqual(new[] { "variable", "set", "SERVER_ADDRESS", "--repo", "contoso/shop", "--env", "Production", "--body", "https://shop.contoso.com" }, host.Runner.Calls.Single(c => c.Arguments is ["variable", "set", ..]).Arguments.ToArray());
        StringAssert.Contains(host.FlatOutput, "Still missing: LANDING_PAGE_ADDRESS of Production.");
    }

    [TestMethod]
    public async Task AYesRun_Should_SayWhatEachSkippedSecretIs()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.CLOUDFLARE_TUNNEL_TOKEN }}\n");

        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));

        StringAssert.Contains(host.FlatOutput, "the connector token of this environment's Cloudflare Tunnel, on its page at https://dash.cloudflare.com");
        StringAssert.Contains(host.FlatOutput, "Still missing: CLOUDFLARE_TUNNEL_TOKEN of Production.");
    }

    [TestMethod]
    public async Task AnEnvironmentNoWorkflowDeploysTo_Should_Fail()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.APP_CERTIFICATE }}\n");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("pipeline", "--yes", "--env", "production"));

        StringAssert.Contains(host.FlatOutput, "The workflows deploy to Production.");
    }

    [TestMethod]
    [DataRow("--apns-key", "AuthKey_2X9R4HXF34.p8", "SERVERAPI__ADSPUSHAPNS__P8PRIVATEKEY")]
    [DataRow("--rotate-certificate", null, "APP_CERTIFICATE")]
    public async Task AnOptionNothingReads_Should_Fail(string option, string? value, string secret)
    {
        using var host = Repository();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.DATABASE_PASSWORD }}\n");

        Assert.AreEqual(1, await host.RunAsync([.. new[] { "pipeline", "--yes", option, value }.OfType<string>()]));

        StringAssert.Contains(host.FlatOutput, $"Didn't store {secret}");
    }

    [TestMethod]
    public async Task Check_Should_NotStartASignIn()
    {
        using var host = Repository(new ScriptedPrompter());
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    steps:\n      - run: echo ${{ secrets.APP_CERTIFICATE }}\n");
        host.Runner.On("gh", "auth status", 1, "You are not logged into any GitHub hosts.");

        Assert.AreEqual(1, await host.RunAsync("pipeline", "--check"));

        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments is ["auth", "login", ..]));
    }

    [TestMethod]
    public async Task WithoutATerminal_Pipeline_Should_NeedYesBeforeItChangesAnything()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.APP_CERTIFICATE }}\n");
        host.Runner.On("gh", "api repos/contoso/shop/environments/Production --silent", 1, "HTTP 404");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("pipeline"));

        StringAssert.Contains(host.FlatOutput, "--yes");
        Assert.IsEmpty(Stored(host));
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.Contains("PUT")));
    }

    [TestMethod]
    public async Task ASecretThatCouldNotBeStored_Should_SayWhyAndWhatBitRanButNotItsValue()
    {
        using var host = Repository();
        host.Out.Width(80);
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.PUBLIC_VAPIDKEY }} ${{ secrets.PRIVATE_VAPIDKEY }}\n");
        host.Runner.On("gh", "secret set", 1, "HTTP 403: Resource not accessible by integration");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("pipeline", "--yes"));

        StringAssert.Contains(host.Output, "gh secret set PUBLIC_VAPIDKEY --repo contoso/shop --env Production");
        StringAssert.Contains(host.FlatOutput, "HTTP 403: Resource not accessible by integration");
        Assert.IsTrue(Stored(host).Values.All(v => host.Output.Contains(v, StringComparison.Ordinal) is false), host.Output);
    }

    [TestMethod]
    public async Task Pipeline_Should_LockDownAPrivateRepositorysPullRequestsAndToken()
    {
        using var host = Repository();
        Workflow(host, "ci.yml", "on: push\njobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - run: echo hi\n");
        host.Runner.On("gh", "api repos/contoso/shop --jq", 0, "private\nall\n");
        host.Runner.On("gh", "api repos/contoso/shop/actions/permissions/workflow --jq", 0, "write\ntrue\n");

        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"), host.Output);

        var commands = host.Runner.Calls.Select(c => string.Join(' ', c.Arguments)).ToList();
        CollectionAssert.Contains(commands, "api repos/contoso/shop -X PATCH -f pull_request_creation_policy=collaborators_only --silent", host.Output);
        CollectionAssert.Contains(commands, "api -X PUT repos/contoso/shop/actions/permissions/workflow -f default_workflow_permissions=read -F can_approve_pull_request_reviews=false --silent", host.Output);
        Assert.IsFalse(commands.Any(c => c.Contains("fork-pr-contributor-approval", StringComparison.Ordinal)), host.Output);
    }

    [TestMethod]
    public async Task OnAPublicRepository_Pipeline_Should_RequireApprovalForOutsideContributorsAndWarnAboutTheRunner()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: [self-hosted, Production]\n    steps:\n      - run: echo hi\n");
        host.Runner.On("gh", "api repos/contoso/shop --jq", 0, "public\ncollaborators_only\n");
        host.Runner.On("gh", "api repos/contoso/shop/actions/permissions/workflow --jq", 0, "read\nfalse\n");
        host.Runner.On("gh", "api repos/contoso/shop/actions/permissions/fork-pr-contributor-approval --jq", 0, "first_time_contributors\n");

        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"), host.Output);

        var changes = host.Runner.Calls.Select(c => string.Join(' ', c.Arguments)).Where(c => c.Contains("PATCH", StringComparison.Ordinal) || c.Contains("PUT", StringComparison.Ordinal)).ToList();
        CollectionAssert.AreEqual(new[] { "api -X PUT repos/contoso/shop/actions/permissions/fork-pr-contributor-approval -f approval_policy=all_external_contributors --silent" }, changes, host.Output);
        StringAssert.Contains(host.FlatOutput, "keep the deploy jobs in a separate private repository");
    }

    [TestMethod]
    public async Task Check_Should_FailOnASettingThatIsOffAndChangeNothing()
    {
        using var host = Repository();
        Workflow(host, "ci.yml", "on: push\njobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - run: echo hi\n");
        host.Runner.On("gh", "api repos/contoso/shop --jq", 0, "private\nall\n");
        host.Runner.On("gh", "api repos/contoso/shop/actions/permissions/workflow --jq", 0, "read\nfalse\n");

        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("pipeline", "--check"));

        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.Contains("PATCH") || c.Arguments.Contains("PUT")));

        host.Runner.On("gh", "api repos/contoso/shop --jq", 0, "private\ncollaborators_only\n");
        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("pipeline", "--check"));
    }

    [TestMethod]
    [DataRow("actions/permissions/workflow --jq")]
    [DataRow("vulnerability-alerts --silent")]
    [DataRow("actions/permissions/fork-pr-contributor-approval --jq")]
    public async Task Check_Should_FailWhenItCannotReadTheSettings(string setting)
    {
        using var host = Repository();
        Workflow(host, "ci.yml", "on: push\njobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - run: echo hi\n");
        SettingsOn(host);
        host.Runner.On("gh", "api repos/contoso/shop --jq", 0, "public\ncollaborators_only\n");
        host.Runner.On("gh", "api repos/contoso/shop/actions/permissions/fork-pr-contributor-approval --jq", 0, "all_external_contributors\n");
        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("pipeline", "--check"), host.Output);

        host.Runner.On("gh", $"api repos/contoso/shop/{setting}", 1, "HTTP 403");
        Assert.AreEqual(CliApp.ExitCheckFailed, await host.RunAsync("pipeline", "--check"), host.Output);
    }

    [TestMethod]
    public async Task Pipeline_Should_TurnOnDependabotAlertsAndLeaveProductionsDeploymentRulesToTheTeam()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.DATABASE_PASSWORD }}\n");
        host.Runner.On("gh", "api repos/contoso/shop --jq", 0, "private\ncollaborators_only\n");
        host.Runner.On("gh", "api repos/contoso/shop/actions/permissions/workflow --jq", 0, "read\nfalse\n");
        host.Runner.On("gh", "api repos/contoso/shop/vulnerability-alerts --silent", 1, "gh: Vulnerability alerts are disabled. (HTTP 404)");
        host.Runner.On("gh", "api repos/contoso/shop/environments/Production", 0, """{"name":"Production","deployment_branch_policy":{"protected_branches":false,"custom_branch_policies":true},"protection_rules":[]}""");
        host.Runner.On("gh", "secret list --repo contoso/shop --env Production", 0, "DATABASE_PASSWORD\n");

        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"), host.Output);

        var calls = host.Runner.Calls.Select(c => string.Join(' ', c.Arguments)).ToArray();
        CollectionAssert.AreEqual(new[] { "api -X PUT repos/contoso/shop/vulnerability-alerts --silent" }, calls.Where(c => c.Contains("-X", StringComparison.Ordinal)).ToArray(), host.Output);
        Assert.IsFalse(calls.Any(c => c.Contains("deployment-branch-policies", StringComparison.Ordinal)), "A team that publishes another way changes its workflow, and bit pipeline never puts a rule back.");
    }

    [TestMethod]
    public async Task Check_Should_PassWhateverBranchRuleProductionHas()
    {
        using var host = Repository();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.DATABASE_PASSWORD }}\n");
        host.Runner.On("gh", "api repos/contoso/shop --jq", 0, "private\ncollaborators_only\n");
        host.Runner.On("gh", "api repos/contoso/shop/actions/permissions/workflow --jq", 0, "read\nfalse\n");
        host.Runner.On("gh", "api repos/contoso/shop/environments/Production", 0, """{"name":"Production","deployment_branch_policy":{"protected_branches":true,"custom_branch_policies":false},"protection_rules":[]}""");
        host.Runner.On("gh", "secret list --repo contoso/shop --env Production", 0, "DATABASE_PASSWORD\n");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("pipeline", "--check"), host.Output);
    }

    [TestMethod]
    public async Task WithoutATerminal_Pipeline_Should_NeedYesBeforeItChangesASetting()
    {
        using var host = Repository();
        Workflow(host, "ci.yml", "on: push\njobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - run: echo hi\n");
        host.Runner.On("gh", "api repos/contoso/shop --jq", 0, "private\nall\n");
        host.Runner.On("gh", "api repos/contoso/shop/actions/permissions/workflow --jq", 0, "read\nfalse\n");

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("pipeline"));

        StringAssert.Contains(host.FlatOutput, "--yes");
        Assert.IsFalse(host.Runner.Calls.Any(c => c.Arguments.Contains("PATCH") || c.Arguments.Contains("PUT")));
    }

    [TestMethod]
    public async Task Pipeline_Should_RefuseARepositoryWithoutGitHubWorkflows()
    {
        using var host = Repository();

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("pipeline"));
    }

    [TestMethod]
    public async Task TheScan_Should_FindTheEnvironmentsWhoseJobsReadEverySecret()
    {
        using var host = new TestHost();
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    env:\n      SECRETS: ${{ toJSON( secrets ) }}\n    steps:\n      - run: echo\n  build:\n    runs-on: ubuntu-latest\n    environment: Test\n    steps:\n      - run: echo ${{ secrets.TOKEN }}\n");
        Workflow(host, "staging.yml", "on: push\nenv:\n  SECRETS: ${{ toJSON(secrets) }}\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Staging\n    steps:\n      - run: echo\n");

        var scan = await new GitHubWorkflows(host.WorkingDirectory).ScanAsync(CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "Production", "Staging" }, scan.SettingsEnvironments.ToArray(), "A workflow's own env reads them for each of its jobs.");
        CollectionAssert.AreEqual(new[] { "Production", "Staging", "Test" }, scan.Environments.ToArray(), "An environment that only reads every secret is still one the workflows deploy to.");
    }

    [TestMethod]
    public async Task Check_Should_ListPushAndSignInWithAppleAsOptional()
    {
        using var host = Repository();
        PushAndSignInProject(host);
        host.Runner.On("gh", "secret list --repo contoso/shop --env Production", 0, "DATABASE_PASSWORD\nSERVERWEB__ADSPUSHAPNS__P8PRIVATEKEY\n");

        Assert.AreEqual(CliApp.ExitOk, await host.RunAsync("pipeline", "--check"), host.Output);

        StringAssert.Matches(host.FlatOutput, new System.Text.RegularExpressions.Regex("SERVERAPI__ADSPUSHFIREBASE__PRIVATEKEY not set, optional"));
        StringAssert.Matches(host.FlatOutput, new System.Text.RegularExpressions.Regex("GOOGLE_SERVICES_JSON_FILE_BASE64 not set, optional"));
        StringAssert.Matches(host.FlatOutput, new System.Text.RegularExpressions.Regex("SERVERAPI__ADSPUSHAPNS__P8PRIVATEKEY set"), "A SERVERWEB__ secret is the same setting with an integrated api.");
        StringAssert.Matches(host.FlatOutput, new System.Text.RegularExpressions.Regex("SERVERAPI__AUTHENTICATION__APPLE__PRIVATEKEY not set, optional"));
    }

    [TestMethod]
    public async Task Pipeline_Should_StorePushAndSignInWithApplesSecretsFromTheirFiles()
    {
        using var host = Repository();
        PushAndSignInProject(host);
        host.Runner.On("gh", "secret list --repo contoso/shop --env Production", 0, "DATABASE_PASSWORD\n");
        host.Runner.On("gh", "variable get APP_ID", 0, "com.contoso.shop\n");
        host.Runner.On("gh", "variable get SERVER_API_ADDRESS", 1, "variable SERVER_API_ADDRESS was not found");
        host.Runner.On("gh", "variable get SERVER_ADDRESS", 0, "https://shop.contoso.com/\n");

        var serviceAccount = Path.Combine(host.Root, "contoso-shop-1a2b3c.json");
        File.WriteAllText(serviceAccount, new System.Text.Json.Nodes.JsonObject
        {
            ["type"] = "service_account",
            ["project_id"] = "contoso-shop",
            ["private_key_id"] = "1a2b3c",
            ["private_key"] = "-----BEGIN PRIVATE KEY-----\nMIIEvQIBADANBg\n-----END PRIVATE KEY-----\n",
            ["client_email"] = "firebase-adminsdk@contoso-shop.iam.gserviceaccount.com",
            ["client_id"] = "1234567890",
            ["client_x509_cert_url"] = "https://www.googleapis.com/robot/v1/metadata/x509/firebase-adminsdk%40contoso-shop.iam.gserviceaccount.com"
        }.ToJsonString());
        var googleServices = Path.Combine(host.Root, "google-services.json");
        File.WriteAllText(googleServices, """{"project_info":{"project_id":"contoso-shop"},"client":[{"client_info":{"android_client_info":{"package_name":"com.contoso.shop.test"}}}]}""");
        var apns = AppleKey(host, "AuthKey_ABCDE12345.p8");
        var signInWithApple = AppleKey(host, "AuthKey_FGHIJ67890.p8");

        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes", "--firebase-service-account", serviceAccount, "--google-services-json", googleServices,
            "--apns-key", apns, "--sign-in-with-apple-key", signInWithApple, "--apple-services-id", "com.contoso.shop.signin", "--apple-team-id", "TEAM123456"), host.Output);

        var stored = Stored(host);
        Assert.AreEqual("contoso-shop", stored["SERVERAPI__ADSPUSHFIREBASE__PROJECTID"]);
        Assert.AreEqual("1a2b3c", stored["SERVERAPI__ADSPUSHFIREBASE__PRIVATEKEYID"]);
        Assert.AreEqual(@"-----BEGIN PRIVATE KEY-----\nMIIEvQIBADANBg\n-----END PRIVATE KEY-----\n", stored["SERVERAPI__ADSPUSHFIREBASE__PRIVATEKEY"], "The deployment refuses a line break, and the server reads \\n.");
        Assert.AreEqual("firebase-adminsdk@contoso-shop.iam.gserviceaccount.com", stored["SERVERAPI__ADSPUSHFIREBASE__CLIENTEMAIL"]);
        Assert.AreEqual("1234567890", stored["SERVERAPI__ADSPUSHFIREBASE__CLIENTID"]);
        StringAssert.StartsWith(stored["SERVERAPI__ADSPUSHFIREBASE__CLIENTX509CERTURL"], "https://www.googleapis.com/robot/");
        CollectionAssert.AreEqual(File.ReadAllBytes(googleServices), Convert.FromBase64String(stored[PipelineSetup.GoogleServicesJson]));

        Assert.AreEqual(Body(apns), stored["SERVERAPI__ADSPUSHAPNS__P8PRIVATEKEY"]);
        Assert.AreEqual("ABCDE12345", stored["SERVERAPI__ADSPUSHAPNS__P8PRIVATEKEYID"]);
        Assert.AreEqual("TEAM123456", stored["SERVERAPI__ADSPUSHAPNS__TEAMID"]);

        Assert.AreEqual("com.contoso.shop.signin", stored["SERVERAPI__AUTHENTICATION__APPLE__CLIENTID"]);
        Assert.AreEqual("FGHIJ67890", stored["SERVERAPI__AUTHENTICATION__APPLE__KEYID"]);
        Assert.AreEqual("TEAM123456", stored["SERVERAPI__AUTHENTICATION__APPLE__TEAMID"]);
        Assert.AreEqual(Body(signInWithApple), stored["SERVERAPI__AUTHENTICATION__APPLE__PRIVATEKEY"]);

        Assert.IsTrue(stored.Where(s => s.Key.Contains("__", StringComparison.Ordinal)).All(s => s.Value.Contains('\n', StringComparison.Ordinal) is false && s.Value.Contains('\'', StringComparison.Ordinal) is false), "The deployment refuses a line break or a single quote in a setting.");
        Assert.IsTrue(host.Runner.Calls.All(c => stored.Values.All(v => c.Arguments.Any(a => a.Contains(v, StringComparison.Ordinal)) is false)), "a secret was passed on a command line");
        StringAssert.Contains(host.FlatOutput, "no Android app for com.contoso.shop");
        StringAssert.Contains(host.FlatOutput, "https://shop.contoso.com/signin-apple");
    }

    [TestMethod]
    public async Task Pipeline_Should_AskForTheKeysAndOfferTheAppIdPrefixAsTheTeamId()
    {
        var prompter = new ScriptedPrompter();
        using var host = Repository(prompter);
        PushAndSignInProject(host);
        host.Runner.On("gh", "secret list --repo contoso/shop --env Production", 0, "DATABASE_PASSWORD\nSERVERWEB__AUTHENTICATION__APPLE__PRIVATEKEY\n");
        host.Runner.On("gh", "variable get APP_ID", 0, "com.contoso.shop\n");
        var association = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "src", "Client", "Shop.Client.Web", "wwwroot", ".well-known")).FullName;
        File.WriteAllText(Path.Combine(association, "apple-app-site-association.json"), """{"applinks":{"details":[{"appID":"TEAM654321.com.contoso.shop","paths":["*"]}]}}""");
        var apns = AppleKey(host, "AuthKey_ABCDE12345.p8");
        prompter.On("iOS push", apns);

        Assert.AreEqual(0, await new PipelineSetup(host.Services, new PipelineOptions([], false, false, false)).RunAsync(CancellationToken.None), host.Output);

        var stored = Stored(host);
        CollectionAssert.AreEquivalent(new[] { "SERVERAPI__ADSPUSHAPNS__P8PRIVATEKEY", "SERVERAPI__ADSPUSHAPNS__P8PRIVATEKEYID", "SERVERAPI__ADSPUSHAPNS__TEAMID" }, stored.Keys.ToArray(), host.Output);
        Assert.AreEqual("TEAM654321", stored["SERVERAPI__ADSPUSHAPNS__TEAMID"]);
        Assert.IsNotNull(prompter.Find("Firebase service account"));
        Assert.IsNotNull(prompter.Find("google-services.json"));
        Assert.IsNull(prompter.Find("Sign in with Apple"), "It's set, as SERVERWEB__AUTHENTICATION__APPLE__PRIVATEKEY.");
        CollectionAssert.AreEqual(new[] { "TEAM654321" }, prompter.Find("team id")!.Preselected.ToArray(), "An old team's App ID prefix isn't its team id, so it's only offered.");
    }

    [TestMethod]
    public async Task Pipeline_Should_RefuseAFileThatIsNoAppleKey()
    {
        using var host = Repository();
        PushAndSignInProject(host);
        var notAKey = Path.Combine(host.Root, "AuthKey_ABCDE12345.p8");
        File.WriteAllText(notAKey, "-----BEGIN PRIVATE KEY-----\nbm90IGEga2V5\n-----END PRIVATE KEY-----\n");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("pipeline", "--yes", "--apns-key", notAKey, "--apple-team-id", "TEAM123456"), host.Output);

        Assert.IsFalse(Stored(host).Keys.Any(k => k.Contains("ADSPUSHAPNS", StringComparison.Ordinal)), host.Output);
    }

    /// <summary>A bit Boilerplate project whose server has push notifications and Sign in with Apple, deployed as the template's CD does.</summary>
    internal static void PushAndSignInProject(TestHost host)
    {
        Workflow(host, "cd.yml", "on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo ${{ secrets.DATABASE_PASSWORD }} ${{ secrets.GOOGLE_SERVICES_JSON_FILE_BASE64 }}\n        env:\n          SECRETS: ${{ toJSON(secrets) }}\n");
        File.WriteAllText(Path.Combine(host.WorkingDirectory, "Shop.slnx"), "<Solution />");
        var api = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, "src", "Server", "Shop.Server.Api")).FullName;
        File.WriteAllText(Path.Combine(api, "appsettings.json"), """
            {
                "AdsPushAPNS": { "P8PrivateKey": null },
                "AdsPushFirebase": { "PrivateKey": null },
                "Authentication": { "Apple": { "ClientId": null } }
            }
            """);
    }

    private static string AppleKey(TestHost host, string name)
    {
        using var key = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        var path = Path.Combine(host.Root, name);
        File.WriteAllText(path, key.ExportPkcs8PrivateKeyPem().ReplaceLineEndings("\r\n"));
        return path;
    }

    private static string Body(string p8) => string.Concat(File.ReadAllLines(p8).Where(l => l.StartsWith("-----", StringComparison.Ordinal) is false));

    internal static TestHost Repository(IPrompter? prompter = null)
    {
        var host = new TestHost(prompter: prompter);
        host.Runner.Executables["gh"] = "gh";
        host.Runner.Executables["git"] = "git";
        host.Runner.On("git", "rev-parse --show-toplevel", 0, host.WorkingDirectory);
        host.Runner.On("gh", "repo view", 0, "contoso/shop\n");
        host.Runner.On("gh", "secret list", 0, "");
        return host;
    }

    private static void SettingsOn(TestHost host)
    {
        host.Runner.On("gh", "api repos/contoso/shop --jq", 0, "private\ncollaborators_only\n");
        host.Runner.On("gh", "api repos/contoso/shop/actions/permissions/workflow --jq", 0, "read\nfalse\n");
    }

    internal static void Workflow(TestHost host, string name, string content)
    {
        var folder = Directory.CreateDirectory(Path.Combine(host.WorkingDirectory, ".github", "workflows")).FullName;
        File.WriteAllText(Path.Combine(folder, name), content);
    }

    private static Dictionary<string, string> Stored(TestHost host) => host.Runner.Calls
        .Where(c => c.Arguments is ["secret", "set", ..])
        .ToDictionary(c => c.Arguments[2], c => c.StandardInput!);

    private static string TemplateDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && Directory.Exists(Path.Combine(directory.FullName, "src", "Boilerplate", "Bit.Boilerplate", ".github", "workflows")) is false)
        {
            directory = directory.Parent;
        }

        Assert.IsNotNull(directory);
        return Path.Combine(directory.FullName, "src", "Boilerplate", "Bit.Boilerplate");
    }
}
