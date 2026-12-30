// [mirror] the AI chat's floating button - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Components/Layout/LandingAssistantButton.razor.cs
using Bit.Fabric.Client.Core.Components.Layout.AiChat;

namespace Bit.Fabric.Client.Core.Components.Layout;

/// <summary>
/// The AI chat's floating button, a small dot display: a speech bubble, a ripple while an answer is on its way, and during
/// a voice call the voices and the call's time. Drawn in SVG and moved by CSS alone, so it shows before the app starts.
/// </summary>
public partial class AppAiChatButton
{
    private const int Rows = 9;

    /// <summary>Six columns of the voice, with an empty one on each side.</summary>
    private const int TimeStartColumn = 8;

    private static readonly string[] speechBubble =
    [
        ".........",
        ".#######.",
        ".#######.",
        ".#.#.#.#.",
        ".#######.",
        ".#######.",
        "....##...",
        "....#....",
        "........."
    ];

    /// <summary>Each digit's five rows, three dots a row as bits.</summary>
    private static readonly int[][] digits =
    [
        [7, 5, 5, 5, 7], [2, 6, 2, 2, 7], [7, 1, 7, 4, 7], [7, 1, 7, 1, 7], [5, 5, 7, 1, 1],
        [7, 4, 7, 1, 7], [7, 4, 7, 5, 7], [7, 1, 1, 1, 1], [7, 5, 7, 5, 7], [7, 5, 7, 1, 7]
    ];

    private static readonly string bubbleDots = Dots(Rows, (x, y) => speechBubble[y][x] is '#');

    /// <summary>The dots by their distance from the center, which the ripple lights one after another; the rounded corners cut the last ones.</summary>
    private static readonly string[] rippleRings = [.. Enumerable.Range(0, 6).Select(ring => Dots(Rows, (x, y) => (int)Math.Round(double.Hypot(x - 4, y - 4)) == ring))];


    [Parameter] public AppAiChatStatus Status { get; set; } = new();
    [Parameter] public EventCallback OnClick { get; set; }


    /// <summary>What the display shows, in words: a screen reader and a tooltip have nothing else of it.</summary>
    private string Label
    {
        get
        {
            if (Status.IsInVoiceCall) return Localizer[nameof(AppStrings.AiChatPanelBackToVoiceCall)];

            string label = Localizer[nameof(AppStrings.AiChatPanelTitle)];

            if (Status.NeedsAnswer) return $"{label}: {Localizer[nameof(AppStrings.AiChatApprovalWaiting)]}";

            return Status.IsAnswering ? $"{label}: {Localizer[nameof(AppStrings.AiChatInProgress)]}" : label;
        }
    }

    private string CallTime => $"{(int)Status.VoiceCallTime!.Value.TotalMinutes}:{Status.VoiceCallTime.Value.Seconds:00}";

    private int CallColumns => TimeStartColumn + CallTime.Sum(ColumnsOf);

    /// <summary>A digit or a colon, with the empty column after it.</summary>
    private static int ColumnsOf(char character) => character is ':' ? 2 : 4;

    private string CallTimeDots()
    {
        HashSet<(int, int)> lit = [];
        var column = TimeStartColumn;

        foreach (var character in CallTime)
        {
            if (character is ':')
            {
                lit.UnionWith([(column, 3), (column, 5)]);
            }
            else
            {
                for (var row = 0; row < 5; row++)
                {
                    for (var bit = 0; bit < 3; bit++)
                    {
                        if ((digits[character - '0'][row] >> (2 - bit) & 1) is 1) lit.Add((column + bit, row + 2));
                    }
                }
            }

            column += ColumnsOf(character);
        }

        return Dots(CallColumns, (x, y) => lit.Contains((x, y)));
    }

    /// <summary>A path whose round line caps are the dots, ten units apart, so a whole display is one element.</summary>
    private static string Dots(int columns, Func<int, int, bool> isLit)
    {
        return string.Concat(from y in Enumerable.Range(0, Rows)
                             from x in Enumerable.Range(0, columns)
                             where isLit(x, y)
                             select $"M{x * 10} {y * 10}h.1");
    }

    /// <summary>A line a row, which the stylesheet dashes into its dots.</summary>
    private static string UnlitDots(int columns)
    {
        return string.Concat(Enumerable.Range(0, Rows).Select(y => $"M0 {y * 10}h{(columns - 1) * 10}.1"));
    }
}
