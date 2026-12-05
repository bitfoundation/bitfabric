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
        foreach (var token in InlineTokens().Split(text))
        {
            if (token.Length == 0)
                continue;

            builder.OpenRegion(0);

            if (token.StartsWith('`') && token.EndsWith('`') && token.Length > 1)
            {
                builder.OpenElement(1, "code");
                builder.AddAttribute(2, "class", "prose-code");
                builder.AddContent(3, token[1..^1]);
                builder.CloseElement();
            }
            else if (LinkToken().Match(token) is { Success: true } link)
            {
                builder.OpenElement(4, "a");
                builder.AddAttribute(5, "href", link.Groups[2].Value);
                builder.AddAttribute(6, "target", "_blank");
                builder.AddAttribute(7, "rel", "noopener");
                builder.AddContent(8, link.Groups[1].Value);
                builder.CloseElement();
            }
            else
            {
                builder.AddContent(9, token);
            }

            builder.CloseRegion();
        }
    };

    [GeneratedRegex(@"(`[^`]+`|\[[^\]]+\]\([^)]+\))")]
    private static partial Regex InlineTokens();

    [GeneratedRegex(@"^\[([^\]]+)\]\(([^)]+)\)$")]
    private static partial Regex LinkToken();
}
