using System.Text.RegularExpressions;

namespace Boilerplate.Workbench.Components.Boards;

/// <summary>
/// A guide board's text, where it needs words: short paragraphs, lists, callouts, code, tables and the guide's visuals, with `code` in a line
/// shown as code and [a link](https://...) as a link.
/// </summary>
public partial class GuideProse
{
    [Parameter, EditorRequired] public GuidePart[] Parts { get; set; } = [];

    /// <summary>Draws a <see cref="GuideVisual"/> from its kind.</summary>
    [Parameter] public RenderFragment<string>? Visual { get; set; }

    /// <summary>Smaller code, for text beside other content.</summary>
    [Parameter] public bool Compact { get; set; }

    private static RenderFragment Inline(string text) => builder =>
    {
        var seq = 0;

        foreach (var token in InlineTokens().Split(text))
        {
            if (token.Length == 0)
                continue;

            if (token.StartsWith('`') && token.EndsWith('`') && token.Length > 1)
            {
                builder.OpenElement(seq++, "code");
                builder.AddAttribute(seq++, "class", "prose-code");
                builder.AddContent(seq++, token[1..^1]);
                builder.CloseElement();
            }
            else if (LinkToken().Match(token) is { Success: true } link)
            {
                builder.OpenElement(seq++, "a");
                builder.AddAttribute(seq++, "href", link.Groups[2].Value);
                builder.AddAttribute(seq++, "target", "_blank");
                builder.AddAttribute(seq++, "rel", "noopener");
                builder.AddContent(seq++, link.Groups[1].Value);
                builder.CloseElement();
            }
            else
            {
                builder.AddContent(seq++, token);
            }
        }
    };

    [GeneratedRegex(@"(`[^`]+`|\[[^\]]+\]\([^)]+\))")]
    private static partial Regex InlineTokens();

    [GeneratedRegex(@"^\[([^\]]+)\]\(([^)]+)\)$")]
    private static partial Regex LinkToken();
}
