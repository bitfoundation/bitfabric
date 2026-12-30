using System.Text.Json.Nodes;

namespace Bit.Fabric.Server.Api.Features.DocsMcp;

/// <summary>The reads of GitHub's api /public-mcp makes, through the DocsMcp http client and with no token.</summary>
internal static class GitHubApi
{
    /// <summary>Bounds the pages followed, so a Link header that never ends can't hold a read.</summary>
    private const int MaxPages = 20;

    /// <summary>Every item of a list, page after page as the Link headers GitHub pages its lists with name them, within half a minute.</summary>
    public static async Task<List<JsonNode>> ReadList(IHttpClientFactory httpClientFactory, string url, CancellationToken cancellationToken)
    {
        var http = httpClientFactory.CreateClient(DocsMcpHttp.ClientName);
        List<JsonNode> items = [];
        string? next = url;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));

        for (var page = 0; next is not null && page < MaxPages; page++)
        {
            (var content, next) = await ReadPage(http, next, timeout.Token);
            items.AddRange(content.AsArray().OfType<JsonNode>());
        }

        return items;
    }

    private static async Task<(JsonNode Content, string? Next)> ReadPage(HttpClient http, string url, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");

        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        return (JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken))!, NextPage(response));
    }

    /// <summary>The address a Link header names for the next page: &lt;url&gt;; rel="next".</summary>
    private static string? NextPage(HttpResponseMessage response)
        => response.Headers.TryGetValues("Link", out var links)
            ? links.SelectMany(link => link.Split(','))
                   .Select(link => link.Split(';', StringSplitOptions.TrimEntries))
                   .Where(parts => parts.Length > 1 && parts.Skip(1).Contains("rel=\"next\""))
                   .Select(parts => parts[0].TrimStart('<').TrimEnd('>'))
                   .FirstOrDefault()
            : null;
}
