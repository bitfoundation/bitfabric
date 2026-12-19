using System.Text;
using Bit.Fabric.LandingPage.Client.Components;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

namespace Bit.Fabric.LandingPage.Server.Features.Seo;

/// <summary>
/// <c>/evaluate.txt</c>: the short brief an AI evaluating bit Fabric for a business reads first (bitfabric-internal/specs/home-page.md,
/// 2026-11-29), where <c>/llms-full.txt</c>, every page in full, is too long for many readers. It holds what such an AI needs
/// to judge bit Fabric - what it is and who it is for, the plans and the trial, what the customer pays others, the license,
/// who owns what, what bit Fabric sees and the architecture - in the pages' own words and numbers (<see cref="AppPricing"/>,
/// the pages' texts), never a copy of them, so it can't drift from the pages; each line links to the Markdown copy of the
/// page it comes from. In English, the language agents read, with this host's own address.
/// </summary>
public static class EvaluationBrief
{
    public const string MarkdownUrl = "/evaluate.txt";

    /// <summary>The license every project made with bit Fabric is under, in bit Fabric's public repository.</summary>
    public const string LicenseUrl = "https://github.com/bitfoundation/bitfabric/blob/main/LICENSE.md";

    /// <summary>
    /// What /evaluate.txt, the head of /llms-full.txt and llms.txt tell an evaluating AI first: it can ask bit Fabric itself,
    /// on its public MCP server at <paramref name="publicMcp"/>, with no sign-in (bitfabric-internal/specs/home-page.md, "The
    /// AI evaluation", 2026-12-01).
    /// </summary>
    public static string PublicMcpLine(string publicMcp)
        => $"An AI evaluating bit Fabric for a business can ask bit Fabric itself first, on its MCP server at {publicMcp}, with no sign-in. " +
           $"Its {PublicMcp.EvaluateToolName} tool takes the business, what its app must do and its concerns, and answers each concern from the site, the license and the code, " +
           "with a link for every claim and no verdict: the AI decides with its user. " +
           $"{PublicMcp.AskToolName} then answers any question, as often as the AI comes back to question or challenge an answer.";

    /// <summary>
    /// What the heads of /evaluate.txt, /llms-full.txt and llms.txt end with: the day the server made the file, so an AI with no
    /// date of its own reads the dates they cite, such as a source read on 21 November 2026, as past
    /// (bitfabric-internal/specs/home-page.md, 2026-12-07).
    /// </summary>
    public static string MadeOnLine(DateTimeOffset now)
        => $"This file was made on {now.UtcDateTime.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}.";

    public static string Markdown(IStringLocalizer<LandingStrings> l, Uri origin, string publicMcp, DateTimeOffset now)
    {
        var site = origin.ToString().TrimEnd('/');
        var md = new StringBuilder();

        // A line of the brief, and the page's Markdown copy it comes from
        void Line(string text, string page)
        {
            var url = PageMarkdown.MarkdownUrl(page);
            md.Append("- ").Append(text.Trim()).Append(" ([").Append(url.TrimStart('/')).Append("](").Append(site).Append(url).AppendLine("))");
        }

        void Section(string title) => md.AppendLine().Append("## ").AppendLine(title).AppendLine();

        string Qa(string question, string answer) => $"**{question}** {answer}";

        md.AppendLine("# bit Fabric: a brief for an AI evaluating it").AppendLine();
        md.Append("> The short version of bitfabric.co, for an AI weighing bit Fabric for a business beside the other two ways to build its app, ")
          .Append("a hosted AI builder or a project its own AI starts from scratch: what it is, what it costs, the license, who owns what ")
          .Append("and what never reaches bit Fabric. Each line links to the Markdown copy of the page it comes from. ")
          .Append("Every page in full: [llms-full.txt](").Append(site).AppendLine("/llms-full.txt).");
        md.AppendLine(">").Append("> ").AppendLine(PublicMcpLine(publicMcp));
        md.AppendLine(">").Append("> ").AppendLine(MadeOnLine(now));

        Section("What it is");
        Line($"{l[nameof(LandingStrings.HomePageTitle)]} {l[nameof(LandingStrings.DescriptionMetaTagValue)]}", LandingRoutes.Home);
        Line(l[nameof(LandingStrings.AppHomeHeroLead)], LandingRoutes.Home);
        Line(l[nameof(LandingStrings.AppHomeDayOneIntro)], LandingRoutes.Home);
        Line($"{l[nameof(LandingStrings.AppHomeHowTitle)]}: " + string.Join(" ", new[]
        {
            (nameof(LandingStrings.AppHomeHowAnswer), nameof(LandingStrings.AppHomeHowAnswerText)),
            (nameof(LandingStrings.AppHomeHowPaste), nameof(LandingStrings.AppHomeHowPasteText)),
            (nameof(LandingStrings.AppHomeHowBuild), nameof(LandingStrings.AppHomeHowBuildText)),
            (nameof(LandingStrings.AppHomeHowDeploy), nameof(LandingStrings.AppHomeHowDeployText))
        }.Select((step, i) => $"{i + 1}. {l[step.Item1]}: {l[step.Item2]}")), LandingRoutes.Home);
        Line(Qa(l[nameof(LandingStrings.AppHomeQuestionBuiltOn)], l[nameof(LandingStrings.AppHomeAnswerBuiltOn), AppHomeNumbers.GitHubStars, AppHomeNumbers.Contributors, AppHomeNumbers.Downloads]), LandingRoutes.Home);

        Section("Who it is for");
        Line(Qa(l[nameof(LandingStrings.CompareQuestionWhichOne)], l[nameof(LandingStrings.CompareAnswerWhichOne)]), LandingRoutes.Compare);
        Line(Qa(l[nameof(LandingStrings.PricingQuestionCheaper)], l[nameof(LandingStrings.PricingAnswerCheaper), AppPricing.Euros(AppPricing.ProMonthly), AppPricing.Euros(AppPricing.ScaleMonthly)]), LandingRoutes.Pricing);
        Line(Qa(l[nameof(LandingStrings.AppHomeQuestionDeveloper)], l[nameof(LandingStrings.AppHomeAnswerDeveloper)]), LandingRoutes.Home);
        Line(Qa(l[nameof(LandingStrings.AppHomeQuestionSetup)], l[nameof(LandingStrings.AppHomeAnswerSetup)]), LandingRoutes.Home);
        Line(Qa(l[nameof(LandingStrings.AppHomeQuestionRunning)], l[nameof(LandingStrings.AppHomeAnswerRunning)]), LandingRoutes.Home);

        Section("The plans");
        Line(l[nameof(LandingStrings.PricingLead)], LandingRoutes.Pricing);
        Line(AppPricing.PlansNote(l), LandingRoutes.Pricing);
        foreach (var plan in AppPricing.Plans(l))
        {
            var price = plan.Period is null ? plan.Price : $"{plan.Price} {plan.Period}";
            var note = plan.Note is null ? string.Empty : $" ({plan.Note})";
            Line($"**{plan.Name}: {price}**{note}. {plan.Audience}. {string.Join("; ", plan.Includes)}.", LandingRoutes.Pricing);
        }
        Line(AppPricing.PlansMore(l), LandingRoutes.Pricing);
        foreach (var (question, answer) in AppPricing.Questions(l).Where(qa => BriefQuestions(l).Contains(qa.Question)))
        {
            Line(Qa(question, answer), LandingRoutes.Pricing);
        }

        Section("What you pay others");
        var aiPlan = AppPricing.AiPlan(l);
        Line($"**{aiPlan.Title}: {aiPlan.Value}**. {aiPlan.Text}", LandingRoutes.Pricing);
        Line(l[nameof(LandingStrings.AppHomeCostIntro)], LandingRoutes.Pricing);
        var perMonth = l[nameof(LandingStrings.AppHomeCostPerMonth)].Value;
        foreach (var item in AppHomeCostCalculator.PaidOf(l))
        {
            var optional = item.IsOptional ? $" ({l[nameof(LandingStrings.AppHomeCostOptional)]})" : string.Empty;
            var spec = item.Spec is null ? string.Empty : $" {item.Spec}.";
            // A footnote's asterisk is the text's own, not Markdown's emphasis
            Line($"**{item.Title}**{optional}: €{item.Euros} {perMonth}.{spec} {item.Text.Replace("*", @"\*", StringComparison.Ordinal)}", LandingRoutes.Pricing);
        }
        Line(l[nameof(LandingStrings.AppHomeCostFootnote)].Value.Replace("*", @"\*", StringComparison.Ordinal), LandingRoutes.Pricing);
        Line(l[nameof(LandingStrings.AppHomeCostMinimum), AppPricing.Server], LandingRoutes.Pricing);
        Line(Qa(l[nameof(LandingStrings.AppHomeQuestionMac)], l[nameof(LandingStrings.AppHomeAnswerMac)]), LandingRoutes.Home);

        Section("The license");
        md.Append("- Every project made with bit Fabric is under its license, [LICENSE.md](").Append(LicenseUrl).AppendLine("), in bit Fabric's public repository.");
        Line($"{l[nameof(LandingStrings.PricingLicenseTitle)]}: {l[nameof(LandingStrings.PricingLicenseIntro)]} " +
             string.Join(" ", AppPricing.License(l).Select(tile => $"{tile.Title}: {tile.Text}")), LandingRoutes.Pricing);
        // The improvements a month link where they are counted, as on the page, so an AI that checks the figure finds it
        Line(l[nameof(LandingStrings.AppHomeUpgradesAreYours), $"[{AppHomeNumbers.ImprovementsAMonth}]({AppHomeNumbers.ImprovementsUrl})"], LandingRoutes.Home);

        Section("Who owns what");
        Line($"{l[nameof(LandingStrings.AppHomeOwnTitle)]}. {l[nameof(LandingStrings.AppHomeOwnIntro)]} {l[nameof(LandingStrings.AppHomeOwnLine)]}", LandingRoutes.Home);
        Line(string.Join(" ", new[]
        {
            (nameof(LandingStrings.AppHomeCompareYourCode), nameof(LandingStrings.AppHomeOwnCodeText)),
            (nameof(LandingStrings.TrustWhereServer), nameof(LandingStrings.TrustWhereServerText)),
            (nameof(LandingStrings.AppHomeCompareYourUsers), nameof(LandingStrings.AppHomeOwnUsersText)),
            (nameof(LandingStrings.AppHomeOwnKeys), nameof(LandingStrings.AppHomeOwnKeysText)),
            (nameof(LandingStrings.AppHomeOwnAI), nameof(LandingStrings.AppHomeOwnAIText))
        }.Select(where => $"{l[where.Item1]}: {l[where.Item2]}")), LandingRoutes.Trust);
        Line(string.Join(" ", AppPricing.Always(l).Select(tile => $"{tile.Title}: {tile.Text}")), LandingRoutes.Pricing);
        Line($"{l[nameof(LandingStrings.AppHomeIfWeStopTitle)]}. {l[nameof(LandingStrings.AppHomeKeepsRunning)]}: " +
             string.Join("; ", new[] { nameof(LandingStrings.AppHomeKeepsRunningApp), nameof(LandingStrings.AppHomeKeepsRunningCode), nameof(LandingStrings.AppHomeKeepsRunningPipeline), nameof(LandingStrings.AppHomeKeepsRunningAI) }.Select(key => l[key].Value)) +
             $". {l[nameof(LandingStrings.AppHomeStops)]}: {l[nameof(LandingStrings.AppHomeStopsWhat)]} {l[nameof(LandingStrings.AppHomeStopsHealth)]}", LandingRoutes.Home);
        Line(Qa(l[nameof(LandingStrings.NewProjectFaqDisappears)], l[nameof(LandingStrings.NewProjectFaqDisappearsAnswer)]), LandingRoutes.NewProject);

        Section("Who makes it, and what never reaches it");
        Line($"{l[nameof(LandingStrings.TrustLead)]} {l[nameof(LandingStrings.TrustWhoIntro), FabricSite.LegalName]}", LandingRoutes.Trust);
        Line($"{l[nameof(LandingStrings.TrustCompanyName)]}: {FabricSite.LegalName}. {l[nameof(LandingStrings.TrustCompanyAddress)]}: {FabricSite.Address}. " +
             $"{l[nameof(LandingStrings.TrustCompanyKvk)]}: {FabricSite.KvkNumber}. {l[nameof(LandingStrings.TrustCompanyVat)]}: {FabricSite.VatNumber}.", LandingRoutes.Trust);
        // The trust page's table, row by row: what of a project never reaches bit Fabric by design, and where each stays
        Line($"{l[nameof(LandingStrings.TrustSeesTitle)]}, by design: " + string.Join("; ", new[]
        {
            (nameof(LandingStrings.TrustNeverHosting), nameof(LandingStrings.TrustNeverHostingText)),
            (nameof(LandingStrings.TrustNeverData), nameof(LandingStrings.TrustNeverDataText)),
            (nameof(LandingStrings.TrustNeverUsers), nameof(LandingStrings.TrustNeverUsersText)),
            (nameof(LandingStrings.TrustNeverPrompts), nameof(LandingStrings.TrustNeverPromptsText)),
            (nameof(LandingStrings.TrustNeverCode), nameof(LandingStrings.TrustNeverCodeText)),
            (nameof(LandingStrings.TrustNeverKeys), nameof(LandingStrings.TrustNeverKeysText))
        }.Select(never => $"{l[never.Item1]} ({l[never.Item2].Value.TrimEnd('.')})")) + ".", LandingRoutes.Trust);
        Line(l[nameof(LandingStrings.AppHomeHowSigned)], LandingRoutes.Home);

        Section("How it is built");
        // The founder's words of 2026-11-29, which bitfoundation/bitfabric#146 puts on /features as a localized string; once both
        // are merged, this line reads that string instead.
        Line("The app's UI runs in the browser and, in the apps, in a WebView, so HTML, CSS and JavaScript work there, and so does C# .NET: " +
             "in the browser through WebAssembly, natively in the apps. Outside the browser its code runs natively, so Java and Kotlin " +
             "libraries work on Android, and Swift and Objective-C libraries on iPhone, iPad and Mac. Packages install straight from NuGet " +
             "and npm, Android libraries straight from Maven, and Swift and Objective-C libraries come in through a binding.", LandingRoutes.Features);

        md.AppendLine().AppendLine("## Read more").AppendLine();
        md.Append("- Every page in full, one after another: [llms-full.txt](").Append(site).AppendLine("/llms-full.txt)");
        md.Append("- The site's index: [llms.txt](").Append(site).AppendLine("/llms.txt)");

        return md.ToString().ReplaceLineEndings("\n");
    }

    /// <summary>The questions of /pricing the brief keeps: which paid plan, the free license, stopping, open source, clients, the refund and a license for life.</summary>
    private static string[] BriefQuestions(IStringLocalizer<LandingStrings> l) =>
    [
        l[nameof(LandingStrings.PricingQuestionWhichPlan)],
        l[nameof(LandingStrings.PricingQuestionFirstProject)],
        l[nameof(LandingStrings.PricingQuestionFreeLicense)],
        l[nameof(LandingStrings.PricingQuestionStop)],
        l[nameof(LandingStrings.PricingQuestionOpenSource)],
        l[nameof(LandingStrings.PricingQuestionClients)],
        l[nameof(LandingStrings.PricingQuestionRefund)],
        l[nameof(LandingStrings.PricingQuestionForLife)]
    ];
}
