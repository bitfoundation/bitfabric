using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bit.Cli.Licensing;

namespace Bit.Cli.Extension;

/// <summary>
/// What bit Fabric has to tell the people on the bit tab, such as a free offer of an AI's maker: Markdown its team writes
/// on bitfabric.co, translated there into every language of these pages (vscode-extension.md, From bit Fabric). None, or no
/// answer, shows nothing.
/// </summary>
public sealed class ExtensionAnnouncement
{
    public const string Path = "api/v1/Announcement/Current";

    public static readonly TimeSpan Fresh = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<string, (DateTimeOffset At, string? Markdown)> read = new(StringComparer.OrdinalIgnoreCase);

    internal HttpMessageHandler? Http { get; init; }

    internal TimeProvider Clock { get; init; } = TimeProvider.System;

    public async Task<string?> GetAsync(string language, CancellationToken cancellationToken = default)
    {
        if (read.TryGetValue(language, out var last) && Clock.GetUtcNow() - last.At < Fresh)
            return last.Markdown;

        var markdown = await FetchAsync(language, cancellationToken);
        read[language] = (Clock.GetUtcNow(), markdown);
        return markdown;
    }

    private async Task<string?> FetchAsync(string language, CancellationToken cancellationToken)
    {
        try
        {
            using var http = new HttpClient(Http ?? new HttpClientHandler(), disposeHandler: Http is null) { BaseAddress = new Uri(LicenseOptions.ApiAddress), Timeout = TimeSpan.FromSeconds(10) };
            using var response = await http.GetAsync($"{Path}?culture={Uri.EscapeDataString(language)}", cancellationToken);

            if (response.StatusCode is not HttpStatusCode.OK)
                return null;

            var markdown = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken))?["markdown"]?.GetValue<string>();
            return string.IsNullOrWhiteSpace(markdown) ? null : markdown;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}
