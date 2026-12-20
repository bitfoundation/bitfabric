using static Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data.ForShared;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data;

/// <summary>
/// bitfabric.co/for/local-models: a model on the visitor's own computer, through Ollama or LM Studio, in the agents that take
/// one. It is the visitor's choice, said as one (what a project costs is tokens per task
/// and per project, bit Fabric's own case on /cost, never a cheaper token). It never suggests buying a computer.
/// All read on 21 November 2026.
/// </summary>
public static class LocalModels
{
    public static AgentPage Build(IStringLocalizer<LandingStrings> l)
    {
        var name = l[nameof(LandingStrings.ForLocalName)].Value;
        const string call = "/{0}";

        return new(LandingRoutes.ForLocalModels, name)
        {
            PageTitle = l[nameof(LandingStrings.ForLocalPageTitle)],
            Description = l[nameof(LandingStrings.ForLocalDescription)],
            Title = Title(l, name),
            Lead = l[nameof(LandingStrings.ForLocalLead)],
            CardLine = l[nameof(LandingStrings.ForLocalCard)],
            CardIcon = BitIconName.ThisPC,
            DoesWell = F(l[nameof(LandingStrings.ForLocalDoesWell)], "OL-CC", "OL-CX", "VSC-MODELS"),
            LinesTitle = l[nameof(LandingStrings.ForLocalLinesTitle)],
            LinesIntro = l[nameof(LandingStrings.ForLocalLinesIntro)],
            Lines =
            [
                new(AgentLineKind.Agent, "GitHub Copilot", l[nameof(LandingStrings.ForLocalLineCopilot)], ["VSC-MODELS", "LM-OAI", "GH-BYOK"]),
                new(AgentLineKind.Agent, "Copilot CLI", l[nameof(LandingStrings.ForLocalLineCopilotCli)], ["GH-CLI-BYOK"]),
                new(AgentLineKind.Agent, "Claude Code", l[nameof(LandingStrings.ForLocalLineClaude)], ["OL-CC"], "ollama launch claude"),
                new(AgentLineKind.Agent, "Codex", l[nameof(LandingStrings.ForLocalLineCodex)], ["OL-CX"], "ollama launch codex")
            ],
            SkillCall = call,
            SkillLine = F(l[nameof(LandingStrings.ForModelsSkillLine)], "VSC-SKILLS", "CC-SKILLS", "CX-SKILLS"),
            Steps =
            [
                new(l[nameof(LandingStrings.ForLocalStepInstallTitle)], l[nameof(LandingStrings.ForLocalStepInstallText)], ["OL-CX"]),
                new(l[nameof(LandingStrings.ForLocalStepStartTitle)], l[nameof(LandingStrings.ForLocalStepStartText)], ["OL-CC"], "ollama launch claude"),
                Ask(l, call)
            ],
            Cost = new(l[nameof(LandingStrings.ForLocalCostValue)], l[nameof(LandingStrings.ForLocalCostText)], []),
            Questions =
            [
                new(l[nameof(LandingStrings.ForLocalQuestionPrivate)], l[nameof(LandingStrings.ForLocalAnswerPrivate)], []),
                new(l[nameof(LandingStrings.ForLocalQuestionPlan)], l[nameof(LandingStrings.ForLocalAnswerPlan)], ["GH-BYOK"]),
                Switch(l)
            ]
        };
    }
}
