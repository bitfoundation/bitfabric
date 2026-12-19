using static Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data.ForShared;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.For.Data;

/// <summary>
/// bitfabric.co/for/windsurf: windsurf.com and Windsurf's documentation now lead to Devin Desktop (observed 21 November 2026,
/// WS-MOVE), so the page is Devin Desktop's at the address people search for. Its agent reads AGENTS.md and the skills in
/// .agents/skills (and the old .windsurf/skills), callable as slash commands; tools are added on its Customize page, as
/// projects ship no file it reads them from. All read on 21 November 2026.
/// </summary>
public static class DevinAgent
{
    public static AgentPage Build(IStringLocalizer<LandingStrings> l)
    {
        const string name = "Devin Desktop";
        const string call = "/{0}";

        return new(LandingRoutes.ForWindsurf, name)
        {
            PageTitle = l[nameof(LandingStrings.ForDevinPageTitle)],
            Description = l[nameof(LandingStrings.ForDevinDescription)],
            Title = Title(l, name),
            Lead = Lead(l, name, l[nameof(LandingStrings.ForDevinLead)]),
            CardLine = l[nameof(LandingStrings.ForDevinCard)],
            CardIcon = BitIconName.LightningBolt,
            ProductUrl = "https://devin.ai/desktop",
            DoesWell = F(l[nameof(LandingStrings.ForDevinDoesWell)], "DV-CUSTOM"),
            LinesTitle = ReadsTitle(l, name),
            LinesIntro = ReadsIntro(l, name),
            Lines =
            [
                AgentsMd(l, "DV-CUSTOM"),
                SkillsLine(l, ".agents/skills/", "DV-CUSTOM")
            ],
            ToolsNote = F(l[nameof(LandingStrings.ForDevinTools)], "DV-CUSTOM"),
            SkillCall = call,
            SkillLine = F(l[nameof(LandingStrings.ForDevinSkillLine)], "DV-CUSTOM"),
            Steps =
            [
                new(l[nameof(LandingStrings.ForDevinStepTitle)], l[nameof(LandingStrings.ForDevinStepText)], []),
                Ask(l, call)
            ],
            Cost = new(l[nameof(LandingStrings.ForDevinCostValue)], l[nameof(LandingStrings.ForDevinCostText)], ["DV-USAGE"]),
            Questions =
            [
                new(l[nameof(LandingStrings.ForDevinQuestionWindsurf)], l[nameof(LandingStrings.ForDevinAnswerWindsurf)], ["WS-MOVE", "DV-CUSTOM"]),
                Switch(l),
                Sees(l)
            ]
        };
    }
}
