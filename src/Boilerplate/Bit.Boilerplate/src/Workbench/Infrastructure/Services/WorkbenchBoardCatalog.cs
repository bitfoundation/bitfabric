[assembly: System.Reflection.Metadata.MetadataUpdateHandler(typeof(Boilerplate.Workbench.Infrastructure.Services.WorkbenchBoardCatalog))]

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// A board: a page an agent builds in the Workbench when something is quicker to see than to read, such as how the project
/// ships or options compared side by side (the boards skill, .github/agents/boards.agent.md). It opens at /boards/{Id} and
/// is listed on /boards, newest first, under its <paramref name="Kind"/>. <paramref name="Updated"/> is the day it was made.
/// <paramref name="Tone"/> colors its card: primary, secondary, tertiary, info, success or warning.
/// </summary>
public sealed record WorkbenchBoard(string Id, string TitleKey, string SummaryKey, string IconName, Type ComponentType, DateOnly Updated, string Tone = "primary", WorkbenchBoardKind Kind = WorkbenchBoardKind.HowItWorks)
{
    /// <summary>
    /// Its versions, in any order: every change to the board adds one, numbered one up from the last, with the day and a
    /// short note on what changed. The board shows its current version, which opens these notes, newest first (BoardVersions),
    /// and its card on /boards shows the version too.
    /// </summary>
    public IReadOnlyList<WorkbenchBoardVersion> Versions { get; init; } = [];

    /// <summary>The current version, the one with the highest number; none for a board that declares no versions.</summary>
    public WorkbenchBoardVersion? Version => Versions.MaxBy(version => version.Number);

    /// <summary>The day it last changed, which orders the list: its current version's, or the day it was made.</summary>
    public DateOnly LastChanged => Version is { Date: var date } && date > Updated ? date : Updated;
}

/// <summary>
/// One version of a board (<see cref="WorkbenchBoard.Versions"/>): its number, from 1 up, the day it came out, and what
/// changed in one line, written in the board's own language. <paramref name="NoteKey"/> is a key of WorkbenchStrings for a
/// board whose words are the Workbench's, and plain text for one written in a language of its own.
/// </summary>
public sealed record WorkbenchBoardVersion(int Number, DateOnly Date, string NoteKey);

/// <summary>What a board shows, which the boards are grouped by, in this order.</summary>
public enum WorkbenchBoardKind
{
    /// <summary>How parts connect: an architecture, a flow, a deployment, how a part of the project works.</summary>
    HowItWorks,

    /// <summary>Options weighed against each other: providers, libraries, approaches, plans.</summary>
    Comparison,

    /// <summary>A plan with its steps.</summary>
    Plan,

    /// <summary>What was found or done.</summary>
    Report
}

/// <summary>
/// The boards the Workbench shows. A new board is added here, in <see cref="Build"/>, and shows up while the Workbench runs,
/// as hot reload has the list built again (<see cref="ClearCache"/>). /boards opens the section's own overview, itself a
/// board (BoardsOverview), which lists them.
/// </summary>
public static class WorkbenchBoardCatalog
{
    private static IReadOnlyList<WorkbenchBoard>? boards;

    public static IReadOnlyList<WorkbenchBoard> Boards => boards ??= [.. Build().OrderByDescending(board => board.LastChanged)];

    /// <summary>The boards by kind, each kind's newest first, leaving out the kinds no board has.</summary>
    public static IEnumerable<(WorkbenchBoardKind Kind, List<WorkbenchBoard> Boards)> Groups =>
        Boards.GroupBy(board => board.Kind).OrderBy(group => group.Key).Select(group => (group.Key, group.ToList()));

    /// <summary>The name of a kind's group.</summary>
    public static string TitleKeyOf(WorkbenchBoardKind kind) => $"BoardKind{kind}";

    /// <summary>
    /// What the Boards page and the home page suggest asking for under "Try asking": one prompt for each kind of board the
    /// page's lead names (a flow drawn, options side by side, numbers to try), none of them for a board <see cref="Build"/>
    /// already has.
    /// </summary>
    public static readonly string[] PromptKeys = [nameof(WorkbenchStrings.BoardsPromptFlow), nameof(WorkbenchStrings.BoardsPromptCompare), nameof(WorkbenchStrings.BoardsPromptNumbers)];

    public static WorkbenchBoard? Find(string? id) => Boards.FirstOrDefault(board => string.Equals(board.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Called by hot reload after it applies an edit (<see cref="System.Reflection.Metadata.MetadataUpdateHandlerAttribute"/>).</summary>
    public static void ClearCache(Type[]? updatedTypes)
    {
        boards = null;
        WorkbenchBoardText.Clear();
    }

    // Three examples come with the project, to show what a board can be; the agents' own boards go next to them. Boards of
    // the same day keep the order they are listed in.
    private static IEnumerable<WorkbenchBoard> Build() =>
    [
        new("payments", nameof(WorkbenchStrings.PaymentsBoardTitle), nameof(WorkbenchStrings.PaymentsBoardSummary), BitIconName.PaymentCard, typeof(PaymentsBoard), new(2026, 11, 25), "success", WorkbenchBoardKind.Comparison)
        {
            // The payments board is written in English, so its notes are too.
            Versions = [new(1, new(2026, 11, 25), "First version: who keeps what from a sale, on the web and in the stores, with a calculator.")]
        },
        new("deploy", nameof(WorkbenchStrings.DeployBoardTitle), nameof(WorkbenchStrings.DeployBoardSummary), BitIconName.Rocket, typeof(DeployBoard), new(2026, 11, 25), "primary", WorkbenchBoardKind.HowItWorks)
        {
            Versions = [new(1, new(2026, 11, 25), nameof(WorkbenchStrings.DeployBoardVersion1))]
        },
        new("add-building", nameof(WorkbenchStrings.SampleFlowBuildings), nameof(WorkbenchStrings.AddBuildingBoardSummary), BitIconName.Flow, typeof(AddBuildingBoard), new(2026, 11, 25), "info", WorkbenchBoardKind.HowItWorks)
        {
            Versions = [new(1, new(2026, 11, 25), nameof(WorkbenchStrings.AddBuildingBoardVersion1))]
        }
    ];
}
