using System.Text;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>A plan as its card shows it: its name, who it's for, its price and what it includes.</summary>
public sealed record AppPricingPlan(string Name, string Audience, string Price, string? Period, string? Note, string[] Includes, bool IsHighlighted = false);

/// <summary>
/// What <c>/pricing</c> says (bitfabric-internal/specs/home-page.md; bitfabric-internal/specs/product.md, Business model), written once:
/// <see cref="PricingPage"/> renders it, and <c>/pricing.txt</c> writes the same as Markdown for AI agents (See
/// <see cref="Markdown"/>), so the two can't say different things. The plans: a person's or a company's first project free,
/// with a month's trial of monitoring; €10 a month for up to three projects, while gross revenue plus funding raised over the
/// last 12 months is under €1 million, self-declared; €80 for every project, or above that line; open source projects and
/// charities free. They apply now, and every page that names a price says it the way this one does. Every line stays within
/// the claims table (bitfabric-internal/.agents/product-marketing.md): never "free" for the whole thing, no referral, nothing
/// that suggests building takes months or that the visitor needs to buy a computer.
/// </summary>
public static class AppPricing
{
    /// <summary>The page as Markdown, which Server.Web serves.</summary>
    public const string MarkdownUrl = "/pricing.txt";

    // The plans, in euros excluding VAT (bitfabric-internal/specs/product.md, Business model). Yearly is ten months for twelve.
    public const int ProProjects = 3;
    public const decimal ProMonthly = 10;
    public const decimal ProYearly = 100;
    public const decimal ScaleMonthly = 80;
    public const decimal ScaleYearly = 800;
    public const int TrialDays = 30;
    public const int RefundDays = 30;

    // What each plan includes of what costs money to send and keep, and what more of it costs (bitfabric-internal/specs/product.md,
    // Business model, 2026-11-28): telemetry is priced under Application Insights' and kept 30 days unless the customer sets
    // another period, SMS above what a message costs to send in Europe.
    public const int ProSms = 10;
    public const int ProTelemetryGb = 5;
    public const int ScaleSms = 50;
    public const int ScaleTelemetryGb = 50;
    public const decimal ExtraTelemetryGb = 1;
    public const int SmsPack = 50;
    public const decimal SmsPackPrice = 10;
    public const int TelemetryDays = 30;

    // What the telemetry of a project keeps, as its template samples it: the share of the requests that went fine and of the
    // expected errors (AppBelemetryProcessor.SamplingRatio and AppLoggingSampler), and Belemetry's guard against error floods in
    // each browser and app, its defaults the template keeps (BelemetryErrorOptions.DuplicateWindow and MaxPerMinute).
    public const int TelemetryKeptPercent = 5;
    public const int ErrorRepeatSeconds = 5;
    public const int ErrorsPerMinute = 100;

    // A license for life: the first 500, about two years of the plan, once.
    public const int LifetimeSeats = 500;
    public const decimal LifetimePro = ProMonthly * 24;
    public const decimal LifetimeScale = ScaleMonthly * 24;

    /// <summary>
    /// What a Linux server for one app costs a month at a host the customer picks, about: every page that names the server's
    /// price says this one, as "about €5 a month" (bitfabric-internal/specs/product.md, Decisions, 2026-11-29), and so does
    /// the server on this site's own bill (See AppHomeCostCalculator.PaidOf).
    /// </summary>
    public const int ServerMonthly = 5;

    /// <summary>The server's price, the way the pages write it.</summary>
    public static string Server => Euros(ServerMonthly);

    /// <summary>
    /// An amount the way the visitor's language writes one, as the page's texts do: €2,000, or 2.000 € in German. Isolated left
    /// to right where the language is right to left, or the € lands on the number's other side.
    /// </summary>
    public static string Euros(decimal euros)
    {
        var culture = CultureInfo.CurrentUICulture;
        var format = euros == decimal.Truncate(euros) ? "N0" : "N2";

        if (culture.TextInfo.IsRightToLeft)
            return $"\u2066€{euros.ToString(format, CultureInfo.InvariantCulture)}\u2069";

        // 3 is .NET's pattern for the sign after the number, with a space between them
        return culture.NumberFormat.CurrencyPositivePattern is 3 ? $"{euros.ToString(format, culture)}\u00A0€" : $"€{euros.ToString(format, culture)}";
    }

    public static AppPricingPlan[] Plans(IStringLocalizer<LandingStrings> l) =>
    [
        new(l[nameof(LandingStrings.PricingPlanCoreName)], l[nameof(LandingStrings.PricingPlanCoreAudience)], Euros(0), null, null,
            [l[nameof(LandingStrings.PricingPlanCoreOne)], l[nameof(LandingStrings.PricingPlanCoreUpgrades)], l[nameof(LandingStrings.PricingPlanCoreSkills)], l[nameof(LandingStrings.PricingPlanCoreTrial)]]),
        new(l[nameof(LandingStrings.PricingPlanProName)], l[nameof(LandingStrings.PricingPlanProAudience), ProProjects], Euros(ProMonthly), l[nameof(LandingStrings.PricingPerMonth)], l[nameof(LandingStrings.PricingOrAYear), Euros(ProYearly)],
            [l[nameof(LandingStrings.PricingPlanProEverything)], l[nameof(LandingStrings.PricingPlanProWatched)], l[nameof(LandingStrings.PricingPlanProMetrics)], l[nameof(LandingStrings.PricingPlanProScans)],
             l[nameof(LandingStrings.PricingPlanAllowance), ProSms, ProTelemetryGb]], IsHighlighted: true),
        new(l[nameof(LandingStrings.PricingPlanScaleName)], l[nameof(LandingStrings.PricingPlanScaleAudience)], Euros(ScaleMonthly), l[nameof(LandingStrings.PricingPerMonth)], l[nameof(LandingStrings.PricingOrAYear), Euros(ScaleYearly)],
            [l[nameof(LandingStrings.PricingPlanScaleNoLimit)], l[nameof(LandingStrings.PricingPlanScaleEverything)], l[nameof(LandingStrings.PricingPlanAllowance), ScaleSms, ScaleTelemetryGb]])
    ];

    /// <summary>The line under the plans' title: a trial for every new project, what a project is, and the currency.</summary>
    public static string PlansNote(IStringLocalizer<LandingStrings> l) => l[nameof(LandingStrings.PricingPlansNote), TrialDays];

    /// <summary>The line under the plans: what more telemetry and SMS cost than a plan includes, and why a GB goes further here.</summary>
    public static string PlansMore(IStringLocalizer<LandingStrings> l) => l[nameof(LandingStrings.PricingPlansMore), Euros(ExtraTelemetryGb), Euros(SmsPackPrice), SmsPack];

    /// <summary>Under that line, closed: what the telemetry keeps and what it leaves out.</summary>
    public static (string Question, string Answer) TelemetrySmart(IStringLocalizer<LandingStrings> l) =>
        (l[nameof(LandingStrings.PricingTelemetrySmartQuestion)], l[nameof(LandingStrings.PricingTelemetrySmartAnswer), TelemetryKeptPercent, ErrorRepeatSeconds, ErrorsPerMinute, TelemetryDays]);

    /// <summary>Who pays what, as examples a visitor finds themselves in.</summary>
    public static AppHomeTile[] Examples(IStringLocalizer<LandingStrings> l) =>
    [
        new(BitIconName.Education, l[nameof(LandingStrings.PricingExampleStudentTitle)], l[nameof(LandingStrings.PricingExampleStudentText)], Euros(0)),
        new(BitIconName.People, l[nameof(LandingStrings.PricingExampleFoundersTitle)], l[nameof(LandingStrings.PricingExampleFoundersText)], l[nameof(LandingStrings.PricingAMonth), Euros(ProMonthly)]),
        new(BitIconName.CityNext, l[nameof(LandingStrings.PricingExampleCompanyTitle)], l[nameof(LandingStrings.PricingExampleCompanyText)], l[nameof(LandingStrings.PricingAMonth), Euros(ScaleMonthly)]),
        new(BitIconName.Heart, l[nameof(LandingStrings.PricingExampleOpenTitle)], l[nameof(LandingStrings.PricingExampleOpenText)], Euros(0))
    ];

    /// <summary>
    /// Why a serious product costs less with bit Fabric, from how it works: no example month with made-up amounts, whose
    /// saving would rest on what we guessed the visitor's AI costs (bitfabric-internal/specs/product.md, Decisions, 2026-11-29).
    /// </summary>
    public static string[] SavingWhy(IStringLocalizer<LandingStrings> l) =>
    [
        l[nameof(LandingStrings.PricingSavingWhyAi)],
        l[nameof(LandingStrings.PricingSavingWhyServer), Server],
        l[nameof(LandingStrings.PricingSavingWhyTests)],
        l[nameof(LandingStrings.PricingSavingWhyBills)],
        l[nameof(LandingStrings.PricingSavingWhyContext)]
    ];

    /// <summary>
    /// What the money pays for, said right under the plans: the right to keep developing, and the live app watched.
    /// <paramref name="features"/> is the link under the skills' tile to every feature, which the page opens in a new tab.
    /// </summary>
    public static AppHomeTile[] License(IStringLocalizer<LandingStrings> l, RenderFragment? features = null) =>
    [
        new(BitIconName.Sync, l[nameof(LandingStrings.PricingLicenseUpgradesTitle)], l[nameof(LandingStrings.PricingLicenseUpgradesText)]),
        new(BitIconName.Robot, l[nameof(LandingStrings.PricingLicenseSkillsTitle)], l[nameof(LandingStrings.PricingLicenseSkillsText)], More: features),
        new(BitIconName.Health, l[nameof(LandingStrings.PricingLicenseWatchedTitle)], l[nameof(LandingStrings.PricingLicenseWatchedText)]),
        new(BitIconName.BarChart4, l[nameof(LandingStrings.PricingLicenseMetricsTitle)], l[nameof(LandingStrings.PricingLicenseMetricsText)]),
        new(BitIconName.Shield, l[nameof(LandingStrings.PricingLicenseScansTitle)], l[nameof(LandingStrings.PricingLicenseScansText)])
    ];

    /// <summary>What stays true whatever the visitor pays.</summary>
    public static AppHomeTile[] Always(IStringLocalizer<LandingStrings> localizer) =>
    [
        new(BitIconName.Code, localizer[nameof(LandingStrings.PricingAlwaysYoursTitle)], localizer[nameof(LandingStrings.PricingAlwaysYoursText)]),
        new(BitIconName.Lock, localizer[nameof(LandingStrings.PricingAlwaysNeverSeesTitle)], localizer[nameof(LandingStrings.PricingAlwaysNeverSeesText)]),
        new(BitIconName.Robot, localizer[nameof(LandingStrings.PricingNoCreditsTitle)], localizer[nameof(LandingStrings.PricingNoCreditsText)]),
        new(BitIconName.Server, localizer[nameof(LandingStrings.PricingAlwaysKeepsWorkingTitle)], localizer[nameof(LandingStrings.PricingAlwaysKeepsWorkingText)])
    ];

    /// <summary>
    /// The visitor's own AI plan, the one cost the home page's calculator doesn't show: its prices as Copilot's and Claude's
    /// sites listed them on 2026-11-19 (bitfabric-internal/.agents/product-marketing.md, Claims). The rest of what they pay others is the
    /// calculator's (See AppHomeCostCalculator.PaidOf).
    /// </summary>
    public static AppHomeTile AiPlan(IStringLocalizer<LandingStrings> localizer) =>
        new(BitIconName.Robot, localizer[nameof(LandingStrings.PricingAiPlanTitle)], localizer[nameof(LandingStrings.PricingAiPlanText)], localizer[nameof(LandingStrings.PricingAiPlanValue)]);

    /// <summary>Beside the AI plan: whichever AI the visitor moves to, the project and what the Workbench gives them come along.</summary>
    public static AppHomeTile AiFreedom(IStringLocalizer<LandingStrings> localizer) =>
        new(BitIconName.Unlock, localizer[nameof(LandingStrings.PricingAiFreedomTitle)], localizer[nameof(LandingStrings.PricingAiFreedomText)]);

    /// <summary>The questions a visitor asks about the price, with answers that are in the page for search engines though closed.</summary>
    public static (string Question, string Answer)[] Questions(IStringLocalizer<LandingStrings> l) =>
    [
        (l[nameof(LandingStrings.PricingQuestionProject)], l[nameof(LandingStrings.PricingAnswerProject)]),
        (l[nameof(LandingStrings.PricingQuestionWhichPlan)], l[nameof(LandingStrings.PricingAnswerWhichPlan), ProProjects]),
        (l[nameof(LandingStrings.PricingQuestionFirstProject)], l[nameof(LandingStrings.PricingAnswerFirstProject), Euros(0)]),
        (l[nameof(LandingStrings.PricingQuestionCheaper)], l[nameof(LandingStrings.PricingAnswerCheaper), Euros(ProMonthly), Euros(ScaleMonthly)]),
        (l[nameof(LandingStrings.PricingQuestionFreeLicense)], l[nameof(LandingStrings.PricingAnswerFreeLicense), TrialDays]),
        (l[nameof(LandingStrings.PricingQuestionStop)], l[nameof(LandingStrings.PricingAnswerStop)]),
        (l[nameof(LandingStrings.PricingQuestionMore)], l[nameof(LandingStrings.PricingAnswerMore), Euros(ExtraTelemetryGb), Euros(SmsPackPrice), SmsPack]),
        (l[nameof(LandingStrings.PricingQuestionOpenSource)], l[nameof(LandingStrings.PricingAnswerOpenSource)]),
        (l[nameof(LandingStrings.PricingQuestionClients)], l[nameof(LandingStrings.PricingAnswerClients), Euros(ProMonthly), Euros(ScaleMonthly)]),
        (l[nameof(LandingStrings.PricingQuestionForLife)], l[nameof(LandingStrings.PricingAnswerForLife), LifetimeSeats, Euros(LifetimePro), Euros(LifetimeScale)]),
        (l[nameof(LandingStrings.PricingQuestionRefund)], l[nameof(LandingStrings.PricingAnswerRefund), RefundDays]),
        (l[nameof(LandingStrings.PricingQuestionInvoice)], l[nameof(LandingStrings.PricingAnswerInvoice)]),
        (l[nameof(LandingStrings.PricingQuestionFree)], l[nameof(LandingStrings.PricingAnswerFree)]),
        (l[nameof(LandingStrings.PricingQuestionAccount)], l[nameof(LandingStrings.PricingAnswerAccount)]),
        (l[nameof(LandingStrings.PricingQuestionEarn)], l[nameof(LandingStrings.PricingAnswerEarn)])
    ];

    /// <summary>
    /// The page as Markdown, in the order the page shows it, in the localizer's language. <paramref name="pageUrl"/> is the
    /// page's own address, <paramref name="featuresUrl"/> the features page's and <paramref name="getStartedUrl"/> the
    /// wizard's, all whole, as an agent reads the file alone.
    /// </summary>
    public static string Markdown(IStringLocalizer<LandingStrings> localizer, string pageUrl, string featuresUrl, string getStartedUrl)
    {
        var md = new StringBuilder();

        md.Append("# ").AppendLine(localizer[nameof(LandingStrings.PricingTitle)]).AppendLine();
        md.Append("> ").AppendLine(localizer[nameof(LandingStrings.PricingLead)]).AppendLine();
        md.Append('[').Append(localizer[nameof(LandingStrings.PricingPageTitle)]).Append("](").Append(pageUrl).AppendLine(")").AppendLine();

        md.Append("## ").AppendLine(localizer[nameof(LandingStrings.PricingPlansTitle)]).AppendLine();
        md.AppendLine(PlansNote(localizer)).AppendLine();
        foreach (var plan in Plans(localizer))
        {
            md.Append("### ").Append(plan.Name).Append(": ").Append(plan.Price);
            if (plan.Period is not null)
            {
                md.Append(' ').Append(plan.Period);
            }
            md.AppendLine().AppendLine();
            md.Append(plan.Audience);
            if (plan.Note is not null)
            {
                md.Append(". ").Append(plan.Note);
            }
            md.AppendLine(".").AppendLine();
            foreach (var include in plan.Includes)
            {
                md.Append("- ").AppendLine(include);
            }
            md.AppendLine();
        }
        md.AppendLine(PlansMore(localizer)).AppendLine();
        var (smartQuestion, smartAnswer) = TelemetrySmart(localizer);
        md.Append("### ").AppendLine(smartQuestion).AppendLine();
        md.AppendLine(smartAnswer).AppendLine();

        // The skills' tile ends with the link the page shows under it
        var skills = localizer[nameof(LandingStrings.PricingLicenseSkillsTitle)].Value;
        Section(md, localizer[nameof(LandingStrings.PricingLicenseTitle)], localizer[nameof(LandingStrings.PricingLicenseIntro)], License(localizer),
            tile => tile.Title == skills ? $" [{localizer[nameof(LandingStrings.PricingLicenseSkillsLink)]}]({featuresUrl})" : null);
        md.AppendLine(localizer[nameof(LandingStrings.PricingLicenseNote)]).AppendLine();

        Section(md, localizer[nameof(LandingStrings.PricingExamplesTitle)], localizer[nameof(LandingStrings.PricingExamplesIntro)], Examples(localizer));

        md.Append("## ").AppendLine(localizer[nameof(LandingStrings.PricingSavingTitle)]).AppendLine();
        md.AppendLine(localizer[nameof(LandingStrings.PricingSavingIntro)]).AppendLine();
        foreach (var why in SavingWhy(localizer))
        {
            md.Append("- ").AppendLine(why);
        }
        md.AppendLine().AppendLine(localizer[nameof(LandingStrings.PricingSavingHonest)]).AppendLine();

        Section(md, localizer[nameof(LandingStrings.PricingAlwaysTitle)], null, Always(localizer));
        Section(md, localizer[nameof(LandingStrings.PricingOthersTitle)], localizer[nameof(LandingStrings.PricingOthersIntro)], [AiPlan(localizer), AiFreedom(localizer)]);

        // The rest of the bill is this site's own, as the home page's calculator shows it with what it starts with switched on
        var bill = AppHomeCostCalculator.PaidOf(localizer);
        var perMonth = localizer[nameof(LandingStrings.AppHomeCostPerMonth)].Value;
        md.Append("### ").AppendLine(localizer[nameof(LandingStrings.AppHomeCostTitle)]).AppendLine();
        md.AppendLine(localizer[nameof(LandingStrings.AppHomeCostIntro)]).AppendLine();
        md.Append("**").Append(Euros(bill.Where(item => item.StartsOn).Sum(item => item.Euros))).Append(' ').Append(perMonth).AppendLine("**").AppendLine();
        foreach (var item in bill)
        {
            md.Append("- **").Append(item.Title).Append("**");
            if (item.IsOptional)
            {
                md.Append(" (").Append(localizer[nameof(LandingStrings.AppHomeCostOptional)]).Append(')');
            }
            md.Append(": ").Append(Euros(item.Euros)).Append(' ').Append(perMonth);
            if (item.StartsOn is false)
            {
                md.Append(", ").Append(localizer[nameof(LandingStrings.PricingNotInTotal)]);
            }
            md.Append(". ");
            if (item.Spec is not null)
            {
                md.Append(item.Spec).Append(". ");
            }
            md.AppendLine(Literal(item.Text));
        }
        md.AppendLine().AppendLine(Literal(localizer[nameof(LandingStrings.AppHomeCostFootnote)])).AppendLine();

        md.Append("#### ").AppendLine(localizer[nameof(LandingStrings.AppHomeCostFreeTitle)]).AppendLine();
        md.AppendLine(localizer[nameof(LandingStrings.AppHomeCostFreeIntro)]).AppendLine();
        foreach (var (title, text) in AppHomeCostCalculator.FreeOf(localizer))
        {
            md.Append("- **").Append(title).Append("**");
            md.AppendLine(text is null ? string.Empty : $": {text}");
        }
        md.AppendLine().AppendLine(localizer[nameof(LandingStrings.AppHomeCostMinimum), Server]).AppendLine();

        md.Append("## ").AppendLine(localizer[nameof(LandingStrings.PricingQuestionsTitle)]).AppendLine();
        foreach (var (question, answer) in Questions(localizer))
        {
            md.Append("### ").AppendLine(question).AppendLine();
            md.AppendLine(answer).AppendLine();
        }

        md.Append("## ").AppendLine(localizer[nameof(LandingStrings.AppHomeFinalTitle)]).AppendLine();
        md.AppendLine(localizer[nameof(LandingStrings.AppHomeFinalText)]).AppendLine();
        md.Append('[').Append(localizer[nameof(LandingStrings.AppHomeGetStarted)]).Append("](").Append(getStartedUrl).AppendLine(")");

        return md.ToString().ReplaceLineEndings("\n");
    }

    /// <summary>A text whose asterisks are its own, such as a footnote's mark, rather than Markdown's emphasis.</summary>
    private static string Literal(string text) => text.Replace("*", @"\*", StringComparison.Ordinal);

    /// <summary>A band of tiles as a list; <paramref name="more"/> gives what a tile's line ends with, such as the link under it.</summary>
    private static void Section(StringBuilder md, string title, string? intro, AppHomeTile[] tiles, Func<AppHomeTile, string?>? more = null)
    {
        md.Append("## ").AppendLine(title).AppendLine();
        if (intro is not null)
        {
            md.AppendLine(intro).AppendLine();
        }
        foreach (var tile in tiles)
        {
            md.Append("- **").Append(tile.Title).Append("**");
            if (tile.Value is not null)
            {
                md.Append(": ").Append(tile.Value);
            }
            md.Append(". ").Append(tile.Text).AppendLine(more?.Invoke(tile));
        }
        md.AppendLine();
    }
}
