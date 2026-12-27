using System.Text.RegularExpressions;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>
/// /llms-full.txt as a page (bitfabric-internal/specs/home-page.md, "The AI evaluation", 2026-11-29): every page of the site,
/// word for word as the visitor's AI reads it, laid out for the visitor, each page under its title and address. Rendered on
/// the server alone, as a plain page without the app, from the same text the file serves, so the two can't differ.
/// </summary>
public partial class LlmsFullPage
{
    [AutoInject] private ISiteText siteText = default!;

    private LlmsFullPart[] parts = [];

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        if (await siteText.LlmsFull(CurrentCancellationToken) is { } text)
        {
            parts = Parts(text);
        }
        else
        {
            PageCompleteness.MarkIncomplete();
        }
    }

    /// <summary>This page's own address, which an in-page link needs under the host page's base address of "/".</summary>
    private string Here => new Uri(NavigationManager.Uri).AbsolutePath;

    /// <summary>
    /// Each page the file holds: its front matter's title, description and address, then its Markdown up to the rule that
    /// comes before the next page (See PageMarkdown.All and ToMarkdown). The file's own head is this page's lead.
    /// </summary>
    public static LlmsFullPart[] Parts(string text)
    {
        text = text.ReplaceLineEndings("\n");
        var matches = FrontMatter().Matches(text);

        return [.. matches.Select((match, i) =>
        {
            var start = match.Index + match.Length;
            var end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
            var body = text[start..end].TrimEnd();

            if (body.EndsWith("\n---", StringComparison.Ordinal))
            {
                body = body[..^4].TrimEnd();
            }

            var url = match.Groups["url"].Value;
            return new LlmsFullPart($"page-{i + 1}", Unquote(match.Groups["title"].Value), Unquote(match.Groups["description"].Value), url, body.Trim());
        })];
    }

    /// <summary>A front matter value as PageMarkdown writes it: in double quotes, with its quotes and backslashes escaped.</summary>
    private static string Unquote(string value) => value.Replace("\\\"", "\"", StringComparison.Ordinal).Replace("\\\\", "\\", StringComparison.Ordinal);

    [GeneratedRegex("^---\\n(?:title: \"(?<title>(?:[^\"\\\\]|\\\\.)*)\"\\n)?(?:description: \"(?<description>(?:[^\"\\\\]|\\\\.)*)\"\\n)?url: (?<url>\\S+)\\n---$", RegexOptions.Multiline)]
    private static partial Regex FrontMatter();
}

/// <summary>One page of /llms-full.txt: an id to link to, its title, description and address, and its Markdown.</summary>
public record LlmsFullPart(string Id, string Title, string Description, string Url, string Markdown);
