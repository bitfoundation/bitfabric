using System.CommandLine;
using Bit.Cli.Infrastructure;
using Bit.Cli.Telemetry;

namespace Bit.Cli.Commands;

public static class AboutCommand
{
    /// <summary>The one workflow that builds the releases, so an attestation of another one doesn't pass.</summary>
    private const string ReleaseWorkflow = "bitfoundation/bitfabric/.github/workflows/cd-release.yml";

    public static Command Create(Func<CliServices> services)
    {
        var command = new Command("about", "Show where this build of bit comes from, how to verify it, and what a bug report needs.");

        command.SetAction(async (_, cancellationToken) =>
        {
            await WriteAsync(services(), cancellationToken);
            return CliApp.ExitOk;
        });

        return command;
    }

    public static async Task WriteAsync(CliServices cli, CancellationToken cancellationToken, HttpMessageHandler? http = null)
    {
        void Row(string name, string value) => cli.Console.UnwrappedLine($"{name,-14}{value}");

        Row("Version", BuildInfo.Commit is null ? BuildInfo.Version : $"{BuildInfo.Version} (commit {BuildInfo.ShortCommit})");
        Row("Source", $"{BuildInfo.SourceUrl}  (source-available, FCL-1.0-MIT)");
        Row("Built by", BuildInfo.RunUrl is { } runUrl ? $"GitHub Actions {runUrl}" : "a local build, not GitHub Actions");
        Row("Package", BuildInfo.PackageUrl);

        var assemblyPath = typeof(BuildInfo).Assembly.Location;

        if (OperatingSystem.IsWindows())
        {
            var signature = Provenance.WindowsSignature(assemblyPath);
            Row("Signature", signature.State switch
            {
                SignatureState.Valid => $"bit.dll is signed by {signature.Signer}, and Windows checked the signature",
                SignatureState.Unsigned => BuildInfo.IsOfficialBuild ? "bit.dll isn't signed" : "bit.dll isn't signed, as a local build",
                _ => "Windows doesn't accept bit.dll's signature: the file was changed after it was signed, or this computer doesn't trust the certificate"
            });
        }

        Row("Runs on", $".NET {Environment.Version} on {OsName(cli.Environment.Os)} {Environment.OSVersion.Version} ({cli.Environment.Architecture.ToString().ToLowerInvariant()})");
        Row("Installed as", CliTelemetry.InstallMethod() switch { "tool" => ".NET global tool", "tool-path" => ".NET tool installed with --tool-path", "dnx" => "dnx (not installed)", _ => "a local build" });

        var decision = TelemetryDecision.Resolve(cli.Environment, cli.Settings, BuildInfo.CanSendTelemetry, cli.Environment.CurrentDirectory);
        Row("Telemetry", $"{TelemetryDecision.Name(decision.Level)} ({decision.Reason}){(decision.CanSend ? "" : ", this build has no telemetry endpoint")}");
        Row("Logs", cli.Environment.LogsDirectory);

        if (BuildInfo.IsOfficialBuild)
        {
            using var handler = http is null ? new HttpClientHandler() : null;
            Row("Attestation", await cli.Console.RunWithStatusAsync("Looking for its attestation", _ => Provenance.FindAttestationAsync(http ?? handler!, assemblyPath, cancellationToken)) switch
            {
                AttestationState.Found => "GitHub has a build attestation for this exact bit.dll in bitfoundation/bitfabric",
                AttestationState.Missing => "GitHub has no attestation for this bit.dll, so it isn't the file a release built",
                _ => "GitHub didn't say whether it has one for this bit.dll"
            });
            Row("Verify", $"gh attestation verify {ProcessSpec.Quote(assemblyPath)} --repo bitfoundation/bitfabric --signer-workflow {ReleaseWorkflow}");
        }

        cli.Console.UnwrappedLine("");
        cli.Console.Text("Everything bit installs or changes is listed before it runs, and a step that fails prints the command it used.");
    }

    public static string OsName(HostOs os) => os switch
    {
        HostOs.Windows => "Windows",
        HostOs.MacOS => "macOS",
        _ => "Linux"
    };
}
