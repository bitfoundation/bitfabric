namespace Boilerplate.Workbench.Components.Boards;

/// <summary>
/// A check on a guide board: a question on what the reader would do, and its options. A pick shows the right one and, when it
/// was another, why the pick was a misconception; the reader can pick again. Nothing is scored.
/// </summary>
public partial class GuideCheckCard
{
    [AutoInject] private GuideStore store = default!;

    /// <summary>The guide's board id, which keeps its answers apart from other guides'.</summary>
    [Parameter, EditorRequired] public string Guide { get; set; } = default!;

    [Parameter, EditorRequired] public GuideCheck Check { get; set; } = default!;

    [Parameter] public string Kicker { get; set; } = "Check yourself";

    private string? Picked => store.AnswerOf(Guide, Check.Id);

    // The marks and colors show whether a pick was right; a screen reader hears it, and why, from this.
    private string? Result => Check.Options.FirstOrDefault(option => option.Id == Picked) switch
    {
        null => null,
        { IsRight: true } picked => $"Right. {picked.Why}",
        var picked => $"Not right. {picked.Why} The right answer: {Right.Text}. {Right.Why}"
    };

    private GuideOption Right => Check.Options.First(option => option.IsRight);

    // Facts write the right option first; a fixed shuffle per question keeps it from always being first, and the same on every visit.
    private IEnumerable<GuideOption> Options => Check.Options.OrderBy(option => Fnv($"{Guide}/{Check.Id}/{option.Id}"));

    private static uint Fnv(string text)
    {
        var hash = 2166136261;
        foreach (var c in text) hash = (hash ^ c) * 16777619;
        return hash;
    }

    protected override void OnInitialized()
    {
        Subscribe(store);
    }
}
