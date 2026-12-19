using static Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare.Data.CompareShared;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare.Data;

/// <summary>
/// bitfabric.co/compare/replit. Every fact about Replit is from bitfabric-internal/.agents/gtm/research/competitors.md,
/// section 3.4, with its source id, all read on 19 November 2026. Its separate development and production databases are said as the strength they
/// are, and the incident that led to them isn't told. Left out because the research couldn't verify them (section 11): Google
/// Play publishing, the plan custom domains need, and Core's yearly price (its two pages disagree). Training is left out: it
/// differs by plan (section 9).
/// </summary>
public static class ReplitComparison
{
    public static CompareSubject Build(IStringLocalizer<LandingStrings> l) => new(LandingRoutes.CompareReplit, "Replit")
    {
        PageTitle = l[nameof(LandingStrings.CompareReplitPageTitle)],
        Description = l[nameof(LandingStrings.CompareReplitDescription)],
        Title = l[nameof(LandingStrings.CompareReplitTitle)],
        Answer = l[nameof(LandingStrings.CompareReplitAnswer)],
        CardLine = l[nameof(LandingStrings.CompareReplitCard)],
        CardIcon = BitIconName.BrowserTab,
        ProductUrl = "https://replit.com",
        TableTitle = l[nameof(LandingStrings.CompareSideBySide)],
        Columns = [new("Replit"), FabricColumn],
        Rows =
        [
            Row(l, CompareTopic.DoesWell, F(l[nameof(LandingStrings.CompareReplitDoesWell)], "INC-7", "REP-9", "REP-3")),
            Row(l, CompareTopic.DayOne, F(l[nameof(LandingStrings.CompareReplitDayOne)], "REP-7", "INC-7")),
            Row(l, CompareTopic.Where, F(l[nameof(LandingStrings.CompareReplitWhere)], "REP-7")),
            Row(l, CompareTopic.StopPaying, F(l[nameof(LandingStrings.CompareReplitStopPaying)], "REP-5", "REP-13", "REP-4")),
            Row(l, CompareTopic.Platforms, F(l[nameof(LandingStrings.CompareReplitPlatforms)], "REP-9")),
            Row(l, CompareTopic.Cost, F(l[nameof(LandingStrings.CompareReplitCost)], "REP-4", "REP-1", "REP-2", "REP-3")),
            Row(l, CompareTopic.Ai, F(l[nameof(LandingStrings.CompareReplitAi)], "REP-3")),
            Row(l, CompareTopic.GoingLive, F(l[nameof(LandingStrings.CompareReplitGoingLive)], "REP-7", "REP-8")),
            Row(l, CompareTopic.Leaving, F(l[nameof(LandingStrings.CompareReplitLeaving)], "REP-10", "REP-7"))
        ],
        SourceLine = l[nameof(LandingStrings.CompareReplitSourceLine), l[nameof(LandingStrings.CompareCheckedOnDate)]],
        Gaps = HostedGaps(l),
        Questions = HostedQuestions(l, l[nameof(LandingStrings.CompareReplitMoveQuestion)], l[nameof(LandingStrings.CompareReplitMoveAnswer)]),
        CostSources = CompareShared.CostSources
    };
}
