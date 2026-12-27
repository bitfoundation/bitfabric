using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Caching.Memory;

namespace Bit.Fabric.LandingPage.Server.Features.Seo;

/// <summary>
/// Every public page as clean Markdown for AI agents and the assistant (bitfabric-internal/specs/home-page.md, "The AI
/// evaluation"): the page's English address is requested from this host itself, so the copy is exactly what the page
/// pre-renders, then only the page's own content is kept - not the header, the navigation panel, the bottom bar, buttons,
/// icons or anything marked <c>data-md="skip"</c>, like a mock app screen - and written as Markdown. A new page gets its copy
/// with no code of its own. Each copy is kept an hour; the CDN keeps it longer.
/// </summary>
public partial class PageMarkdown(IServer server, IHttpClientFactory httpClientFactory, IMemoryCache cache, TimeProvider timeProvider, ILogger<PageMarkdown> logger)
{
    public const string HttpClientName = nameof(PageMarkdown);

    /// <summary>
    /// Who asks a page for its copy. A page made without something it should show, such as the release notes while the api
    /// doesn't answer, answers it 503 (See LandingResponseCachePolicy), so no copy is made of it. Pages must not stream: what
    /// comes after the html is applied only by the scripts.
    /// </summary>
    public const string UserAgent = "bitFabric-PageMarkdown/1.0";

    /// <summary>
    /// The address a page's copy is served at, as plain text every browser shows and every AI's web fetch reads:
    /// <c>/features.txt</c>, and <c>/index.txt</c> for the home page.
    /// </summary>
    public static string MarkdownUrl(string page) => page is "/" ? "/index.txt" : $"{page}.txt";

    /// <summary>
    /// What drops out of a page before it is written as Markdown: the controls, the pictures without words, what is marked to
    /// skip, and the "(opens in a new tab)" BitLink adds for a screen reader (the test reads every copy for it, should the
    /// library's class change).
    /// </summary>
    private const string Skipped = "script, style, noscript, template, iframe, svg, canvas, video, audio, button, input, select, textarea, nav, dialog, img:not([alt]), img[alt=''], [aria-hidden='true'], [data-md='skip'], [role='dialog'], .bit-lnk-hnt";

    private static readonly HtmlParser parser = new();

    private readonly SemaphoreSlim allPages = new(1, 1);

    private static readonly ReverseMarkdown.Converter converter = new(new ReverseMarkdown.Config
    {
        GithubFlavored = true,
        Formatting = { RemoveComments = true, ListBulletChar = '-' },
        Links = { SmartHref = true },
        Tags = { Unknown = ReverseMarkdown.Config.UnknownTagsOption.Bypass }
    });

    /// <summary>
    /// The page's copy, with its links on <paramref name="origin"/>; null when the page can't be read. It is made and kept
    /// once per page on this host's own address, whatever address it is asked for on, and that address is replaced with
    /// <paramref name="origin"/> as it is served: the page itself may write its own address in its text, as the home page's
    /// prompt does.
    /// </summary>
    public async Task<string?> Of(string page, Uri origin, CancellationToken cancellationToken)
    {
        var own = OwnAddress();

        var markdown = await cache.GetOrCreateAsync($"PageMarkdown:{page}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);

            var path = page is "/" ? "/en-US/" : $"/en-US{page}";

            try
            {
                using var client = httpClientFactory.CreateClient(HttpClientName);
                client.BaseAddress = own;

                using var response = await client.GetAsync(path, cancellationToken);

                if (response.IsSuccessStatusCode is false)
                {
                    logger.LogWarning("The Markdown copy of {Page} couldn't read the page: {StatusCode}.", page, (int)response.StatusCode);
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
                    return null;
                }

                var html = await response.Content.ReadAsStringAsync(cancellationToken);

                return ToMarkdown(html, new Uri(own, path));
            }
            catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException && cancellationToken.IsCancellationRequested is false)
            {
                logger.LogWarning(exp, "The Markdown copy of {Page} couldn't read the page.", page);
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
                return null;
            }
        });

        return markdown?.Replace(own.GetLeftPart(UriPartial.Authority), origin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The pages <c>/llms-full.txt</c> starts with: the home page, which says what bit Fabric is, then the ones a customer's
    /// AI weighs it by - the price, the company and its data, and the terms - so an AI that reads only the start of a long
    /// file still reads them.
    /// </summary>
    public static readonly string[] FirstPages = [LandingRoutes.Home, LandingRoutes.Pricing, LandingRoutes.Trust, LandingRoutes.Terms];

    /// <summary>
    /// The pages <c>/llms-full.txt</c> ends with: the ones for starting a project once the visitor has decided - its questions,
    /// setting it up on another computer and bit CLI - whose commands and options would otherwise come before what bit Fabric
    /// is for, and make an AI reading it take bit Fabric for a developer's tool.
    /// </summary>
    public static readonly string[] LastPages = [LandingRoutes.NewProject, LandingRoutes.SetupProject, LandingRoutes.Cli];

    /// <summary>
    /// Pages whose copy only <c>/llms-full.txt</c> leaves out, each of them another page again: /contents is the home page as
    /// it was, every band of it again, and /privacy-policy is /terms under another address. Their own copies keep them.
    /// </summary>
    public static readonly string[] RepeatedPages = [LandingRoutes.Contents, LandingRoutes.PrivacyPolicy];

    /// <summary>
    /// Pages about something other than bit Fabric, which an AI weighing bit Fabric doesn't need and <c>/llms-full.txt</c> leaves
    /// out to stay under its size: /feature-audit, a free skill for any project. Their own copies keep them, and llms.txt lists them.
    /// </summary>
    public static readonly string[] ApartPages = [LandingRoutes.FeatureAudit];

    /// <summary>The notes of each version older than the newest stable release. Their own copies keep them, and llms.txt lists them.</summary>
    public static readonly string[] OlderReleasePages = [.. LandingReleases.All
        .Where(release => LandingReleases.VersionComparer.Instance.Compare(release.Version, LandingReleases.Latest.Version) < 0)
        .Select(release => LandingRoutes.Release(release.Version))];

    /// <summary>The pages <c>/llms-full.txt</c> leaves out: <see cref="RepeatedPages"/>, <see cref="ApartPages"/> and <see cref="OlderReleasePages"/>.</summary>
    public static readonly string[] LeftOutPages = [.. RepeatedPages, .. ApartPages, .. OlderReleasePages];

    /// <summary>
    /// Every public page's copy, one after another, for <c>/llms-full.txt</c> and the assistant: <see cref="FirstPages"/>
    /// first, then the sitemap's order, then <see cref="LastPages"/>, each under its address, without <see cref="LeftOutPages"/>
    /// and with each part several pages share once (<see cref="WithoutRepeats"/>). Null when a page can't be read, so an
    /// incomplete site is never served or cached. One request makes them at a time; the others wait and find them in the cache.
    /// Its head names bit Fabric's public MCP server at <paramref name="publicMcp"/>, which an evaluating AI asks first
    /// (See <see cref="EvaluationBrief.PublicMcpLine"/>), and ends with the day it was made (See <see cref="EvaluationBrief.MadeOnLine"/>).
    /// </summary>
    public async Task<string?> All(IEnumerable<string> pages, Uri origin, string publicMcp, CancellationToken cancellationToken)
    {
        await allPages.WaitAsync(cancellationToken);

        try
        {
            var text = new StringBuilder();
            text.Append("# bit Fabric: every page of bitfabric.co\n\n");
            text.Append("> Each public page of the site as Markdown, in English, one after another under its address, apart from Feature Audit, a free skill for any project, which has its own copy at feature-audit.txt, and the notes of the versions before the newest stable one, which llms.txt lists. A part several pages share is given once, where it first appears. The site's index is llms.txt.\n");
            text.Append(">\n> ").Append(EvaluationBrief.PublicMcpLine(publicMcp)).Append('\n');
            text.Append(">\n> ").Append(EvaluationBrief.MadeOnLine(timeProvider.GetUtcNow())).Append('\n');

            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (var page in pages.Where(page => LeftOutPages.Contains(page) is false)
                                      .OrderBy(Rank))
            {
                if (await Of(page, origin, cancellationToken) is not { Length: > 0 } markdown)
                    return null;

                text.Append("\n\n---\n\n");
                text.Append(WithoutRepeats(markdown, seen));
            }

            return text.ToString();
        }
        finally
        {
            allPages.Release();
        }
    }

    /// <summary>The shortest block <see cref="WithoutRepeats"/> drops when it repeats: below it, a word or a link that only reads in its place.</summary>
    public const int MinRepeatLength = 25;

    /// <summary>
    /// A page's Markdown without the blocks a page before it already had, so a part several pages share - the call to start,
    /// what every agent can do, the plans - is read once, where it first appears, and the whole site stays small enough for an
    /// AI's web fetch to read in one go. A heading goes with the block under it, so a question never loses its answer, nor an
    /// answer its question. A list is one block, kept or left out whole: an item's last line and the next item's heading have
    /// no empty line between them, so a list cut at its empty lines lost an item's words and the next item's heading where they
    /// repeated, and an agent page's cost read the server's price under bit Fabric's name (bitfoundation/bitfabric#262).
    /// A block repeats when its words do, whatever Markdown marks them as and whichever of its page's sources it cites, like
    /// the release stories on the home page and on /new; so does a block of nothing but links given before, like each agent
    /// page's links to the others. The page's title and address, its first block, always stay,
    /// and so does a short block, unless it sits between two that go: a price between its heading and its list would read
    /// as the price of what comes before them.
    /// </summary>
    public static string WithoutRepeats(string markdown, HashSet<string> seen)
    {
        var blocks = markdown.Split("\n\n");
        var units = new List<string> { blocks[0] };

        for (var i = 1; i < blocks.Length; i++)
        {
            var unit = blocks[i];
            while (i + 1 < blocks.Length && (IsHeading(blocks[i]) || GoesOnWithList(blocks[i], blocks[i + 1])))
            {
                unit += "\n\n" + blocks[++i];
            }

            units.Add(unit);
        }

        // Kept, left out, or null for a short block, which goes the way of the blocks around it.
        var kept = new bool?[units.Count];
        kept[0] = true;

        for (var i = 1; i < units.Count; i++)
        {
            var unit = units[i].Trim();
            if (unit.Length < MinRepeatLength)
                continue;

            var links = Link().Matches(unit).Select(link => link.Value).ToArray();
            var givenLinks = links.Length > 0 && IsLinksOnly(unit) && links.All(seen.Contains);

            kept[i] = seen.Add(Words(unit)) && givenLinks is false;
            seen.UnionWith(links);
        }

        for (var i = 1; i < units.Count; i++)
        {
            if (kept[i] is not null)
                continue;

            var end = i;
            while (end < units.Count && kept[end] is null) end++;

            var between = kept[i - 1] is false && end < units.Count && kept[end] is false;
            for (; i < end; i++) kept[i] = between is false;
            i--;
        }

        // A list keeps its heading, such as an agent page's Sources, when only the words between them repeat
        for (var i = 1; i < units.Count - 1; i++)
        {
            if (kept[i] is false && kept[i + 1] is true && IsHeading(units[i]) && IsListLine(units[i + 1]))
            {
                units[i] = units[i].Split("\n\n")[0];
                kept[i] = true;
            }
        }

        return string.Join("\n\n", units.Where((_, i) => kept[i] is true));
    }

    /// <summary>A block's words, without what Markdown marks them as or the page's source numbers they cite (^1^).</summary>
    private static string Words(string unit)
        => Spaces().Replace(LineMarks().Replace(SourceNumber().Replace(unit, string.Empty), string.Empty).Replace("**", string.Empty, StringComparison.Ordinal), " ").Trim();

    /// <summary>Whether a block, apart from its headings, is one run of links and nothing else.</summary>
    private static bool IsLinksOnly(string unit)
    {
        var words = unit.Split("\n\n").Where(block => IsHeading(block) is false).ToArray();
        return words.Length is 1 && Link().Replace(words[0], string.Empty).Trim(' ', '\n', '-', '*') is { Length: 0 };
    }

    private static bool IsHeading(string block)
    {
        var line = block.Trim();
        return line.StartsWith('#')
            || line.StartsWith("- #", StringComparison.Ordinal)
            || (line.StartsWith("**", StringComparison.Ordinal) && line.EndsWith("**", StringComparison.Ordinal) && line.Contains('\n') is false);
    }

    /// <summary>
    /// Whether <paramref name="next"/> goes on with a list <paramref name="block"/> ends in: an item's own line, indented under
    /// it, or the list's next item.
    /// </summary>
    private static bool GoesOnWithList(string block, string next) => IsListLine(block[(block.LastIndexOf('\n') + 1)..]) && IsListLine(next);

    /// <summary>A list's item, as ReverseMarkdown writes it (- or 1.), or a line indented under one.</summary>
    private static bool IsListLine(string line) => line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith(' ') || ListNumber().IsMatch(line);

    /// <summary>Where a page goes in <c>/llms-full.txt</c>: <see cref="FirstPages"/> in their order, every other page in the sitemap's, then <see cref="LastPages"/>.</summary>
    private static int Rank(string page) => Array.IndexOf(FirstPages, page) is var first and >= 0 ? first
        : Array.IndexOf(LastPages, page) is var last and >= 0 ? FirstPages.Length + 1 + last
        : FirstPages.Length;

    /// <summary>A pre-rendered page's own content as Markdown, under a front matter with its title, description and address.</summary>
    public static string ToMarkdown(string html, Uri pageUrl)
    {
        var document = parser.ParseDocument(html);

        var title = document.Title?.Trim();
        var description = document.QuerySelector("meta[name='description']")?.GetAttribute("content")?.Trim();

        // The page's own content: the app's shell puts the page in main's .body, beside the header and the navigation panel.
        var content = document.QuerySelector("main .body") ?? document.QuerySelector("main") ?? document.Body;

        if (content is null)
            return string.Empty;

        // What only a screen reader hears beside a control, like "Copy the link to this section", says nothing about the page:
        // the library's hidden AriaDescription, whose id ends in -dsc. A description everyone sees, like a switch's line on
        // what it does, stays.
        var descriptions = content.QuerySelectorAll("[aria-describedby]")
                                  .SelectMany(described => described.GetAttribute("aria-describedby")!.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                                  .Where(id => id.EndsWith("-dsc", StringComparison.Ordinal))
                                  .ToHashSet();

        // A question of an accordion, like the home page's FAQ, is the title inside its header's button, which goes with the
        // other buttons below: it is kept as a line of its own above its answer.
        foreach (var header in content.QuerySelectorAll("button.bit-acd-hdr").ToArray())
        {
            if (header.QuerySelector(".bit-acd-ttl")?.TextContent.Trim() is not { Length: > 0 } question)
                continue;

            var line = document.CreateElement("p");
            line.InnerHtml = $"<strong>{System.Net.WebUtility.HtmlEncode(question)}</strong>";
            header.Replace(line);
        }

        // A switch says whether it is on, as a reader of the page sees it, like the cost calculator's optional items. Once: the
        // library's switch keeps a hidden checkbox beside it, which no reader of the page sees.
        foreach (var toggle in content.QuerySelectorAll("input[type='checkbox']:not([aria-hidden='true']), [role='switch'], [role='checkbox']").ToArray())
        {
            var on = toggle.HasAttribute("checked") || toggle.GetAttribute("aria-checked") is "true";
            toggle.Replace(document.CreateTextNode(on ? " (on) " : " (off) "));
        }

        foreach (var skipped in content.QuerySelectorAll(Skipped).Concat(content.QuerySelectorAll("[id]").Where(element => descriptions.Contains(element.Id!))).ToArray())
        {
            skipped.Remove();
        }

        foreach (var link in content.QuerySelectorAll("a").ToArray())
        {
            var href = link.GetAttribute("href");

            // A link that leads nowhere on its own - a script, a section of this same page, an email to nobody yet - keeps its words.
            if (string.IsNullOrWhiteSpace(href) || href.StartsWith('#') || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
                || href.StartsWith("mailto:?", StringComparison.OrdinalIgnoreCase)
                || Uri.TryCreate(pageUrl, href, out var absolute) is false
                || (string.IsNullOrEmpty(absolute.Fragment) is false && absolute.GetLeftPart(UriPartial.Path) == pageUrl.GetLeftPart(UriPartial.Path)))
            {
                link.Replace([.. link.ChildNodes]);
                continue;
            }

            link.SetAttribute("href", absolute.ToString());

            // A link that shows its own address, like a source's, is written as that address alone.
            if (absolute.Scheme is "http" or "https" && link.TextContent.Trim() == absolute.ToString()[(absolute.Scheme.Length + 3)..].TrimEnd('/'))
                link.TextContent = absolute.ToString();
        }

        foreach (var image in content.QuerySelectorAll("img[src]").ToArray())
        {
            if (Uri.TryCreate(pageUrl, image.GetAttribute("src"), out var absolute))
                image.SetAttribute("src", absolute.ToString());
        }

        // A list of facts, like the company's name and address, becomes a list of "term: value" lines, which Markdown has.
        foreach (var list in content.QuerySelectorAll("dl").ToArray())
        {
            var items = document.CreateElement("ul");

            foreach (var term in list.QuerySelectorAll("dt"))
            {
                var item = document.CreateElement("li");
                item.InnerHtml = $"<strong>{term.InnerHtml}</strong>: {string.Join(", ", NextValues(term).Select(value => value.InnerHtml))}";
                items.AppendChild(item);
            }

            list.Replace(items);
        }

        // A browser draws a quotation's marks, which the page's text doesn't have
        foreach (var quote in content.QuerySelectorAll("q").ToArray())
        {
            quote.Replace(document.CreateTextNode($" “{quote.TextContent.Trim()}”"));
        }

        // Words in spans side by side, like a choice's label, its badge and its line, read as one run: a space keeps them apart.
        foreach (var span in content.QuerySelectorAll("span").ToArray())
        {
            if (span.NextElementSibling is not null && span.NextSibling == span.NextElementSibling)
                span.After(document.CreateTextNode(" "));

            if (span.PreviousSibling is { NodeType: NodeType.Text } text && text.TextContent.Length > 0 && char.IsWhiteSpace(text.TextContent[^1]) is false)
                span.Before(document.CreateTextNode(" "));
        }

        // So do a price, a name or a small label right before other words, like the cost calculator's "€5" before its server's
        // spec, or an item's name before "Optional": without the space they ran together as "€52GB RAM". A link too, like a
        // source's address between its name and the day it was read, which ran into both.
        foreach (var inline in content.QuerySelectorAll("bdi, strong, small, a").ToArray())
        {
            if (inline.NextElementSibling is { LocalName: "span" or "bdi" or "strong" or "small" or "a" } next && inline.NextSibling == next
                && inline.TextContent is { Length: > 0 } words && char.IsWhiteSpace(words[^1]) is false
                && next.TextContent is { Length: > 0 } after && char.IsWhiteSpace(after[0]) is false)
                inline.After(document.CreateTextNode(" "));
        }

        var markdown = converter.Convert(content.InnerHtml);

        var front = new StringBuilder("---\n");
        if (string.IsNullOrEmpty(title) is false) front.Append($"title: {Yaml(title)}\n");
        if (string.IsNullOrEmpty(description) is false) front.Append($"description: {Yaml(description)}\n");
        front.Append($"url: {pageUrl}\n---\n\n");

        return front + Tidy(markdown);
    }

    /// <summary>The values a term of a list of facts has: the dd elements after it, up to the next term.</summary>
    private static IEnumerable<IElement> NextValues(IElement term)
    {
        for (var next = term.NextElementSibling; next is not null && next.LocalName is "dd"; next = next.NextElementSibling)
        {
            yield return next;
        }
    }

    /// <summary>The Markdown with no space at line ends and no more than one empty line in a row.</summary>
    private static string Tidy(string markdown)
    {
        var lines = markdown.ReplaceLineEndings("\n").Split('\n').Select(line => line.TrimEnd());

        return ManyEmptyLines().Replace(string.Join('\n', lines), "\n\n").Trim() + "\n";
    }

    private static string Yaml(string value) => $"\"{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    /// <summary>The address this host listens on, as seen from itself: a wildcard host becomes localhost.</summary>
    private Uri OwnAddress()
    {
        var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];

        var address = addresses.FirstOrDefault(a => a.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) ?? addresses.FirstOrDefault()
            ?? throw new InvalidOperationException("This host listens on no address to read its pages from.");

        return new Uri(WildcardHost().Replace(address, "://localhost"));
    }

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ManyEmptyLines();

    [GeneratedRegex(@"^\d+\. ")]
    private static partial Regex ListNumber();

    [GeneratedRegex(@"\[[^\]]*\]\(\S+?(?: ""[^""]*"")?\)")]
    private static partial Regex Link();

    [GeneratedRegex(@" ?\^\d+\^")]
    private static partial Regex SourceNumber();

    [GeneratedRegex(@"^\s*(?:[-*] |\d+\. )?(?:#+ )?", RegexOptions.Multiline)]
    private static partial Regex LineMarks();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"://(\+|\*|0\.0\.0\.0|\[::\])")]
    private static partial Regex WildcardHost();
}
