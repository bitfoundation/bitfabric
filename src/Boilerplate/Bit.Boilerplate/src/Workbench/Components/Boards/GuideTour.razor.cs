namespace Boilerplate.Workbench.Components.Boards;

/// <summary>
/// A guide board (the doc-boards skill, WorkbenchBoardKind.Guide) as a guided tour: a rail of its stops, each one idea in a few
/// lines of text, its code and a visual where it helps, with a check on what the reader would do, then the guide on one screen.
/// A guide's board is this component with its facts: its stops, its recap and its sources. Where the reader is and what they
/// answered is kept per guide in GuideStore, under the board's catalog id.
/// </summary>
public partial class GuideTour
{
    [AutoInject] private GuideStore store = default!;

    /// <summary>The board as the catalog has it; its id keeps this guide's place and answers apart from the others'.</summary>
    [CascadingParameter] private WorkbenchBoard? Board { get; set; }

    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    /// <summary>What the reader will be able to do once through it, in one line.</summary>
    [Parameter, EditorRequired] public string Lead { get; set; } = default!;

    [Parameter] public string IconName { get; set; } = BitIconName.Lightbulb;

    /// <summary>The theme color the guide is drawn in: primary, secondary, tertiary, info, success or warning.</summary>
    [Parameter] public string Tone { get; set; } = "primary";

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    [Parameter, EditorRequired] public GuideStop[] Stops { get; set; } = [];

    /// <summary>The guide on one screen, a line per idea to keep.</summary>
    [Parameter, EditorRequired] public GuideRecap[] Recap { get; set; } = [];

    /// <summary>The files and commands it shows.</summary>
    [Parameter, EditorRequired] public BoardSource[] Sources { get; set; } = [];

    [Parameter] public string SourcesTitle { get; set; } = "The code it shows";

    /// <summary>Draws a <see cref="GuideVisual"/> of the guide's own from its kind; a guide with no visuals leaves it out.</summary>
    [Parameter] public RenderFragment<string>? Visual { get; set; }

    private ElementReference rail;
    private ElementReference[] railItems = [];
    private bool scrollToRail;

    private string Guide => Board?.Id ?? Title;

    private int Current => Math.Clamp(store.StopOf(Guide), 0, Stops.Length - 1);

    private GuideStop Stop => Stops[Current];

    private int Answered => Stops.Count(stop => store.AnswerOf(Guide, stop.Check.Id) is not null);

    /// <summary>The guide read after this one, or Start here, which lists them all, after the last.</summary>
    private WorkbenchBoard? NextGuide
    {
        get
        {
            var guides = WorkbenchBoardCatalog.Groups.FirstOrDefault(group => group.Kind is WorkbenchBoardKind.Guide).Boards ?? [];
            var at = guides.FindIndex(guide => guide.Id == Board?.Id);
            return at < 0 ? null : guides[(at + 1) % guides.Count];
        }
    }

    private BoardNumber[] Numbers =>
    [
        new($"{Stops.Length}", "stops, each one idea"),
        new($"{Answered}/{Stops.Length}", "checks answered")
    ];

    protected override void OnInitialized()
    {
        Subscribe(store);
    }

    protected override void OnParametersSet()
    {
        if (railItems.Length != Stops.Length)
        {
            railItems = new ElementReference[Stops.Length];
        }

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (scrollToRail is false) return;
        scrollToRail = false;
        // On a phone the rail is one row that scrolls sideways: bring the stop into it first, then the rail to the top.
        await railItems[Current].ScrollIntoView(new ScrollIntoViewOptions { Block = ScrollLogicalPosition.Nearest, Inline = ScrollLogicalPosition.Center });
        await rail.ScrollIntoView(new ScrollIntoViewOptions { Behavior = ScrollBehavior.Smooth, Block = ScrollLogicalPosition.Start });
    }

    // Back and Next sit at the stop's foot, so the next stop starts from the rail, not from where the last one ended.
    private void GoTo(int stop)
    {
        scrollToRail = true;
        store.GoToStop(Guide, stop);
    }
}
