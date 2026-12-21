namespace Boilerplate.Workbench.Components.Boards;

/// <summary>
/// A picture on a board, such as a screenshot: a click shows it large over the page, where the reader zooms and pans it
/// and Escape closes it (BoardFrame's BitImageViewer), never in a new tab. Inside a BoardFrame.
/// </summary>
public partial class BoardImage
{
    [CascadingParameter] private BoardFrame? Frame { get; set; }

    /// <summary>The picture's address, such as images/boards/{board id}/{name}.png under the Workbench's wwwroot.</summary>
    [Parameter, EditorRequired] public string Src { get; set; } = default!;

    /// <summary>What it shows, which also names it large.</summary>
    [Parameter, EditorRequired] public string Alt { get; set; } = default!;

    /// <summary>
    /// The shape of its frame on the board, such as 412/720 for a phone's screen, so pictures in a row line up; the
    /// picture fills it, cut at its <see cref="Position"/>. None shows the whole picture in its own shape.
    /// </summary>
    [Parameter] public string? AspectRatio { get; set; }

    /// <summary>The part kept where <see cref="AspectRatio"/> cuts it, as a CSS object-position, such as bottom.</summary>
    [Parameter] public string Position { get; set; } = "top";

    /// <summary>A line or two under it.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private BitImageFit? Fit => AspectRatio is null ? null : BitImageFit.Cover;

    private void View() => Frame?.View(Src, Alt);
}
