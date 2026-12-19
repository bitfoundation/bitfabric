using static Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data.ForShared;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data;

/// <summary>
/// bitfabric.co/for/codex. Codex reads AGENTS.md, the skills in .agents/skills (called with $) and, once the project is
/// trusted, the tools in .codex/config.toml. Ollama starts it on a local model. All read on 21 November 2026.
/// </summary>
public static class CodexAgent
{
    public static AgentPage Build(IStringLocalizer<LandingStrings> l)
    {
        const string name = "Codex";
        const string call = "${0}";

        return new(LandingRoutes.ForCodex, name)
        {
            PageTitle = PageTitle(l, name),
            Description = l[nameof(LandingStrings.ForCodexDescription)],
            Title = Title(l, name),
            Lead = Lead(l, name, l[nameof(LandingStrings.ForCodexLead)]),
            CardLine = l[nameof(LandingStrings.ForCodexCard)],
            CardIcon = BitIconName.Code,
            ProductUrl = "https://openai.com/codex/",
            DoesWell = F(l[nameof(LandingStrings.ForCodexDoesWell)], "CX-PRICING"),
            LinesTitle = ReadsTitle(l, name),
            LinesIntro = ReadsIntro(l, name),
            Lines =
            [
                AgentsMd(l, "CX-AGENTS"),
                SkillsLine(l, ".agents/skills/", "CX-SKILLS"),
                new(AgentLineKind.Tools, ".codex/config.toml", l[nameof(LandingStrings.ForLineCodexConfig)], ["CX-CONFIG"])
            ],
            SkillCall = call,
            SkillLine = F(l[nameof(LandingStrings.ForCodexSkillLine)], "CX-SKILLS"),
            Steps =
            [
                new(l[nameof(LandingStrings.ForCodexStepTitle)], l[nameof(LandingStrings.ForCodexStepText)], ["CX-CONFIG"], "codex"),
                Ask(l, call)
            ],
            Cost = new(l[nameof(LandingStrings.ForCodexCostValue)], l[nameof(LandingStrings.ForCodexCostText)], ["CX-PRICING"]),
            Questions =
            [
                new(l[nameof(LandingStrings.ForCodexQuestionLocal)], l[nameof(LandingStrings.ForCodexAnswerLocal)], ["OL-CX"]),
                Switch(l),
                Sees(l)
            ]
        };
    }
}
