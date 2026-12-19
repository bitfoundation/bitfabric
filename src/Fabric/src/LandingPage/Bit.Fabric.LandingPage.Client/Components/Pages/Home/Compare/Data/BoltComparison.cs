using static Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare.Data.CompareShared;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare.Data;

/// <summary>
/// bitfabric.co/compare/bolt. Every fact about Bolt is from bitfabric-internal/.agents/gtm/research/competitors.md, section
/// 3.2, with its source id, all read on 19 November 2026. Left out because the research couldn't verify them (section 11): Bolt's funding and
/// whether it exports secrets. Training is left out too: Bolt excludes EEA, UK and Swiss accounts from it, and it differs by
/// region (section 9).
/// </summary>
public static class BoltComparison
{
    public static CompareSubject Build(IStringLocalizer<LandingStrings> l) => new(LandingRoutes.CompareBolt, "Bolt")
    {
        PageTitle = l[nameof(LandingStrings.CompareBoltPageTitle)],
        Description = l[nameof(LandingStrings.CompareBoltDescription)],
        Title = l[nameof(LandingStrings.CompareBoltTitle)],
        Answer = l[nameof(LandingStrings.CompareBoltAnswer)],
        CardLine = l[nameof(LandingStrings.CompareBoltCard)],
        CardIcon = BitIconName.BrowserTab,
        ProductUrl = "https://bolt.new",
        TableTitle = l[nameof(LandingStrings.CompareSideBySide)],
        Columns = [new("Bolt"), FabricColumn],
        Rows =
        [
            Row(l, CompareTopic.DoesWell, F(l[nameof(LandingStrings.CompareBoltDoesWell)], "BOLT-6", "BOLT-7", "BOLT-2")),
            Row(l, CompareTopic.DayOne, F(l[nameof(LandingStrings.CompareBoltDayOne)], "BOLT-5")),
            Row(l, CompareTopic.Where, F(l[nameof(LandingStrings.CompareBoltWhere)], "BOLT-4", "BOLT-5")),
            Row(l, CompareTopic.StopPaying, F(l[nameof(LandingStrings.CompareBoltStopPaying)], "BOLT-2", "BOLT-4")),
            Row(l, CompareTopic.Platforms, F(l[nameof(LandingStrings.CompareBoltPlatforms)], "BOLT-6")),
            Row(l, CompareTopic.Cost, F(l[nameof(LandingStrings.CompareBoltCost)], "BOLT-1", "BOLT-2")),
            Row(l, CompareTopic.Ai, F(l[nameof(LandingStrings.CompareBoltAi)], "BOLT-2")),
            Row(l, CompareTopic.GoingLive, F(l[nameof(LandingStrings.CompareBoltGoingLive)], "BOLT-4", "BOLT-1")),
            Row(l, CompareTopic.Leaving, F(l[nameof(LandingStrings.CompareBoltLeaving)], "BOLT-7", "BOLT-5"))
        ],
        SourceLine = l[nameof(LandingStrings.CompareBoltSourceLine), l[nameof(LandingStrings.CompareCheckedOnDate)]],
        Gaps = HostedGaps(l),
        Questions = HostedQuestions(l, l[nameof(LandingStrings.CompareBoltMoveQuestion)], l[nameof(LandingStrings.CompareBoltMoveAnswer)]),
        CostSources = CompareShared.CostSources
    };
}
