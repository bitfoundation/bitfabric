using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare.Data;

/// <summary>
/// What every comparison says the same way: the rows' topics, bit Fabric's side of each row, how bit Fabric is built on
/// purpose, what it costs and the questions the pages share. bit Fabric's words stay within the claims table of
/// bitfabric-internal/.agents/product-marketing.md: no .NET or C#, never "free" for the whole thing, the agents named
/// as the home page names them, and bit Fabric's price said as /pricing and llms.txt say it.
/// </summary>
public static class CompareShared
{
    /// <summary>The day every source was read (bitfabric-internal/.agents/gtm/research/competitors.md), for the JSON-LD's dateModified.</summary>
    public static readonly DateOnly CheckedOn = new(2026, 11, 19);

    /// <summary>The source of the cost band's AI plan price, on every page (Copilot Pro, $10 a month).</summary>
    public static readonly string[] CostSources = ["AG-5"];

    /// <summary>A fact and the ids of the sources it rests on.</summary>
    public static CompareFact F(string text, params string[] sources) => new(text, sources);

    /// <summary>A row of a page that sets one other column next to bit Fabric's; bit Fabric's own fact unless one is given.</summary>
    public static CompareRow Row(IStringLocalizer<LandingStrings> l, CompareTopic topic, CompareFact theirs, CompareFact? ours = null)
        => new(topic, [theirs, ours ?? Ours(l, topic)]);

    /// <summary>bit Fabric's column, last on every page.</summary>
    public static CompareColumn FabricColumn => new("bit Fabric");

    public static string TopicLabel(IStringLocalizer<LandingStrings> l, CompareTopic topic) => topic switch
    {
        CompareTopic.DoesWell => l[nameof(LandingStrings.CompareTopicDoesWell)],
        CompareTopic.DayOne => l[nameof(LandingStrings.CompareTopicDayOne)],
        CompareTopic.Where => l[nameof(LandingStrings.CompareTopicWhere)],
        CompareTopic.StopPaying => l[nameof(LandingStrings.CompareTopicStopPaying)],
        CompareTopic.Platforms => l[nameof(LandingStrings.CompareTopicPlatforms)],
        CompareTopic.Cost => l[nameof(LandingStrings.CompareTopicCost)],
        CompareTopic.Ai => l[nameof(LandingStrings.CompareTopicAi)],
        CompareTopic.GoingLive => l[nameof(LandingStrings.CompareTopicGoingLive)],
        CompareTopic.Security => l[nameof(LandingStrings.CompareTopicSecurity)],
        CompareTopic.Leaving => l[nameof(LandingStrings.CompareTopicLeaving)],
        CompareTopic.Terms => l[nameof(LandingStrings.CompareTopicTerms)],
        _ => l[nameof(LandingStrings.CompareTopicUpdates)]
    };

    /// <summary>bit Fabric's side of a row, said the same way on every page.</summary>
    public static CompareFact Ours(IStringLocalizer<LandingStrings> l, CompareTopic topic) => topic switch
    {
        CompareTopic.DoesWell => F(l[nameof(LandingStrings.CompareOursDoesWell)]),
        CompareTopic.DayOne => F(l[nameof(LandingStrings.CompareOursDayOne)]),
        CompareTopic.Where => F(l[nameof(LandingStrings.CompareOursWhere)]),
        CompareTopic.StopPaying => F(l[nameof(LandingStrings.CompareOursStopPaying)]),
        CompareTopic.Platforms => F(l[nameof(LandingStrings.CompareOursPlatforms)]),
        CompareTopic.Cost => F(l[nameof(LandingStrings.CompareOursCost), AppPricing.Server], "AG-5"),
        CompareTopic.Ai => F(l[nameof(LandingStrings.CompareOursAi)]),
        CompareTopic.GoingLive => F(l[nameof(LandingStrings.CompareOursGoingLive)]),
        CompareTopic.Security => F(l[nameof(LandingStrings.CompareOursSecurity)]),
        CompareTopic.Leaving => F(l[nameof(LandingStrings.CompareOursLeaving)]),
        CompareTopic.Terms => F(l[nameof(LandingStrings.CompareOursTerms)]),
        _ => F(l[nameof(LandingStrings.CompareOursUpdates)])
    };

    /// <summary>
    /// How bit Fabric is built on purpose, next to a hosted builder: each a choice and what it gives the visitor, said only of
    /// bit Fabric: the site argues bit Fabric's case, so this band is no list of what it lacks. Payments aren't here: the
    /// home page shows them with no caveat.
    /// </summary>
    public static AppHomeTile[] HostedGaps(IStringLocalizer<LandingStrings> l) =>
    [
        new(BitIconName.BrowserTab, l[nameof(LandingStrings.CompareGapPreviewTitle)], l[nameof(LandingStrings.CompareGapPreviewText)]),
        new(BitIconName.Download, l[nameof(LandingStrings.CompareGapInstallTitle)], l[nameof(LandingStrings.CompareGapInstallText)]),
        new(BitIconName.Server, l[nameof(LandingStrings.CompareGapServerTitle), AppPricing.Server], l[nameof(LandingStrings.CompareGapServerText)])
    ];

    public static AppHomeTile StackGap(IStringLocalizer<LandingStrings> l)
        => new(BitIconName.Code, l[nameof(LandingStrings.CompareGapStackTitle)], l[nameof(LandingStrings.CompareGapStackText)]);

    public static AppHomeTile MoreInstallGap(IStringLocalizer<LandingStrings> l)
        => new(BitIconName.Download, l[nameof(LandingStrings.CompareGapMoreInstallTitle)], l[nameof(LandingStrings.CompareGapMoreInstallText)]);

    public static CompareQuestion WhichAi(IStringLocalizer<LandingStrings> l)
        => new(l[nameof(LandingStrings.CompareQuestionWhichAi)], l[nameof(LandingStrings.CompareAnswerWhichAi)], ["AG-10"]);

    /// <summary>Whether bit Fabric is free: its plans, from <see cref="AppPricing"/>'s numbers, as /pricing and llms.txt say them.</summary>
    public static CompareQuestion Free(IStringLocalizer<LandingStrings> l)
        => new(l[nameof(LandingStrings.CompareQuestionFree)],
               l[nameof(LandingStrings.CompareAnswerFree), AppPricing.TrialDays, AppPricing.Euros(AppPricing.ProMonthly), AppPricing.ProProjects, AppPricing.Euros(AppPricing.ScaleMonthly)], []);

    public static CompareQuestion Hosting(IStringLocalizer<LandingStrings> l)
        => new(l[nameof(LandingStrings.CompareQuestionHosting)], l[nameof(LandingStrings.CompareAnswerHosting)], []);

    public static CompareQuestion ReplaceAgent(IStringLocalizer<LandingStrings> l)
        => new(l[nameof(LandingStrings.CompareQuestionReplaceAgent)], l[nameof(LandingStrings.CompareAnswerReplaceAgent)], []);

    /// <summary>
    /// Which costs less, said plainly: a hosted builder for a landing page or a small, simple app,
    /// bit Fabric for a real app, and why. bit Fabric's own case, so it rests on no source; the server's price is the
    /// cost band's (AG-5 is the AI plan's, already on the page).
    /// </summary>
    public static CompareQuestion Cheaper(IStringLocalizer<LandingStrings> l)
        => new(l[nameof(LandingStrings.CompareQuestionCheaper)], l[nameof(LandingStrings.CompareAnswerCheaper), AppPricing.Server], []);

    /// <summary>The questions of a page about a hosted builder: moving from it, which costs less, hosting, which AI and whether bit Fabric is free.</summary>
    public static CompareQuestion[] HostedQuestions(IStringLocalizer<LandingStrings> l, string moveQuestion, string moveAnswer) =>
        [new(moveQuestion, moveAnswer, []), Cheaper(l), Hosting(l), WhichAi(l), Free(l)];
}
