namespace Boilerplate.Workbench.Components.Pages.Boards.EfCore;

/// <summary>
/// A check on an Entity Framework Core guide board: a question on what the reader would do, and its options. A pick shows
/// the right one and, when it was another, why the pick was a misconception; the reader can pick again. Nothing is scored.
/// </summary>
public partial class EfCoreCheckCard
{
    [AutoInject] private EfCoreBoardsStore store = default!;

    [Parameter, EditorRequired] public EfCoreCheck Check { get; set; } = default!;

    /// <summary>What the answer is kept under: the board's own prefix and the check's id.</summary>
    [Parameter, EditorRequired] public string Key { get; set; } = default!;

    [Parameter] public string Kicker { get; set; } = "Check yourself";

    private string? Picked => store.AnswerOf(Key);

    protected override void OnInitialized()
    {
        Subscribe(store);
    }
}
