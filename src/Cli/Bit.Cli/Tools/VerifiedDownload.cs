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
    /// <summary>How long a download may go without receiving anything before it's given up; a slow one goes on as long as it moves.</summary>
    private static readonly TimeSpan StallTimeout = TimeSpan.FromMinutes(1);

    /// <param name="progress">Told how much has come in so far: once the download starts, and whenever another megabyte has.</param>
    public static async Task<byte[]> GetAsync(HttpMessageHandler handler, string url, string sha256, string release, CancellationToken cancellationToken, Action<DownloadProgress>? progress = null)
    {
        using var http = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromMinutes(5) };
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("bit-cli", BuildInfo.Version));

        // The stall timeout covers the wait for the response's headers too, not only its body.
        using var stalled = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        stalled.CancelAfter(StallTimeout);
        HttpResponseMessage answered;

        try
        {
            answered = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stalled.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested is false)
        {
            throw new TimeoutException($"{url} didn't answer for {StallTimeout.TotalSeconds:0} seconds.");
        }

        using var response = answered;
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength;
        using var content = total is { } length and <= int.MaxValue ? new MemoryStream((int)length) : new MemoryStream();
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        var buffer = new byte[81920];
        var reported = -1L;

        progress?.Invoke(new(0, total));

        try
        {
            while (true)
            {
                stalled.CancelAfter(StallTimeout);
                var read = await body.ReadAsync(buffer, stalled.Token);

                if (read == 0)
                    break;

                content.Write(buffer, 0, read);

                if (content.Length / Megabyte != reported)
                {
                    reported = content.Length / Megabyte;
                    progress?.Invoke(new(content.Length, total));
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested is false)
        {
            throw new TimeoutException($"{url} sent nothing for {StallTimeout.TotalSeconds:0} seconds, after {new DownloadProgress(content.Length, total)}.");
        }

        var bytes = content.ToArray();

        if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != sha256)
            throw new InvalidDataException($"{url} isn't the file {release} released: its SHA-256 differs.");

        return bytes;
    }

    internal const long Megabyte = 1024 * 1024;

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

        foreach (var version in Directory.GetParent(executable)!.Parent!.EnumerateDirectories().Where(version => version.Name != Path.GetFileName(Path.GetDirectoryName(executable))))
        {
            try
            {
                version.Delete(recursive: true);
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}

/// <summary>How much of a download has come in, of the size its server gave, if it gave one.</summary>
public sealed record DownloadProgress(long Received, long? Total)
{
    public long ReceivedMegabytes => Received / VerifiedDownload.Megabyte;

    public long? TotalMegabytes => Total is { } total ? (total + VerifiedDownload.Megabyte - 1) / VerifiedDownload.Megabyte : null;

    public int? Percent => Total is { } total and > 0 ? (int)(Received * 100 / total) : null;

    public override string ToString() => TotalMegabytes is { } total ? $"{ReceivedMegabytes} of {total} MB" : $"{ReceivedMegabytes} MB";
}
