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

    /// <summary>The extension bit's package carries; the tests point it elsewhere.</summary>
    public string Vsix { get; init; } = Path.Combine(AppContext.BaseDirectory, "vscode", "bit.vsix");

    public bool HasVsix => File.Exists(Vsix);

    /// <summary>The version of the bundled extension, read from the package.json inside it.</summary>
    public string? BundledVersion
    {
        get
        {
            try
            {
                using var vsix = System.IO.Compression.ZipFile.OpenRead(Vsix);
                using var manifest = vsix.GetEntry("extension/package.json")?.Open();

                return manifest is null ? null : System.Text.Json.JsonDocument.Parse(manifest).RootElement.GetProperty("version").GetString();
            }
            catch (Exception exp) when (exp is IOException or InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    /// <summary>Null when it was installed and current already; otherwise what happened.</summary>
    public async Task<StepResult?> InstallAsync(Ide code, CancellationToken cancellationToken)
    {
        if (HasVsix is false)
            return null;

        var listed = await cli.Runner.RunAsync(new ProcessSpec { FileName = code.Executable, Arguments = ["--list-extensions", "--show-versions"], Timeout = TimeSpan.FromMinutes(2) }, cancellationToken);
        var installed = listed.OutputLines.Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith(ExtensionId + "@", StringComparison.OrdinalIgnoreCase))?[(ExtensionId.Length + 1)..];

        if (installed is not null && (BundledVersion is null || IsAtLeast(installed, BundledVersion)))
            return null;

        var spec = new ProcessSpec { FileName = code.Executable, Arguments = ["--install-extension", Vsix, "--force"], Timeout = TimeSpan.FromMinutes(5) };
        var result = await cli.Runner.RunAsync(spec, cancellationToken);

        return result.Succeeded
            ? StepResult.Succeeded($"Installed bit's VS Code extension", installed is null ? null : $"{installed} → {BundledVersion}")
            : StepResult.Warning("Couldn't install bit's VS Code extension", DiagnosticCodesLine(result.Output), spec.CommandLine);
    }

    private static string? DiagnosticCodesLine(string output) => Telemetry.DiagnosticCodes.FirstErrorLine(output);

    public static bool IsAtLeast(string installed, string bundled)
        => Version.TryParse(installed.Split('-')[0], out var a) && Version.TryParse(bundled.Split('-')[0], out var b) && a >= b;
}
