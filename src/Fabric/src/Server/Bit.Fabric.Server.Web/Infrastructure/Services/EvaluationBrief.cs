using System.Text;
using Bit.Fabric.Client.Core.Components;
using Bit.Fabric.Client.Core.Components.Pages.Home;
using Bit.Fabric.Client.Core.Components.Pages.Home.Parts;

namespace Bit.Fabric.Server.Web.Infrastructure.Services;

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

    public static string Markdown(IStringLocalizer<AppStrings> l, Uri origin, string publicMcp, DateTimeOffset now)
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
        Line($"{l[nameof(AppStrings.HomePageTitle)]} {l[nameof(AppStrings.DescriptionMetaTagValue)]}", PageUrls.Home);
        Line(l[nameof(AppStrings.AppHomeHeroLead)], PageUrls.Home);
        Line(l[nameof(AppStrings.AppHomeDayOneIntro)], PageUrls.Home);
        Line($"{l[nameof(AppStrings.AppHomeHowTitle)]}: " + string.Join(" ", new[]
        {
            (nameof(AppStrings.AppHomeHowAnswer), nameof(AppStrings.AppHomeHowAnswerText)),
            (nameof(AppStrings.AppHomeHowPaste), nameof(AppStrings.AppHomeHowPasteText)),
            (nameof(AppStrings.AppHomeHowBuild), nameof(AppStrings.AppHomeHowBuildText)),
            (nameof(AppStrings.AppHomeHowDeploy), nameof(AppStrings.AppHomeHowDeployText))
        }.Select((step, i) => $"{i + 1}. {l[step.Item1]}: {l[step.Item2]}")), PageUrls.Home);
        Line(Qa(l[nameof(AppStrings.AppHomeQuestionBuiltOn)], l[nameof(AppStrings.AppHomeAnswerBuiltOn), AppHomeNumbers.GitHubStars, AppHomeNumbers.Contributors, AppHomeNumbers.Downloads]), PageUrls.Home);

        Section("Who it is for");
        Line(Qa(l[nameof(AppStrings.CompareQuestionWhichOne)], l[nameof(AppStrings.CompareAnswerWhichOne)]), PageUrls.Compare);
        Line(Qa(l[nameof(AppStrings.PricingQuestionCheaper)], l[nameof(AppStrings.PricingAnswerCheaper), AppPricing.Euros(AppPricing.ProMonthly), AppPricing.Euros(AppPricing.ScaleMonthly)]), PageUrls.Pricing);
        Line(Qa(l[nameof(AppStrings.AppHomeQuestionDeveloper)], l[nameof(AppStrings.AppHomeAnswerDeveloper)]), PageUrls.Home);
        Line(Qa(l[nameof(AppStrings.AppHomeQuestionSetup)], l[nameof(AppStrings.AppHomeAnswerSetup)]), PageUrls.Home);
        Line(Qa(l[nameof(AppStrings.AppHomeQuestionRunning)], l[nameof(AppStrings.AppHomeAnswerRunning)]), PageUrls.Home);

        Section("The plans");
        Line(l[nameof(AppStrings.PricingLead)], PageUrls.Pricing);
        Line(AppPricing.PlansNote(l), PageUrls.Pricing);
        foreach (var plan in AppPricing.Plans(l))
        {
            var price = plan.Period is null ? plan.Price : $"{plan.Price} {plan.Period}";
            var note = plan.Note is null ? string.Empty : $" ({plan.Note})";
            Line($"**{plan.Name}: {price}**{note}. {plan.Audience}. {string.Join("; ", plan.Includes)}.", PageUrls.Pricing);
        }
        Line(AppPricing.PlansMore(l), PageUrls.Pricing);
        foreach (var (question, answer) in AppPricing.Questions(l).Where(qa => BriefQuestions(l).Contains(qa.Question)))
        {
            Line(Qa(question, answer), PageUrls.Pricing);
        }

        Section("What you pay others");
        var aiPlan = AppPricing.AiPlan(l);
        Line($"**{aiPlan.Title}: {aiPlan.Value}**. {aiPlan.Text}", PageUrls.Pricing);
        Line(l[nameof(AppStrings.AppHomeCostIntro)], PageUrls.Pricing);
        var perMonth = l[nameof(AppStrings.AppHomeCostPerMonth)].Value;
        foreach (var item in AppHomeCostCalculator.PaidOf(l))
        {
            var optional = item.IsOptional ? $" ({l[nameof(AppStrings.AppHomeCostOptional)]})" : string.Empty;
            var spec = item.Spec is null ? string.Empty : $" {item.Spec}.";
            // A footnote's asterisk is the text's own, not Markdown's emphasis
            Line($"**{item.Title}**{optional}: €{item.Euros} {perMonth}.{spec} {item.Text.Replace("*", @"\*", StringComparison.Ordinal)}", PageUrls.Pricing);
        }
        Line(l[nameof(AppStrings.AppHomeCostFootnote)].Value.Replace("*", @"\*", StringComparison.Ordinal), PageUrls.Pricing);
        Line(l[nameof(AppStrings.AppHomeCostMinimum), AppPricing.Server], PageUrls.Pricing);
        Line(Qa(l[nameof(AppStrings.AppHomeQuestionMac)], l[nameof(AppStrings.AppHomeAnswerMac)]), PageUrls.Home);

        Section("The license");
        md.Append("- Every project made with bit Fabric is under its license, [LICENSE.md](").Append(LicenseUrl).AppendLine("), in bit Fabric's public repository.");
        Line($"{l[nameof(AppStrings.PricingLicenseTitle)]}: {l[nameof(AppStrings.PricingLicenseIntro)]} " +
             string.Join(" ", AppPricing.License(l).Select(tile => $"{tile.Title}: {tile.Text}")), PageUrls.Pricing);
        // The improvements a month link where they are counted, as on the page, so an AI that checks the figure finds it
        Line(l[nameof(AppStrings.AppHomeUpgradesAreYours), $"[{AppHomeNumbers.ImprovementsAMonth}]({AppHomeNumbers.ImprovementsUrl})"], PageUrls.Home);

        Section("Who owns what");
        Line($"{l[nameof(AppStrings.AppHomeOwnTitle)]}. {l[nameof(AppStrings.AppHomeOwnIntro)]} {l[nameof(AppStrings.AppHomeOwnLine)]}", PageUrls.Home);
        Line(string.Join(" ", new[]
        {
            (nameof(AppStrings.AppHomeCompareYourCode), nameof(AppStrings.AppHomeOwnCodeText)),
            (nameof(AppStrings.TrustWhereServer), nameof(AppStrings.TrustWhereServerText)),
            (nameof(AppStrings.AppHomeCompareYourUsers), nameof(AppStrings.AppHomeOwnUsersText)),
            (nameof(AppStrings.AppHomeOwnKeys), nameof(AppStrings.AppHomeOwnKeysText)),
            (nameof(AppStrings.AppHomeOwnAI), nameof(AppStrings.AppHomeOwnAIText))
        }.Select(where => $"{l[where.Item1]}: {l[where.Item2]}")), PageUrls.Trust);
        Line(string.Join(" ", AppPricing.Always(l).Select(tile => $"{tile.Title}: {tile.Text}")), PageUrls.Pricing);
        Line($"{l[nameof(AppStrings.AppHomeIfWeStopTitle)]}. {l[nameof(AppStrings.AppHomeKeepsRunning)]}: " +
             string.Join("; ", new[] { nameof(AppStrings.AppHomeKeepsRunningApp), nameof(AppStrings.AppHomeKeepsRunningCode), nameof(AppStrings.AppHomeKeepsRunningPipeline), nameof(AppStrings.AppHomeKeepsRunningAI) }.Select(key => l[key].Value)) +
             $". {l[nameof(AppStrings.AppHomeStops)]}: {l[nameof(AppStrings.AppHomeStopsWhat)]} {l[nameof(AppStrings.AppHomeStopsHealth)]}", PageUrls.Home);
        Line(Qa(l[nameof(AppStrings.NewProjectFaqDisappears)], l[nameof(AppStrings.NewProjectFaqDisappearsAnswer)]), PageUrls.NewProject);

        Section("Who makes it, and what never reaches it");
        Line($"{l[nameof(AppStrings.TrustLead)]} {l[nameof(AppStrings.TrustWhoIntro), FabricSite.LegalName]}", PageUrls.Trust);
        Line($"{l[nameof(AppStrings.TrustCompanyName)]}: {FabricSite.LegalName}. {l[nameof(AppStrings.TrustCompanyAddress)]}: {FabricSite.Address}. " +
             $"{l[nameof(AppStrings.TrustCompanyKvk)]}: {FabricSite.KvkNumber}. {l[nameof(AppStrings.TrustCompanyVat)]}: {FabricSite.VatNumber}.", PageUrls.Trust);
        // The trust page's table, row by row: what of a project never reaches bit Fabric by design, and where each stays
        Line($"{l[nameof(AppStrings.TrustSeesTitle)]}, by design: " + string.Join("; ", new[]
        {
            (nameof(AppStrings.TrustNeverHosting), nameof(AppStrings.TrustNeverHostingText)),
            (nameof(AppStrings.TrustNeverData), nameof(AppStrings.TrustNeverDataText)),
            (nameof(AppStrings.TrustNeverUsers), nameof(AppStrings.TrustNeverUsersText)),
            (nameof(AppStrings.TrustNeverPrompts), nameof(AppStrings.TrustNeverPromptsText)),
            (nameof(AppStrings.TrustNeverCode), nameof(AppStrings.TrustNeverCodeText)),
            (nameof(AppStrings.TrustNeverKeys), nameof(AppStrings.TrustNeverKeysText))
        }.Select(never => $"{l[never.Item1]} ({l[never.Item2].Value.TrimEnd('.')})")) + ".", PageUrls.Trust);
        Line(l[nameof(AppStrings.AppHomeHowSigned)], PageUrls.Home);

        Section("How it is built");
        // The founder's words of 2026-11-29, which bitfoundation/bitfabric#146 puts on /features as a localized string; once both
        // are merged, this line reads that string instead.
        Line("The app's UI runs in the browser and, in the apps, in a WebView, so HTML, CSS and JavaScript work there, and so does C# .NET: " +
             "in the browser through WebAssembly, natively in the apps. Outside the browser its code runs natively, so Java and Kotlin " +
             "libraries work on Android, and Swift and Objective-C libraries on iPhone, iPad and Mac. Packages install straight from NuGet " +
             "and npm, Android libraries straight from Maven, and Swift and Objective-C libraries come in through a binding.", PageUrls.Features);

        md.AppendLine().AppendLine("## Read more").AppendLine();
        md.Append("- Every page in full, one after another: [llms-full.txt](").Append(site).AppendLine("/llms-full.txt)");
        md.Append("- The site's index: [llms.txt](").Append(site).AppendLine("/llms.txt)");

        return md.ToString().ReplaceLineEndings("\n");
    }

    /// <summary>The questions of /pricing the brief keeps: which paid plan, the free license, stopping, open source, clients, the refund and a license for life.</summary>
    private static string[] BriefQuestions(IStringLocalizer<AppStrings> l) =>
    [
        l[nameof(AppStrings.PricingQuestionWhichPlan)],
        l[nameof(AppStrings.PricingQuestionFirstProject)],
        l[nameof(AppStrings.PricingQuestionFreeLicense)],
        l[nameof(AppStrings.PricingQuestionStop)],
        l[nameof(AppStrings.PricingQuestionOpenSource)],
        l[nameof(AppStrings.PricingQuestionClients)],
        l[nameof(AppStrings.PricingQuestionRefund)],
        l[nameof(AppStrings.PricingQuestionForLife)]
    ];
}
