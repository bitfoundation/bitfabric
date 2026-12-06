namespace Bit.Fabric.Workbench.Components.Pages.Boards.DocsFindings;

/// <summary>
/// A report for the founder on bitfoundation/bitfabric#353, where bit Boilerplate's guides became Guide boards: the defects
/// found in the template's code, most serious first, each to tick for fixing, then where each guide disagreed with the code
/// (DocsFindingsFacts). Written in English; the ticks are in DocsFindingsPicksStore.
/// </summary>
public partial class DocsFindingsBoard
{
    /// <summary>How many of a guide's disagreements show before the rest fold away.</summary>
    private const int Shown = 3;

    [AutoInject] private DocsFindingsPicksStore picks = default!;

    private static readonly (DocsDefectKind Kind, DocsDefect[] Defects)[] Groups =
        [.. Enum.GetValues<DocsDefectKind>().Select(kind => (kind, DocsFindingsFacts.Defects.Where(defect => defect.Kind == kind).ToArray()))];

    private static readonly (DocsGuide Guide, DocsDisagreement[] Items)[] GuideGroups =
        [.. DocsFindingsFacts.Guides.Where(guide => DocsFindingsFacts.Disagreements.ContainsKey(guide.Number)).Select(guide => (guide, DocsFindingsFacts.Disagreements[guide.Number]))];

    private static readonly DocsGuide[] Pending = [.. DocsFindingsFacts.Guides.Where(guide => guide.Route is null)];

    private static readonly BoardNumber[] Numbers =
    [
        new($"{DocsFindingsFacts.Guides.Length - Pending.Length}/{DocsFindingsFacts.Guides.Length}", "guides now boards"),
        new(Count(DocsFindingsFacts.Disagreements.Values.Sum(items => items.Length)), "places a guide and the code disagreed"),
        new(Count(DocsFindingsFacts.Defects.Length), "defects in the code"),
        new(Count(CountOf(DocsDefectKind.Bug)), "bugs"),
        new(Count(CountOf(DocsDefectKind.Misleading)), "misleading comments or descriptions"),
        new(Count(CountOf(DocsDefectKind.Tidy)), "typos and tidy-ups")
    ];

    private static string? Note => Pending.Length > 0 ? $"Guide {string.Join(", ", Pending.Select(guide => Two(guide.Number)))} still to come" : null;

    private string PicksLine => picks.Fixes.Length switch
    {
        0 => "Tick the ones to fix, then submit.",
        var count => $"Tick the ones to fix, then submit. {count} of {DocsFindingsFacts.Defects.Length} ticked."
    };

    protected override void OnInitialized()
    {
        Subscribe(picks);
    }

    private bool IsPicked(DocsDefect defect) => picks.Fixes.Contains(defect.Id);

    private static int CountOf(DocsDefectKind kind) => DocsFindingsFacts.Defects.Count(defect => defect.Kind == kind);

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Two(int number) => number.ToString("00", CultureInfo.InvariantCulture);

    private static string KindTitle(DocsDefectKind kind) => kind switch
    {
        DocsDefectKind.Bug => "Bugs",
        DocsDefectKind.Misleading => "Misleading comments and descriptions",
        _ => "Typos and tidy-ups"
    };

    private static string KindHint(DocsDefectKind kind) => kind switch
    {
        DocsDefectKind.Bug => "What users, callers or developers run into",
        DocsDefectKind.Misleading => "What tells a developer or an AI agent the wrong thing",
        _ => "Little or nothing a user would notice"
    };

    private static string KindIcon(DocsDefectKind kind) => kind switch
    {
        DocsDefectKind.Bug => BitIconName.Bug,
        DocsDefectKind.Misleading => BitIconName.Comment,
        _ => BitIconName.Edit
    };

    private static string EvidenceText(DocsDefect defect)
    {
        var text = defect.Evidence is DocsDefectEvidence.Checked ? "Checked in the code" : "Read in the code, not run";

        return defect.EvidenceNote is null ? text : $"{text}; {defect.EvidenceNote}";
    }
}
