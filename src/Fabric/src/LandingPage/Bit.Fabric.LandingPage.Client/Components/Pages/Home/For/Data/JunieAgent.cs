using static Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data.ForShared;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data;

/// <summary>
/// bitfabric.co/for/junie. Junie reads the project's root AGENTS.md (no .junie/AGENTS.md overrides it), the skills in
/// .agents/skills once the project is trusted, and the tools in .junie/mcp/mcp.json; a model of the visitor's own goes in a
/// custom profile with an OpenAI-compatible address. All read on 21 November 2026.
/// </summary>
public static class JunieAgent
{
    public static AgentPage Build(IStringLocalizer<LandingStrings> l)
    {
        const string name = "Junie";
        const string call = "/{0}";

        return new(LandingRoutes.ForJunie, name)
        {
            PageTitle = PageTitle(l, name),
            Description = l[nameof(LandingStrings.ForJunieDescription)],
            Title = Title(l, name),
            Lead = Lead(l, name, l[nameof(LandingStrings.ForJunieLead)]),
            CardLine = l[nameof(LandingStrings.ForJunieCard)],
            CardIcon = BitIconName.Puzzle,
            ProductUrl = "https://www.jetbrains.com/junie/",
            DoesWell = F(l[nameof(LandingStrings.ForJunieDoesWell)], "JN-SKILLS"),
            LinesTitle = ReadsTitle(l, name),
            LinesIntro = ReadsIntro(l, name),
            Lines =
            [
                AgentsMd(l, "JN-PLUGIN"),
                new(AgentLineKind.Skills, ".agents/skills/", l[nameof(LandingStrings.ForLineSkillsTrusted)], ["JN-SKILLS"]),
                ToolsLine(l, ".junie/mcp/mcp.json", "JN-MCP")
            ],
            SkillCall = call,
            SkillLine = F(l[nameof(LandingStrings.ForJunieSkillLine)], "JN-SKILLS"),
            Steps =
            [
                new(l[nameof(LandingStrings.ForJunieStepTitle)], l[nameof(LandingStrings.ForJunieStepText)], []),
                Ask(l, call)
            ],
            Cost = new(l[nameof(LandingStrings.ForJunieCostValue)], l[nameof(LandingStrings.ForJunieCostText)], ["JN-SKILLS"]),
            Questions =
            [
                new(l[nameof(LandingStrings.ForJunieQuestionModels)], l[nameof(LandingStrings.ForJunieAnswerModels)], ["JN-LLM"]),
                Switch(l),
                Sees(l)
            ]
        };
    }
}
