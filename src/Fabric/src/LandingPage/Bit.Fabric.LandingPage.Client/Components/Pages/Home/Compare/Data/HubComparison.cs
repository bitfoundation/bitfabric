using static Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare.Data.CompareShared;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare.Data;

/// <summary>
/// bitfabric.co/compare: bit Fabric next to the three ways people build an app with AI today, then a card for each page. A
/// hosted builder's column speaks for the five compared one by one (Lovable, Bolt, Base44, Replit and v0) and says only what
/// holds for them all, or names the ones it holds for, with their sources: no fact of a builder that isn't among them, such as
/// a platform that closed. Whether a starter kit builds for phones or computers wasn't researched, so its cell says it isn't
/// compared. Which AI builds it and going live are left to each page, to keep the hub's table short.
/// </summary>
public static class HubComparison
{
    /// <summary>The pages the hub's cards lead to, in their order.</summary>
    public static CompareSubject[] Subjects(IStringLocalizer<LandingStrings> l) =>
    [
        LovableComparison.Build(l),
        BoltComparison.Build(l),
        Base44Comparison.Build(l),
        ReplitComparison.Build(l),
        V0Comparison.Build(l),
        EmptyProjectComparison.Build(l),
        StarterKitsComparison.Build(l)
    ];

    public static CompareSubject Build(IStringLocalizer<LandingStrings> l) => new(LandingRoutes.Compare, l[nameof(LandingStrings.Compare)])
    {
        PageTitle = l[nameof(LandingStrings.CompareHubPageTitle)],
        Description = l[nameof(LandingStrings.CompareHubDescription)],
        Title = l[nameof(LandingStrings.CompareHubTitle)],
        Answer = l[nameof(LandingStrings.CompareHubAnswer)],
        TableTitle = l[nameof(LandingStrings.CompareHubTableTitle)],
        Columns =
        [
            new(l[nameof(LandingStrings.AppHomeCompareHostedBuilder)], "Lovable, Bolt, Base44, Replit, v0"),
            new(l[nameof(LandingStrings.AppHomeCompareEmptyProject)]),
            new(l[nameof(LandingStrings.CompareColumnKit)], "ShipFast, Makerkit, supastarter"),
            FabricColumn
        ],
        Rows =
        [
            Hub(l, CompareTopic.DoesWell,
                F(l[nameof(LandingStrings.CompareHubHostedDoesWell)], "LOV-7", "BOLT-5", "REP-7"),
                F(l[nameof(LandingStrings.CompareHubEmptyDoesWell)]),
                F(l[nameof(LandingStrings.CompareHubKitDoesWell)], "KIT-1", "KIT-2", "KIT-3")),
            Hub(l, CompareTopic.DayOne,
                F(l[nameof(LandingStrings.CompareHubHostedDayOne)], "LOV-7", "BOLT-5"),
                F(l[nameof(LandingStrings.CompareHubEmptyDayOne)]),
                F(l[nameof(LandingStrings.CompareHubKitDayOne)])),
            Hub(l, CompareTopic.Where,
                F(l[nameof(LandingStrings.CompareHubHostedWhere)], "LOV-4", "BOLT-7", "B44-2", "REP-10", "V0-2"),
                F(l[nameof(LandingStrings.CompareHubEmptyWhere)]),
                F(l[nameof(LandingStrings.CompareHubKitWhere)])),
            Hub(l, CompareTopic.StopPaying,
                F(l[nameof(LandingStrings.CompareHubHostedStopPaying)], "LOV-3"),
                F(l[nameof(LandingStrings.CompareHubEmptyStopPaying)]),
                F(l[nameof(LandingStrings.CompareHubKitStopPaying)], "KIT-1")),
            Hub(l, CompareTopic.Platforms,
                F(l[nameof(LandingStrings.CompareHubHostedPlatforms)], "BOLT-6", "REP-9", "B44-5", "LOV-9", "V0-2"),
                F(l[nameof(LandingStrings.CompareHubEmptyPlatforms)]),
                F(l[nameof(LandingStrings.CompareHubKitPlatforms)])),
            Hub(l, CompareTopic.Cost,
                F(l[nameof(LandingStrings.CompareHubHostedCost)], "B44-1", "V0-1", "LOV-7"),
                F(l[nameof(LandingStrings.CompareHubEmptyCost)], "AG-5"),
                F(l[nameof(LandingStrings.CompareHubKitCost)], "KIT-1", "KIT-3")),
            Hub(l, CompareTopic.Leaving,
                F(l[nameof(LandingStrings.CompareHubHostedLeaving)], "LOV-5", "BOLT-5", "B44-3"),
                F(l[nameof(LandingStrings.CompareHubEmptyLeaving)]),
                F(l[nameof(LandingStrings.CompareHubKitLeaving)]))
        ],
        SourceLine = l[nameof(LandingStrings.CompareHubSourceLine), l[nameof(LandingStrings.CompareCheckedOnDate)]],
        Gaps = HostedGaps(l),
        Questions =
        [
            new(l[nameof(LandingStrings.CompareQuestionWhichOne)], l[nameof(LandingStrings.CompareAnswerWhichOne)], []),
            ReplaceAgent(l),
            WhichAi(l),
            Free(l)
        ],
        CostSources = CompareShared.CostSources
    };

    /// <summary>A row of the hub: a hosted builder, an empty project and a starter kit, then bit Fabric's own fact.</summary>
    private static CompareRow Hub(IStringLocalizer<LandingStrings> l, CompareTopic topic, CompareFact hosted, CompareFact empty, CompareFact kit)
        => new(topic, [hosted, empty, kit, Ours(l, topic)]);
}
