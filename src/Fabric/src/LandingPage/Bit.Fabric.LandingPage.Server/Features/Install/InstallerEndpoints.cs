using Microsoft.Extensions.Options;

namespace Bit.Fabric.LandingPage.Server.Features.Install;

/// <summary>
/// The one-line installers the project wizard gives (bitfabric-internal/specs/getting-started.md): /install.ps1 for
/// Windows, run as
/// <c>powershell -c "irm https://bitfabric.co/install.ps1 -TimeoutSec 30 | iex; bit new ..."</c> from PowerShell or Command Prompt, and
/// /install.sh for macOS and Linux, run as
/// <c>curl -fsSL --max-time 30 https://bitfabric.co/install.sh | bash -s -- new ...</c>. Each installs Microsoft's .NET SDK and bit CLI for
/// the visitor's user, and bit new then does the rest. They are plain text, so the wizard's "Read the installer before you
/// run it" opens them in the browser as they are.
/// </summary>
public static class InstallerEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapInstallers()
        {
            var options = app.Services.GetRequiredService<IOptions<LandingServerSettings>>().Value.Install;

            // The settings go into the scripts once, at startup; InstallOptions allows only a version's characters in them
            var powerShell = Read("install.ps1", options);
            // A bash script with a carriage return at its line ends fails on its first line, whatever the checkout did to the file
            var shell = Read("install.sh", options).ReplaceLineEndings("\n");

            // Built once in memory, and kept for an hour
            app.MapGet("/install.ps1", [LandingResponseCache(SharedMaxAge = 3600)] () => Results.Text(powerShell, "text/plain; charset=utf-8"))
                .CacheOutput(LandingOutputCaches.ResponseCache)
                .ExcludeFromDescription();

            app.MapGet("/install.sh", [LandingResponseCache(SharedMaxAge = 3600)] () => Results.Text(shell, "text/plain; charset=utf-8"))
                .CacheOutput(LandingOutputCaches.ResponseCache)
                .ExcludeFromDescription();

            // The version the line that installs bit CLI from nuget.org names, for the pages once they run in the browser
            // (See ClientBitCliInstallVersion); no content when nuget.org can't tell just now
            app.MapGet($"/{ClientBitCliInstallVersion.Path}", [LandingResponseCache(SharedMaxAge = 600)] async (IBitCliInstallVersion installVersion, CancellationToken cancellationToken)
                => await installVersion.Get(cancellationToken) is { } version ? Results.Text(version, "text/plain; charset=utf-8") : Results.NoContent())
                .CacheOutput(LandingOutputCaches.ResponseCache)
                .ExcludeFromDescription();

            return app;
        }
    }

    private static string Read(string name, InstallOptions options)
    {
        using var stream = typeof(InstallerEndpoints).Assembly.GetManifestResourceStream($"Installers/{name}")
            ?? throw new InvalidOperationException($"The installer {name} isn't embedded in the landing page's server.");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd()
            .Replace("{{SdkChannel}}", options.SdkChannel, StringComparison.Ordinal)
            .Replace("{{BitCliVersions}}", string.Join(' ', BitCliVersions(options)), StringComparison.Ordinal);
    }

    /// <summary>
    /// The bit CLI versions the scripts try, newest first: the one the settings pin, or the newest of bit Fabric's release
    /// notes (bitfabric-internal/specs/home-page.md, "The release notes"), which list only the versions a project may move to.
    /// The scripts pass over one nuget.org doesn't have yet, such as a release whose notes came first.
    /// </summary>
    public static IReadOnlyList<string> BitCliVersions(InstallOptions options)
        => options.BitCliVersion is { Length: > 0 } pinned ? [pinned] : [.. LandingReleases.All.Take(MaxVersionsTried).Select(release => release.Version)];

    /// <summary>How many of the newest listed versions the scripts try before they give up.</summary>
    public const int MaxVersionsTried = 3;
}
