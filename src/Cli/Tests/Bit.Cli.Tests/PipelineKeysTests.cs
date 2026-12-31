using System.Net;
using Bit.Cli.Infrastructure;
using Bit.Cli.Keys;
using Bit.Cli.Pipelines;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class PipelineKeysTests
{
    private const string Certificates = "${{ secrets.APP_CERTIFICATE }} ${{ secrets.APP_CERTIFICATE_RETIRED }}";

    private const string Android = "${{ secrets.ANDROID_RELEASE_KEYSTORE_FILE_BASE64 }} ${{ secrets.ANDROID_RELEASE_KEYSTORE_PASSWORD }} ${{ secrets.ANDROID_RELEASE_SIGNING_PASSWORD }}";

    [TestMethod]
    [DataRow("APP_CERTIFICATE")]
    [DataRow("APP_CERTIFICATE_RETIRED")]
    public async Task ARotationGitHubRefused_Should_KeepTheCertificateInUse(string refused)
    {
        using var host = Repository(Certificates, out var github);
        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));
        var inUse = github["APP_CERTIFICATE"];

        github.Refused.Add(refused);
        Assert.AreEqual(1, await host.RunAsync("pipeline", "--rotate-certificate", "--yes"));
        Assert.AreEqual(inUse, github["APP_CERTIFICATE"]);

        github.Refused.Clear();
        Assert.AreEqual(0, await host.RunAsync("pipeline", "--rotate-certificate", "--yes"));
        Assert.AreEqual(inUse, github["APP_CERTIFICATE_RETIRED"]);
    }

    [TestMethod]
    public async Task ARotationWithoutACopy_Should_LeaveTheCertificate()
    {
        using var host = Repository(Certificates, out var github);
        github["APP_CERTIFICATE"] = "a colleague's";

        Assert.AreEqual(1, await host.RunAsync("pipeline", "--rotate-certificate", "--yes"));

        Assert.AreEqual("a colleague's", github["APP_CERTIFICATE"]);
        StringAssert.Contains(host.FlatOutput, "bit has no copy of Production's APP_CERTIFICATE");
    }

    [TestMethod]
    public async Task ARotationWithAnOutdatedCopy_Should_LeaveTheCertificate()
    {
        using var host = Repository(Certificates, out var github);
        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));

        github["APP_CERTIFICATE"] = "a colleague's";
        File.SetLastWriteTimeUtc(Path.Combine(Kept(host, "contoso-shop-Production"), "AppCertificate.crt"), DateTime.UtcNow.AddDays(-1));

        Assert.AreEqual(1, await host.RunAsync("pipeline", "--rotate-certificate", "--yes"));
        Assert.AreEqual("a colleague's", github["APP_CERTIFICATE"]);
    }

    [TestMethod]
    [DataRow(-1, false)]
    [DataRow(-100, true)]
    public async Task ASecondRotation_Should_WaitUntilTheRetiredCertificateIsOld(int days, bool replaced)
    {
        using var host = Repository(Certificates, out var github);
        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));
        Assert.AreEqual(0, await host.RunAsync("pipeline", "--rotate-certificate", "--yes"));
        var inUse = github["APP_CERTIFICATE"];
        github.StoredOn[("Production", "APP_CERTIFICATE_RETIRED")] = DateTimeOffset.UtcNow.AddDays(days);

        Assert.AreEqual(replaced ? 0 : 1, await host.RunAsync("pipeline", "--rotate-certificate", "--yes"));

        Assert.AreEqual(replaced, github["APP_CERTIFICATE"] != inUse);
    }

    [TestMethod]
    [DataRow(null, true)]
    [DataRow("missing.pem", false)]
    public async Task TheAnswerToARotationsPemQuestion_Should_DecideWhetherItGoesOn(string? answer, bool replaced)
    {
        using var host = Repository(Certificates, out var github, new ScriptedPrompter().On("Its PEM file", answer ?? ""));
        github["APP_CERTIFICATE"] = "a colleague's";

        Assert.AreEqual(replaced ? 0 : 1, await host.RunAsync("pipeline", "--rotate-certificate"));

        Assert.AreEqual(replaced, github["APP_CERTIFICATE"] is not "a colleague's");
    }

    [TestMethod]
    public async Task ACertificateMadeAgain_Should_KeepTheCopyOfTheOldOne()
    {
        using var host = Repository(Certificates, out var github);
        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));
        var old = github["APP_CERTIFICATE"];

        github.Secrets.Clear();
        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));

        Assert.IsTrue(Directory.GetFiles(Kept(host, "contoso-shop-Production"), "AppCertificate.*.key").Any(key => old.Contains(File.ReadAllText(key), StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task TheAndroidKeysPassword_Should_BeKeptBeforeTheNextQuestion()
    {
        var prompter = new ScriptedPrompter().On("SMTP_CONNECTION_STRING", new Func<string>(() => throw new OperationCanceledException()));
        using var host = Repository($"{Android} ${{{{ secrets.SMTP_CONNECTION_STRING }}}}", out var github, prompter);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => new PipelineSetup(host.Services, new PipelineOptions([], false, false, false)).RunAsync(CancellationToken.None));

        var keystore = Path.Combine(Kept(host, "contoso-shop"), "release.keystore");
        Assert.AreEqual(github["ANDROID_RELEASE_KEYSTORE_PASSWORD"], File.ReadAllText($"{keystore}.password.txt"));
        Assert.AreEqual(github["ANDROID_RELEASE_KEYSTORE_FILE_BASE64"], Convert.ToBase64String(File.ReadAllBytes(keystore)));
    }

    [TestMethod]
    public async Task AnEnvironmentAddedLater_Should_GetTheSameAndroidKey()
    {
        using var host = Repository(Android, out var github);
        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));

        Workflow(host, "staging.yml", "Staging", Android);
        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));

        foreach (var name in new[] { "ANDROID_RELEASE_KEYSTORE_FILE_BASE64", "ANDROID_RELEASE_KEYSTORE_PASSWORD", "ANDROID_RELEASE_SIGNING_PASSWORD" })
        {
            Assert.AreEqual(github[name], github.Secrets[("Staging", name)], name);
        }
    }

    [TestMethod]
    public async Task ThePipeline_Should_StoreTheKeyBitKeysAndroidMade()
    {
        using var host = Repository(Android, out var github);
        Assert.AreEqual(0, await host.RunAsync("keys", "android"));

        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));

        Assert.AreEqual(Convert.ToBase64String(File.ReadAllBytes(Path.Combine(Kept(host, "release"), "release.keystore"))), github["ANDROID_RELEASE_KEYSTORE_FILE_BASE64"]);
    }

    [TestMethod]
    public async Task AKeyAppleRefused_Should_NotBeStored()
    {
        const string bundleIds = "GET /v1/bundleIds?filter[identifier]=com.contoso.shop&limit=200";
        using var apple = new KeysTests.FakeAppStoreConnect();
        var prompter = new ScriptedPrompter();
        using var host = Repository("${{ secrets.APPSTORE_API_KEY_ISSUER_ID }} ${{ secrets.APPSTORE_API_KEY_ID }} ${{ secrets.APPSTORE_API_KEY_PRIVATE_KEY }} ${{ secrets.APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_BASE64 }} ${{ secrets.APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_PASSWORD }}", out var github, prompter);
        host.Runner.On("gh", "variable get", 1, "");
        host.Runner.On("gh", "variable get APP_ID", 0, "com.contoso.shop\n");
        var p8 = Path.Combine(host.Root, "AuthKey_2X9R4HXF34.p8");
        File.WriteAllText(p8, apple.Key.PrivateKey);
        var setup = () => new PipelineSetup(host.Services, new PipelineOptions([], false, false, false), apple).RunAsync(CancellationToken.None);

        prompter.On("Its issuer id", "mistyped").On("Its key id", apple.Key.KeyId).On("Its .p8 file", p8);
        apple.Respond[bundleIds] = (HttpStatusCode.Unauthorized, KeysTests.FakeAppStoreConnect.Error("401", "NOT_AUTHORIZED", "Provide a properly configured and signed bearer token."));
        Assert.AreEqual(1, await setup());
        Assert.IsEmpty(github.Secrets);

        prompter.On("Its issuer id", apple.Key.IssuerId);
        apple.Respond.Remove(bundleIds);
        Assert.AreEqual(0, await setup(), host.Output);
        Assert.AreEqual(apple.Key.IssuerId, github["APPSTORE_API_KEY_ISSUER_ID"]);
        Assert.AreEqual(github["APPSTORE_CODE_SIGNING_CERTIFICATE_FILE_PASSWORD"], File.ReadAllText(Directory.GetFiles(Kept(host, "contoso-shop"), "com.contoso.shop.*.password.txt").Single()));
    }

    [TestMethod]
    public async Task AHalfStoredFirebaseKey_Should_CountAsNotSet()
    {
        using var host = Repository("", out var github);
        PipelineTests.PushAndSignInProject(host);
        var key = Path.Combine(host.Root, "firebase.json");
        File.WriteAllText(key, """{"project_id":"p","private_key_id":"i","private_key":"k","client_email":"e","client_id":"c","client_x509_cert_url":"u"}""");
        github.Refused.Add("SERVERAPI__ADSPUSHFIREBASE__CLIENTX509CERTURL");

        Assert.AreEqual(1, await host.RunAsync("pipeline", "--yes", "--firebase-service-account", key));

        Assert.IsFalse(github.Secrets.ContainsKey(("Production", "SERVERAPI__ADSPUSHFIREBASE__PRIVATEKEY")));
    }

    [TestMethod]
    public async Task AnEnvironmentThatCouldNotBeRead_Should_KeepItsSecrets()
    {
        using var host = Repository("${{ secrets.DATABASE_PASSWORD }}", out var github);
        github["DATABASE_PASSWORD"] = "in use";
        host.Runner.On("gh", "api repos/contoso/shop/environments/Production --silent", 1, "HTTP 503: Service Unavailable");

        Assert.AreEqual(1, await host.RunAsync("pipeline", "--yes"));

        Assert.AreEqual("in use", github["DATABASE_PASSWORD"]);
        StringAssert.Contains(host.FlatOutput, "HTTP 503");
    }

    [TestMethod]
    public async Task AnOrganizationsSecret_Should_CountAsSet()
    {
        using var host = Repository("${{ secrets.DATABASE_PASSWORD }}", out var github);
        host.Runner.On("gh", "api repos/contoso/shop/actions/organization-secrets", 0, "DATABASE_PASSWORD\n");

        Assert.AreEqual(0, await host.RunAsync("pipeline", "--yes"));

        Assert.IsEmpty(github.Secrets);
    }

    [TestMethod]
    public async Task ASecretThatStartsWithAt_Should_NotBePrinted()
    {
        using var host = Repository("${{ secrets.SMTP_CONNECTION_STRING }}", out var github, new ScriptedPrompter().On("SMTP_CONNECTION_STRING", "@S3cretValue"));

        Assert.AreEqual(0, await host.RunAsync("pipeline"));

        Assert.IsEmpty(github.Secrets);
        Assert.IsFalse(host.Output.Contains("S3cretValue", StringComparison.Ordinal));
    }

    private static TestHost Repository(string expressions, out GitHub github, IPrompter? prompter = null)
    {
        var host = PipelineTests.Repository(prompter);
        Workflow(host, "cd.yml", "Production", expressions);
        github = new GitHub(host);
        return host;
    }

    private static void Workflow(TestHost host, string name, string environment, string expressions)
        => PipelineTests.Workflow(host, name, $"on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: {environment}\n    steps:\n      - run: echo {expressions}\n");

    private static string Kept(TestHost host, string folder) => Path.Combine(host.Home, ".bitplatform", "keys", folder);

    /// <summary>GitHub's side of the runs: it keeps the secrets, and refuses the ones in <see cref="Refused"/>.</summary>
    private sealed class GitHub
    {
        public GitHub(TestHost host)
        {
            host.Runner.On("gh", "secret set", spec =>
            {
                if (Refused.Contains(spec.Arguments[2]))
                    return new ProcessResult { ExitCode = 1, Output = "HTTP 500: Internal Server Error" };

                Store((EnvironmentOf(spec), spec.Arguments[2]), spec.StandardInput!);
                return new ProcessResult { ExitCode = 0 };
            });
            host.Runner.On("gh", "secret list", spec => new ProcessResult { ExitCode = 0, Output = string.Concat(Secrets.Keys.Where(k => k.Environment == EnvironmentOf(spec)).Select(k => $"{k.Name} {StoredOn[k]:O}\n")) });
        }

        public Dictionary<(string? Environment, string Name), string> Secrets { get; } = [];

        public Dictionary<(string? Environment, string Name), DateTimeOffset> StoredOn { get; } = [];

        public HashSet<string> Refused { get; } = [];

        public string this[string name]
        {
            get => Secrets[("Production", name)];
            set => Store(("Production", name), value);
        }

        private void Store((string? Environment, string Name) secret, string value) => (Secrets[secret], StoredOn[secret]) = (value, DateTimeOffset.UtcNow);

        private static string? EnvironmentOf(ProcessSpec spec) => spec.Arguments.SkipWhile(a => a is not "--env").Skip(1).FirstOrDefault();
    }
}
