using static Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare.Data.CompareShared;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare.Data;

/// <summary>
/// bitfabric.co/compare/empty-project: the visitor's own AI agent on an empty project. bit Fabric doesn't replace the agent, it
/// is what the agent starts from, so the page says so first. The AI plans' prices are from
/// bitfabric-internal/.agents/gtm/research/competitors.md, sections 1b and 4, and the leak figure from its section 7 (UpGuard,
/// which left out apps on builders' domains, so it speaks of AI-built apps and is no argument against hosted builders), all
/// read on 19 November 2026. The AI plans that changed in 2026 (Copilot's billing, Gemini CLI) are left out of the table: they
/// change under bit Fabric's customers too, so they set nothing apart. The tokens question's answer is bit Fabric's own case:
/// a task looks like more tokens, but across a real product the plan, the spec, the Workbench's data states, the review
/// and the tests cut the back-and-forth, so the project costs less. It names no time or money for the AI's work.
/// </summary>
public static class EmptyProjectComparison
{
    public static CompareSubject Build(IStringLocalizer<LandingStrings> l)
    {
        var column = l[nameof(LandingStrings.AppHomeCompareEmptyProject)].Value;

        return new(LandingRoutes.CompareEmptyProject, column)
        {
            PageTitle = l[nameof(LandingStrings.CompareEmptyPageTitle)],
            Description = l[nameof(LandingStrings.CompareEmptyDescription)],
            Title = l[nameof(LandingStrings.CompareEmptyTitle)],
            Answer = l[nameof(LandingStrings.CompareEmptyAnswer)],
            CardLine = l[nameof(LandingStrings.CompareEmptyCard)],
            CardIcon = BitIconName.NewFolder,
            LeadsToAgents = true,
            TableTitle = l[nameof(LandingStrings.CompareSideBySide)],
            Columns = [new(column), FabricColumn],
            Rows =
            [
                Row(l, CompareTopic.DoesWell, F(l[nameof(LandingStrings.CompareEmptyDoesWell)])),
                Row(l, CompareTopic.DayOne, F(l[nameof(LandingStrings.CompareEmptyDayOne)])),
                Row(l, CompareTopic.Where, F(l[nameof(LandingStrings.CompareEmptyWhere)])),
                Row(l, CompareTopic.StopPaying, F(l[nameof(LandingStrings.CompareEmptyStopPaying)]), F(l[nameof(LandingStrings.CompareEmptyStopPayingOurs)])),
                Row(l, CompareTopic.Platforms, F(l[nameof(LandingStrings.CompareEmptyPlatforms)])),
                Row(l, CompareTopic.Cost, F(l[nameof(LandingStrings.CompareEmptyCost)], "AG-5", "AG-1", "AG-8")),
                Row(l, CompareTopic.Ai, F(l[nameof(LandingStrings.CompareEmptyAi)]), F(l[nameof(LandingStrings.CompareEmptyAiOurs)])),
                Row(l, CompareTopic.Security, F(l[nameof(LandingStrings.CompareEmptySecurity)], "INC-4")),
                Row(l, CompareTopic.Updates, F(l[nameof(LandingStrings.CompareEmptyUpdates)])),
                Row(l, CompareTopic.Leaving, F(l[nameof(LandingStrings.CompareEmptyLeaving)]))
            ],
            SourceLine = l[nameof(LandingStrings.CompareEmptySourceLine), l[nameof(LandingStrings.CompareCheckedOnDate)]],
            Gaps =
            [
                StackGap(l),
                MoreInstallGap(l)
            ],
            Questions =
            [
                ReplaceAgent(l),
                new(l[nameof(LandingStrings.CompareQuestionChangeAnything)], l[nameof(LandingStrings.CompareAnswerChangeAnything)], []),
                new(l[nameof(LandingStrings.CompareQuestionTokens)], l[nameof(LandingStrings.CompareAnswerTokens)], []),
                WhichAi(l),
                Free(l)
            ],
            CostSources = CompareShared.CostSources
        };
    }
}
