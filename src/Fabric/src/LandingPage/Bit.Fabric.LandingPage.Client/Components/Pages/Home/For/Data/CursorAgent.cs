using static Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data.ForShared;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data;

/// <summary>
/// bitfabric.co/for/cursor. Cursor reads AGENTS.md, the skills in .agents/skills (as slash commands in Agent chat) and the
/// tools in .cursor/mcp.json. Its plans changed in 2026: Plus has Cursor's own models, Premium and above add other makers'.
/// All read on 21 November 2026.
/// </summary>
public static class CursorAgent
{
    public static AgentPage Build(IStringLocalizer<LandingStrings> l)
    {
        const string name = "Cursor";
        const string call = "/{0}";

        return new(LandingRoutes.ForCursor, name)
        {
            PageTitle = PageTitle(l, name),
            Description = l[nameof(LandingStrings.ForCursorDescription)],
            Title = Title(l, name),
            Lead = Lead(l, name, l[nameof(LandingStrings.ForCursorLead)]),
            CardLine = l[nameof(LandingStrings.ForCursorCard)],
            CardIcon = BitIconName.Edit,
            ProductUrl = "https://cursor.com/",
            DoesWell = F(l[nameof(LandingStrings.ForCursorDoesWell)], "CU-PRICING"),
            LinesTitle = ReadsTitle(l, name),
            LinesIntro = ReadsIntro(l, name),
            Lines =
            [
                AgentsMd(l, "CU-RULES"),
                SkillsLine(l, ".agents/skills/", "CU-SKILLS"),
                ToolsLine(l, ".cursor/mcp.json", "CU-MCP")
            ],
            SkillCall = call,
            SkillLine = F(l[nameof(LandingStrings.ForCursorSkillLine)], "CU-SKILLS"),
            Steps =
            [
                new(l[nameof(LandingStrings.ForCursorStepTitle)], l[nameof(LandingStrings.ForCursorStepText)], []),
                Ask(l, call)
            ],
            Cost = new(l[nameof(LandingStrings.ForCursorCostValue)], l[nameof(LandingStrings.ForCursorCostText)], ["CU-PRICING"]),
            Questions =
            [
                new(l[nameof(LandingStrings.ForCursorQuestionModels)], l[nameof(LandingStrings.ForCursorAnswerModels)], ["CU-PRICING"]),
                Switch(l),
                Sees(l)
            ]
        };
    }
}
