namespace Boilerplate.Workbench.Components.Boards;

/// <summary>
/// A few lines of the project's code on a board, with the file they come from and the lines that matter lit while the rest
/// fade, so the reader's eye lands on what the block is about. Keep it short: an excerpt, not the file.
/// </summary>
public partial class BoardCode
{
    /// <summary>The code, its lines split on new lines; leading and trailing blank lines are dropped.</summary>
    [Parameter, EditorRequired] public string Code { get; set; } = "";

    /// <summary>The file it comes from, relative to the project's root.</summary>
    [Parameter] public string? File { get; set; }

    /// <summary>The lines to light, from 1; none lights them all.</summary>
    [Parameter] public int[] Highlight { get; set; } = [];

    /// <summary>A smaller type, for code beside other content.</summary>
    [Parameter] public bool Compact { get; set; }

    private string[] Lines => Code.Replace("\r\n", "\n").Trim('\n').Split('\n');
}
