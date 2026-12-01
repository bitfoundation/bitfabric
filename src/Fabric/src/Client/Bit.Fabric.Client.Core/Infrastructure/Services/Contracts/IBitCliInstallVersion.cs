using System.Net;
using System.Text.RegularExpressions;

namespace Bit.Fabric.Client.Core.Infrastructure.Services.Contracts;

/// <summary>
/// The bit CLI version the line that installs it from nuget.org names, on the CLI page and the new project page: the newest
/// version bit Fabric's release notes list that nuget.org already has (bitfabric-internal/specs/getting-started.md), as the
/// one-line installers take. Only the web server can tell, from nuget.org; without an answer the line names no version.
/// </summary>
public interface IBitCliInstallVersion
{
    /// <summary>The version, such as 11.0.0-pre-26; null when it can't be told just now.</summary>
    Task<string?> Get(CancellationToken cancellationToken);
}

/// <summary>
/// The pages' <see cref="IBitCliInstallVersion"/> where they run in the browser: the web server's answer at
/// <see cref="Path"/>, asked once. Elsewhere, in the apps and the Workbench, there is no such server, so null.
/// </summary>
public partial class ClientBitCliInstallVersion(NavigationManager navigationManager) : IBitCliInstallVersion
{
    /// <summary>Where the web server answers, relative to the site's root.</summary>
    public const string Path = "install/bit-cli-version";

    private Task<string?>? asked;

    public Task<string?> Get(CancellationToken cancellationToken) => asked ??= Ask();

    private async Task<string?> Ask()
    {
        if (OperatingSystem.IsBrowser() is false)
            return null;

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var response = await http.GetAsync(new Uri(new Uri(navigationManager.BaseUri), Path));

            if (response.StatusCode is not HttpStatusCode.OK)
                return null;

            var version = (await response.Content.ReadAsStringAsync()).Trim();

            return IsVersion(version) ? version : null;
        }
        catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    /// <summary>Only a version's characters go into a line the visitor pastes into a terminal.</summary>
    public static bool IsVersion(string? version) => version is { Length: > 0 and <= 64 } && VersionCharacters().IsMatch(version);

    [GeneratedRegex(@"^[0-9][0-9A-Za-z.\-]*$")]
    private static partial Regex VersionCharacters();
}
