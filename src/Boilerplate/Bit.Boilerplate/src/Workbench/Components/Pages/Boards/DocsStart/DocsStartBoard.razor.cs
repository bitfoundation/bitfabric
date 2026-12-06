namespace Boilerplate.Workbench.Components.Pages.Boards.DocsStart;

/// <summary>
/// The first of the guides (WorkbenchBoardKind.Guide): what they are, that developers and AI agents are who they're for and
/// that a reader who isn't technical can skip them, then every guide in reading order, in the Workbench's language.
/// </summary>
public partial class DocsStartBoard
{
    public const string Id = "docs-start";

    private static readonly (string IconName, string NameKey, string TextKey)[] Readers =
    [
        (BitIconName.DeveloperTools, nameof(WorkbenchStrings.DocsStartDevelopers), nameof(WorkbenchStrings.DocsStartDevelopersText)),
        (BitIconName.Robot, nameof(WorkbenchStrings.DocsStartAgents), nameof(WorkbenchStrings.DocsStartAgentsText))
    ];

    /// <summary>The other guides, in the order they are read.</summary>
    private static List<WorkbenchBoard> Guides =>
        [.. WorkbenchBoardCatalog.Groups.Where(group => group.Kind is WorkbenchBoardKind.Guide).SelectMany(group => group.Boards).Where(board => board.Id != Id)];
}
