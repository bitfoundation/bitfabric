using Bit.Cli.Infrastructure;
using Bit.Cli.Tests.Infrastructure;

namespace Bit.Cli.Tests;

[TestClass]
public class PipelineKeysTests
{
    private const string Certificates = "${{ secrets.APP_CERTIFICATE }} ${{ secrets.APP_CERTIFICATE_RETIRED }}";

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
    public async Task AnEnvironmentThatCouldNotBeRead_Should_KeepItsSecrets()
    {
        using var host = Repository("${{ secrets.DATABASE_PASSWORD }}", out var github);
        github["DATABASE_PASSWORD"] = "in use";
        host.Runner.On("gh", "api repos/contoso/shop/environments/Production --silent", 1, "HTTP 503: Service Unavailable");

        Assert.AreEqual(1, await host.RunAsync("pipeline", "--yes"));

        Assert.AreEqual("in use", github["DATABASE_PASSWORD"]);
        StringAssert.Contains(host.FlatOutput, "HTTP 503");
    }

    private static TestHost Repository(string expressions, out GitHub github, IPrompter? prompter = null)
    {
        var host = PipelineTests.Repository(prompter);
        PipelineTests.Workflow(host, "cd.yml", $"on: push\njobs:\n  deploy:\n    runs-on: ubuntu-latest\n    environment: Production\n    steps:\n      - run: echo {expressions}\n");
        github = new GitHub(host);
        return host;
    }

    /// <summary>GitHub's side of the runs: it keeps the secrets, and refuses the ones in <see cref="Refused"/>.</summary>
    private sealed class GitHub
    {
        public GitHub(TestHost host)
        {
            host.Runner.On("gh", "secret set", spec =>
            {
                if (Refused.Contains(spec.Arguments[2]))
                    return new ProcessResult { ExitCode = 1, Output = "HTTP 500: Internal Server Error" };

                Secrets[(EnvironmentOf(spec), spec.Arguments[2])] = spec.StandardInput!;
                return new ProcessResult { ExitCode = 0 };
            });
            host.Runner.On("gh", "secret list", spec => new ProcessResult { ExitCode = 0, Output = string.Concat(Secrets.Keys.Where(k => k.Environment == EnvironmentOf(spec)).Select(k => $"{k.Name}\n")) });
        }

        public Dictionary<(string? Environment, string Name), string> Secrets { get; } = [];

        public HashSet<string> Refused { get; } = [];

        public string this[string name]
        {
            get => Secrets[("Production", name)];
            set => Secrets[("Production", name)] = value;
        }

        private static string? EnvironmentOf(ProcessSpec spec) => spec.Arguments.SkipWhile(a => a is not "--env").Skip(1).FirstOrDefault();
    }
}
