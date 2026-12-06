namespace Boilerplate.Workbench.Components.Pages.Boards.AgentSkills;

/// <summary>A visual among the Available Agent Skills guide's text (<see cref="AgentSkillsVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class AgentSkillsVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class AgentSkillsVisuals
{
    /// <summary>How an agent picks a skill: the descriptions it starts with, your task, the one file it then reads.</summary>
    public const string Pick = "pick";

    /// <summary>ai-dlc's phases and the skills each one hands part of its work to.</summary>
    public const string Map = "map";

    /// <summary>A skill's one file and the stubs that point each tool at it.</summary>
    public const string Files = "files";
}
