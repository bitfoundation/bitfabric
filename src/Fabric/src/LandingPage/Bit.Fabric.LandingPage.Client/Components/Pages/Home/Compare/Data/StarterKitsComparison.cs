using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;
using static Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare.Data.CompareShared;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare.Data;

/// <summary>
/// bitfabric.co/compare/starter-kits. bit Fabric doesn't sell code, so the page compares only what the research holds of the
/// kits (bitfabric-internal/.agents/gtm/research/competitors.md, section 6: ShipFast, Makerkit and supastarter,
/// read on 19 November 2026) and says what bit Fabric adds beyond code in a band of its own, about bit Fabric alone: whether a
/// kit has a design tool, an AI process, deployment or monitoring wasn't researched, so the page claims nothing of it. Their
/// platforms weren't checked either, so that row is left out. Their sales aren't a buyer's concern and stay out.
/// </summary>
public static class StarterKitsComparison
{
    public static CompareSubject Build(IStringLocalizer<LandingStrings> l)
    {
        var column = l[nameof(LandingStrings.CompareColumnKit)].Value;

        return new(LandingRoutes.CompareStarterKits, column)
        {
            PageTitle = l[nameof(LandingStrings.CompareKitsPageTitle)],
            Description = l[nameof(LandingStrings.CompareKitsDescription)],
            Title = l[nameof(LandingStrings.CompareKitsTitle)],
            Answer = l[nameof(LandingStrings.CompareKitsAnswer)],
            CardLine = l[nameof(LandingStrings.CompareKitsCard)],
            CardIcon = BitIconName.Package,
            LeadsToAgents = true,
            TableTitle = l[nameof(LandingStrings.CompareSideBySide)],
            Columns = [new(column, "ShipFast, Makerkit, supastarter"), FabricColumn],
            Rows =
            [
                Row(l, CompareTopic.DoesWell, F(l[nameof(LandingStrings.CompareKitsDoesWell)], "KIT-1", "KIT-2", "KIT-3")),
                Row(l, CompareTopic.DayOne, F(l[nameof(LandingStrings.CompareKitsDayOne)])),
                Row(l, CompareTopic.Where, F(l[nameof(LandingStrings.CompareKitsWhere)])),
                Row(l, CompareTopic.StopPaying, F(l[nameof(LandingStrings.CompareKitsStopPaying)], "KIT-1")),
                Row(l, CompareTopic.Cost, F(l[nameof(LandingStrings.CompareKitsCost)], "KIT-1", "KIT-2", "KIT-3")),
                Row(l, CompareTopic.Terms, F(l[nameof(LandingStrings.CompareKitsTerms)], "KIT-1", "KIT-2", "KIT-3")),
                Row(l, CompareTopic.Updates, F(l[nameof(LandingStrings.CompareKitsUpdates)], "KIT-1", "KIT-2", "KIT-3")),
                Row(l, CompareTopic.Ai, F(l[nameof(LandingStrings.CompareKitsAi)], "KIT-2"))
            ],
            SourceLine = l[nameof(LandingStrings.CompareKitsSourceLine), l[nameof(LandingStrings.CompareCheckedOnDate)]],
            Extra = (l[nameof(LandingStrings.CompareKitsMoreTitle)], l[nameof(LandingStrings.CompareKitsMoreIntro)],
            [
                new(BitIconName.Design, l[nameof(LandingStrings.CompareKitsMoreDesignTitle)], l[nameof(LandingStrings.CompareKitsMoreDesignText)]),
                new(BitIconName.People, l[nameof(LandingStrings.CompareKitsMoreTeamTitle)], l[nameof(LandingStrings.CompareKitsMoreTeamText)]),
                new(BitIconName.Rocket, l[nameof(LandingStrings.CompareKitsMoreDeployTitle)], l[nameof(LandingStrings.CompareKitsMoreDeployText)]),
                new(BitIconName.Sync, l[nameof(LandingStrings.CompareKitsMoreUpgradesTitle)], l[nameof(LandingStrings.CompareKitsMoreUpgradesText)]),
                new(BitIconName.Health, l[nameof(LandingStrings.CompareKitsMoreWatchedTitle)], l[nameof(LandingStrings.CompareKitsMoreWatchedText)])
            ]),
            Gaps =
            [
                StackGap(l),
                MoreInstallGap(l)
            ],
            Questions =
            [
                new(l[nameof(LandingStrings.CompareQuestionIsKit)], l[nameof(LandingStrings.CompareAnswerIsKit)], []),
                new(l[nameof(LandingStrings.CompareQuestionNewVersions)], l[nameof(LandingStrings.CompareAnswerNewVersions)], []),
                WhichAi(l),
                Free(l)
            ],
            CostSources = CompareShared.CostSources
        };
    }
}
