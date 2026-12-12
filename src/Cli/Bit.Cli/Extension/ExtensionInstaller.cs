using Bit.Cli.Infrastructure;
using Bit.Cli.Tools;

namespace Bit.Cli.Extension;

/// <summary>
/// Installs bit's own VS Code extension from the <c>bit.vsix</c> bit's package carries, so the extension is bit's own
/// version until it is on the Marketplace (vscode-extension.md, How it reaches users).
/// </summary>
public sealed class ExtensionInstaller(CliServices cli)
{
    public const string ExtensionId = "bitfoundation.bit";

    public string Vsix => cli.VsCodeExtension;

    public bool HasVsix => File.Exists(Vsix);

    /// <summary>
    /// Null when VS Code has the build bit carries already; otherwise what happened. bit remembers, per VS Code, the build it
    /// last installed there (<c>~/.bitplatform/vscode-extension.json</c>), since the extension's own version doesn't change
    /// with every build of bit.
    /// </summary>
    public async Task<StepResult?> InstallAsync(Ide code, CancellationToken cancellationToken)
    {
        if (HasVsix is false)
            return null;

        var build = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(Vsix, cancellationToken)));
        var listed = await cli.Runner.RunAsync(new ProcessSpec { FileName = code.Executable, Arguments = ["--list-extensions"], Timeout = TimeSpan.FromMinutes(2) }, cancellationToken);
        var installed = listed.OutputLines.Any(l => l.Trim().Equals(ExtensionId, StringComparison.OrdinalIgnoreCase));
        var builds = InstalledBuilds();

        if (installed && builds[code.Executable.ToLowerInvariant()]?.GetValue<string>() == build)
            return null;

        var spec = new ProcessSpec { FileName = code.Executable, Arguments = ["--install-extension", Vsix, "--force"], Timeout = TimeSpan.FromMinutes(5) };
        var result = await cli.Runner.RunAsync(spec, cancellationToken);

        if (result.Succeeded is false)
            return StepResult.Warning("Couldn't install bit's VS Code extension", DiagnosticCodesLine(result.Output), spec.CommandLine);

        builds[code.Executable.ToLowerInvariant()] = build;
        Directory.CreateDirectory(cli.Environment.BitDirectory);
        AtomicFile.WriteAllText(BuildsFile, builds.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));

        return StepResult.Succeeded(installed ? "Updated bit's VS Code extension" : "Installed bit's VS Code extension");
    }

    private string BuildsFile => Path.Combine(cli.Environment.BitDirectory, "vscode-extension.json");

    private System.Text.Json.Nodes.JsonObject InstalledBuilds()
    {
        try
        {
            if (File.Exists(BuildsFile) && System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(BuildsFile)) is System.Text.Json.Nodes.JsonObject builds)
                return builds;
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
        }

        return [];
    }

    private static string? DiagnosticCodesLine(string output) => Telemetry.DiagnosticCodes.FirstErrorLine(output);

}
