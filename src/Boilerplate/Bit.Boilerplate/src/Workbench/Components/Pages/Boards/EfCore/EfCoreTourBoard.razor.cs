//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.EfCore;

/// <summary>
/// How the project uses Entity Framework Core, as a guided tour (the doc-boards skill): the whole topic in stops, each one idea
/// in a few lines of text, its code and a visual where it helps, with a check on what the reader would do, then the guide on
/// one screen.
/// </summary>
public partial class EfCoreTourBoard
{
    private static readonly EfCoreStop[] Stops = EfCoreTourFacts.Stops;

    private static readonly (string IconName, string Text)[] Recap =
    [
        (BitIconName.Database, "AppDbContext has a DbSet per table and finds every configuration by itself."),
        (BitIconName.Product, "An entity lives in its feature's folder and never leaves the server; the client gets its DTO."),
        (BitIconName.History, "A long Version on every entity that's updated, and its DTO, so no save is lost."),
        (BitIconName.Unknown, "string? with [Required], a nullable \"one\" side, a \"many\" side set to []."),
        (BitIconName.Settings, "Indexes, keys and seed rows go in the entity's configuration class."),
        (BitIconName.Sync, $"bit migration add <Name> after each model change; it's applied {EfCoreFacts.AppliedWhen}.")
    ];

    private static readonly Dictionary<string, string> RailLabels = new()
    {
        ["context"] = "AppDbContext",
        ["entities"] = "Entities",
        ["version"] = "Version",
        ["nulls"] = "Nullability",
        ["configuration"] = "Configurations",
        ["migrations"] = "Migrations",
        ["deployed"] = "Deploying",
        ["offline"] = "Offline database"
    };

    [AutoInject] private EfCoreBoardsStore store = default!;

    private ElementReference rail;
    private readonly ElementReference[] railItems = new ElementReference[Stops.Length];
    private bool scrollToRail;

    private int Current => Math.Clamp(store.TourStop, 0, Stops.Length - 1);

    private EfCoreStop Stop => Stops[Current];

    private int Answered => Stops.Count(stop => store.AnswerOf(KeyOf(stop)) is not null);

    private BoardNumber[] Numbers =>
    [
        new($"{Stops.Length}", "stops, each one idea"),
        new($"{Answered}/{Stops.Length}", "checks answered")
    ];

    private static string KeyOf(EfCoreStop stop) => stop.Check.Id;

    protected override void OnInitialized()
    {
        Subscribe(store);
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
        store.GoToStop(stop);
    }

    private void StartOver()
    {
        store.StartOver();
        GoTo(0);
    }
}
