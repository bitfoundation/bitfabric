using System.Text.Json;
using Bit.Fabric.Client.Core.Infrastructure.Services.Contracts;
using Bit.Fabric.Server.Shared.Features.ReleaseNotes;
using Microsoft.Extensions.Options;

namespace Bit.Fabric.Server.Web.Infrastructure.Services;

/// <summary>
/// The web server's <see cref="IBitCliInstallVersion"/>: the version <c>Install:BitCliVersion</c> pins, as the installers
/// take, or else the newest version bit Fabric's release notes list that nuget.org's index of bit.cli has. A version whose
/// notes came first, before its packages, is passed over for the next, and one the notes leave out is never named. nuget.org
/// is asked again every <see cref="Fresh"/>; when it doesn't answer, the line names no version, and it is asked again after
/// <see cref="Retry"/>.
/// </summary>
public partial class ServerBitCliInstallVersion(IHttpClientFactory httpClientFactory, IOptions<ServerWebSettings> settings, TimeProvider timeProvider, ILogger<ServerBitCliInstallVersion> logger) : IBitCliInstallVersion
{
    public const string HttpClientName = "nuget.org";

    /// <summary>nuget.org's list of every version of bit.cli, in its package content API.</summary>
    public static readonly Uri IndexUrl = new("https://api.nuget.org/v3-flatcontainer/bit.cli/index.json");

    public static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan Retry = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim asking = new(1, 1);

    private (string? Version, DateTimeOffset Until)? known;

    /// <summary>The versions the release notes list, newest first.</summary>
    public IReadOnlyList<string> Listed { get; init; } = [.. ReleaseNotesCatalog.All.Select(notes => notes.Version)];

    public async Task<string?> Get(CancellationToken cancellationToken)
    {
        if (settings.Value.Install.BitCliVersion is { Length: > 0 } pinned)
            return pinned;

        if (known is { } fresh && fresh.Until > timeProvider.GetUtcNow())
            return fresh.Version;

        await asking.WaitAsync(cancellationToken);

        try
        {
            if (known is { } meanwhile && meanwhile.Until > timeProvider.GetUtcNow())
                return meanwhile.Version;

            var onNuGet = await AskNuGet(cancellationToken);
            var version = onNuGet is null ? null : Listed.FirstOrDefault(onNuGet.Contains);

            known = (version, timeProvider.GetUtcNow() + (onNuGet is null ? Retry : Fresh));

            return version;
        }
        finally
        {
            asking.Release();
        }
    }

    private async Task<HashSet<string>?> AskNuGet(CancellationToken cancellationToken)
    {
        try
        {
            using var http = httpClientFactory.CreateClient(HttpClientName);
            http.Timeout = TimeSpan.FromSeconds(5);

            using var index = JsonDocument.Parse(await http.GetStringAsync(IndexUrl, cancellationToken));

            return new(index.RootElement.GetProperty("versions").EnumerateArray().Select(version => version.GetString()).OfType<string>(), StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException && cancellationToken.IsCancellationRequested is false)
        {
            LogNuGetUnanswered(logger, IndexUrl, exp.Message);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "nuget.org didn't list bit.cli's versions at {IndexUrl}: {Reason}. The line that installs bit CLI names no version for now.")]
    private static partial void LogNuGetUnanswered(ILogger logger, Uri indexUrl, string reason);
}
