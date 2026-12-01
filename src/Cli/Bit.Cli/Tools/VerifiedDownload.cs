using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Tools;

/// <summary>
/// Gets a tool bit runs from its release, pinned by version and by the SHA-256 of each file, into bit's own tools folder,
/// such as oasdiff for bit api and cloudflared for bit share.
/// </summary>
internal static class VerifiedDownload
{
    public static async Task<byte[]> GetAsync(HttpMessageHandler handler, string url, string sha256, string release, CancellationToken cancellationToken)
    {
        using var http = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromMinutes(5) };
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("bit-cli", BuildInfo.Version));

        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);

        if (Convert.ToHexStringLower(SHA256.HashData(content)) != sha256)
            throw new InvalidDataException($"{url} isn't the file {release} released: its SHA-256 differs.");

        return content;
    }

    /// <summary>Writes the file of that name in a .tar.gz to <paramref name="destination"/>, and says whether the archive had it.</summary>
    public static async Task<bool> ExtractAsync(byte[] archive, string name, string destination, CancellationToken cancellationToken)
    {
        await using var gzip = new GZipStream(new MemoryStream(archive), CompressionMode.Decompress);
        await using var tar = new TarReader(gzip);

        while (await tar.GetNextEntryAsync(cancellationToken: cancellationToken) is { } entry)
        {
            if (entry.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile && entry.Name == name)
            {
                await entry.ExtractToFileAsync(destination, overwrite: true, cancellationToken);
                return true;
            }
        }

        return false;
    }

    /// <summary>Makes the downloaded file executable and moves it to where bit runs it from, so a download cut short never leaves a file there.</summary>
    public static void Install(string download, string executable)
    {
        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            File.SetUnixFileMode(download, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }

        File.Move(download, executable, overwrite: true);
    }
}
