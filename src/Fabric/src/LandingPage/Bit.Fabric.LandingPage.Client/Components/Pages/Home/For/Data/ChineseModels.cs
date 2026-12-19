using static Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data.ForShared;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data;

/// <summary>
/// bitfabric.co/for/chinese-models: DeepSeek, Qwen, Kimi, GLM and MiniMax with the visitor's own key, in GitHub Copilot (its
/// Custom Endpoint takes Chat Completions, Responses and Anthropic Messages, and works without a Copilot plan) or in Claude
/// Code (each maker's own guide). Their key, their promotions, their terms, working natively
/// in their agent; prices as each maker lists them, dated, and never the argument that a cheaper token makes a cheaper
/// project, which is bit Fabric's own case on /cost. Nothing is said of how a maker handles data: the visitor reads its terms.
/// All read on 21 November 2026.
/// </summary>
public static class ChineseModels
{
    public static AgentPage Build(IStringLocalizer<LandingStrings> l)
    {
        var name = l[nameof(LandingStrings.ForChineseName)].Value;
        const string call = "/{0}";

        return new(LandingRoutes.ForChineseModels, name)
        {
            PageTitle = l[nameof(LandingStrings.ForChinesePageTitle)],
            Description = l[nameof(LandingStrings.ForChineseDescription)],
            Title = Title(l, name),
            Lead = l[nameof(LandingStrings.ForChineseLead)],
            CardLine = l[nameof(LandingStrings.ForChineseCard)],
            CardIcon = BitIconName.Globe,
            DoesWell = F(l[nameof(LandingStrings.ForChineseDoesWell)], "DS-CC", "ALI-CC", "KIMI-CC", "ZAI-PLAN", "MM-CC"),
            LinesTitle = l[nameof(LandingStrings.ForChineseLinesTitle)],
            LinesIntro = l[nameof(LandingStrings.ForChineseLinesIntro)],
            Lines =
            [
                new(AgentLineKind.Agent, "GitHub Copilot", l[nameof(LandingStrings.ForChineseLineCopilot)], ["VSC-MODELS", "GH-BYOK"]),
                new(AgentLineKind.Agent, "Copilot CLI", l[nameof(LandingStrings.ForChineseLineCopilotCli)], ["GH-CLI-BYOK"]),
                new(AgentLineKind.Agent, "Claude Code", l[nameof(LandingStrings.ForChineseLineClaude)], ["DS-CC", "ALI-CC", "KIMI-CC", "ZAI-PLAN", "MM-CC"]),
                new(AgentLineKind.Agent, "OpenRouter", l[nameof(LandingStrings.ForChineseLineOpenRouter)], ["OR-MODELS", "GH-BYOK-VSC"])
            ],
            SkillCall = call,
            SkillLine = F(l[nameof(LandingStrings.ForModelsSkillLine)], "VSC-SKILLS", "CC-SKILLS", "CX-SKILLS"),
            Steps =
            [
                new(l[nameof(LandingStrings.ForChineseStepKeyTitle)], l[nameof(LandingStrings.ForChineseStepKeyText)], ["OR-MODELS"]),
                new(l[nameof(LandingStrings.ForChineseStepAddTitle)], l[nameof(LandingStrings.ForChineseStepAddText)], ["VSC-MODELS"]),
                Ask(l, call)
            ],
            Cost = new(l[nameof(LandingStrings.ForChineseCostValue)], l[nameof(LandingStrings.ForChineseCostText)], []),
            Models = (l[nameof(LandingStrings.ForChineseModelsTitle)], l[nameof(LandingStrings.ForChineseModelsIntro)],
            [
                new("DeepSeek", "DeepSeek", l[nameof(LandingStrings.ForChineseDeepSeekValue)], l[nameof(LandingStrings.ForChineseDeepSeekText)], ["DS-PRICE"]),
                new("GLM", "Z.ai", l[nameof(LandingStrings.ForChineseGlmValue)], l[nameof(LandingStrings.ForChineseGlmText)], ["ZAI-PLAN"]),
                new("Qwen", "Alibaba Cloud", null, l[nameof(LandingStrings.ForChineseQwenText)], ["ALI-CC"]),
                new("Kimi", "Moonshot AI", null, l[nameof(LandingStrings.ForChineseKimiText)], ["KIMI-CC"]),
                new("MiniMax", "MiniMax", null, l[nameof(LandingStrings.ForChineseMiniMaxText)], ["MM-CC"])
            ]),
            Questions =
            [
                new(l[nameof(LandingStrings.ForChineseQuestionWho)], l[nameof(LandingStrings.ForChineseAnswerWho)], []),
                new(l[nameof(LandingStrings.ForChineseQuestionPlan)], l[nameof(LandingStrings.ForChineseAnswerPlan)], ["GH-BYOK", "GH-BYOK-VSC"]),
                new(l[nameof(LandingStrings.ForChineseQuestionMix)], l[nameof(LandingStrings.ForChineseAnswerMix)], ["VSC-MODELS"]),
                Switch(l)
            ]
        };
    }
}
