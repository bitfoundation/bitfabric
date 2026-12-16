using Bit.Fabric.Client.Core.Infrastructure.Services.Contracts;
using Bit.Fabric.Server.Shared.Features.ReleaseNotes;
using Bit.Fabric.Server.Web;
using Microsoft.Extensions.Options;

namespace Microsoft.AspNetCore.Builder;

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
            var options = app.Services.GetRequiredService<IOptions<ServerWebSettings>>().Value.Install;

            // The settings go into the scripts once, at startup; InstallOptions allows only a version's characters in them
            var powerShell = Read("install.ps1", options);
            // A bash script with a carriage return at its line ends fails on its first line, whatever the checkout did to the file
            var shell = Read("install.sh", options).ReplaceLineEndings("\n");

            // Built once in memory, so only the CDN edge and the browser keep them, for an hour
            app.MapGet("/install.ps1", [AppResponseCache(SharedMaxAge = 3600, SkipOutputCache = true)] () => Results.Text(powerShell, "text/plain; charset=utf-8"))
                .CacheOutput("AppResponseCachePolicy")
                .ExcludeFromDescription();

            app.MapGet("/install.sh", [AppResponseCache(SharedMaxAge = 3600, SkipOutputCache = true)] () => Results.Text(shell, "text/plain; charset=utf-8"))
                .CacheOutput("AppResponseCachePolicy")
                .ExcludeFromDescription();

            // The version the line that installs bit CLI from nuget.org names, for the pages once they run in the browser
            // (See ClientBitCliInstallVersion); no content when nuget.org can't tell just now
            app.MapGet($"/{ClientBitCliInstallVersion.Path}", [AppResponseCache(SharedMaxAge = 600, SkipOutputCache = true)] async (IBitCliInstallVersion installVersion, CancellationToken cancellationToken)
                => await installVersion.Get(cancellationToken) is { } version ? Results.Text(version, "text/plain; charset=utf-8") : Results.NoContent())
                .CacheOutput("AppResponseCachePolicy")
                .ExcludeFromDescription();

            return app;
        }
    }

    private static string Read(string name, InstallOptions options)
    {
        using var stream = typeof(InstallerEndpoints).Assembly.GetManifestResourceStream($"Installers/{name}")
            ?? throw new InvalidOperationException($"The installer {name} isn't embedded in Server.Web.");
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
        => options.BitCliVersion is { Length: > 0 } pinned ? [pinned] : [.. ReleaseNotesCatalog.All.Take(MaxVersionsTried).Select(notes => notes.Version)];

    /// <summary>How many of the newest listed versions the scripts try before they give up.</summary>
    public const int MaxVersionsTried = 3;
}
