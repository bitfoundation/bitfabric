using System.Net;
using Bit.Fabric.Client.Core.Components;
using Bit.Fabric.Client.Core.Components.Pages.Home;
using Bit.Fabric.Client.Core.Components.Pages.Home.Parts;
using Bit.Fabric.Server.Web.Infrastructure.Services;
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// What a customer's AI found the site saying two ways when it weighed bit Fabric (bitfabric-internal/specs/product.md,
/// Decisions, 2026-11-29), said one way everywhere: what of a project never reaches bit Fabric, the server's price, the free disk
/// space, no example month resting on guessed AI costs, what a project is, and what happens if bit Fabric stops issuing
/// licenses, on the site and in LICENSE.md.
/// </summary>
public partial class HomePageSeoTests
{
    /// <summary>
    /// What the site says of a project's privacy is what never reaches bit Fabric by design: its code, its data, its users and
    /// its prompts, in English and Persian alike. No text says what bit Fabric sees of a new project, such as its name, or that
    /// an app's logs and errors never reach it, or that it reads only an app's health, now that telemetry is part of the plans.
    /// </summary>
    [TestMethod]
    public async Task TheSite_Should_SayWhatNeverReachesBitFabric_TheSameWayEverywhere()
    {
        foreach (var culture in new[] { "en-US", "fa-IR" })
        {
            var info = new CultureInfo(culture);
            string Text(string key) => AppStrings.ResourceManager.GetString(key, info)!;

            var never = culture is "en-US" ? "code, its data, its users and its prompts never reach bit Fabric" : "کد، داده، کاربران و promptهای پروژه‌تان هرگز به bit Fabric نمی‌رسند";
            Assert.Contains(never, Text(nameof(AppStrings.NewProjectPrivacy)), $"The line under the command ({culture})");
            var answer = culture is "en-US" ? "its code, its data, its users and its prompts" : "کد، داده، کاربران و promptهایش";
            Assert.Contains(answer, Text(nameof(AppStrings.NewProjectFaqNeverReachesAnswer)), $"What of my project never reaches bit Fabric? ({culture})");
        }

        foreach (var (key, value) in EnglishTexts())
        {
            Assert.DoesNotMatchRegex(@"(?i)keeps nothing\b.*\bname|\bnot (its|your project's) name\b|never kept", value, $"{key} says nothing of keeping nothing of a project.");
            Assert.DoesNotMatchRegex(@"(?i)sees? (the|your) project's name|\blogs\b[^.]*\bnever\b|\bnever\b[^.]*\blogs\b|reads only its health|reads nothing else|only (sees|reads) your app's health", value, $"{key} says nothing of what reaches bit Fabric, nor that logs never do.");
        }

        await using var server = await StartPrerenderingServer();
        using var client = NoRedirectClient(server);
        var newProject = WebUtility.HtmlDecode(WithoutScripts(await GetPage(server, Googlebot, $"/en-US{PageUrls.NewProject}")));
        var llms = await client.GetStringAsync("/llms.txt", TestContext.CancellationToken);
        var brief = await client.GetStringAsync(EvaluationBrief.MarkdownUrl, TestContext.CancellationToken);

        foreach (var (text, where) in new[] { (newProject, "/new"), (llms, "llms.txt"), (brief, "/evaluate.txt") })
        {
            Assert.DoesNotContain("keeps nothing", text, StringComparison.OrdinalIgnoreCase, $"{where} says nothing of keeping nothing.");
        }
        Assert.Contains(AppStrings.NewProjectFaqNeverReachesAnswer, newProject);
        Assert.Contains("by design its code, its data, its users and its prompts never reach bit Fabric", llms);
        Assert.Contains($"{AppStrings.TrustNeverUsers} ({AppStrings.TrustNeverUsersText.TrimEnd('.')})", brief, "The brief says what never reaches bit Fabric, as /trust does.");
    }

    /// <summary>
    /// The server is about €5 a month wherever a page names it, from one constant, and so is the server on this site's own
    /// bill; the price of telemetry beyond a plan says it is per GB of telemetry.
    /// </summary>
    [TestMethod]
    public async Task EveryServerPrice_Should_ComeFromOneConstant_AndSayAboutFiveEuros()
    {
        Assert.AreEqual(5, AppPricing.ServerMonthly);
        Assert.AreEqual("€5", AppPricing.Server);

        foreach (var (key, value) in EnglishTexts())
        {
            Assert.DoesNotMatchRegex(@"€\s?4\b(?!\.)|from about €|\b4 €", value, $"{key} names no other price for the server.");
        }
        foreach (var key in new[]
        {
            nameof(AppStrings.AppHomeCostMinimum), nameof(AppStrings.NewProjectFaqCostAnswer), nameof(AppStrings.CompareCostText), nameof(AppStrings.CompareOursCost),
            nameof(AppStrings.CompareGapServerTitle), nameof(AppStrings.CompareAnswerCheaper), nameof(AppStrings.ForCostServerValue), nameof(AppStrings.CostAnswerPay),
            nameof(AppStrings.PricingSavingWhyServer)
        })
        {
            foreach (var culture in new[] { "en-US", "fa-IR" })
            {
                Assert.Contains("{0}", AppStrings.ResourceManager.GetString(key, new CultureInfo(culture))!, $"{key} ({culture}) takes the server's price from AppPricing.");
            }
            Assert.Contains("about {0} a month", AppStrings.ResourceManager.GetString(key, new CultureInfo("en-US"))!, StringComparison.OrdinalIgnoreCase, $"{key} says about {{0}} a month.");
        }

        await using var server = await StartPrerenderingServer();
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new("en-US");
        var localizer = server.WebApp.Services.GetRequiredService<IStringLocalizer<AppStrings>>();
        var bill = AppHomeCostCalculator.PaidOf(localizer);
        Assert.AreEqual(AppPricing.ServerMonthly, bill.Single(item => item.Id is "server").Euros, "This site's own server costs what every page says.");

        var serverLine = $"about {AppPricing.Server} a month";
        foreach (var page in new[] { "/", PageUrls.Pricing, PageUrls.Cost, PageUrls.CompareLovable, PageUrls.ForClaudeCode, PageUrls.NewProject })
        {
            var text = WebUtility.HtmlDecode(WithoutScripts(await GetPage(server, Googlebot, $"/en-US{page}")));
            Assert.Contains(serverLine, text, StringComparison.OrdinalIgnoreCase, $"{page} says the server is {serverLine}.");
            Assert.DoesNotMatchRegex(@"€4\b(?!\.)", text, $"{page} names no other price for the server.");
        }

        using var client = NoRedirectClient(server);
        var llms = await client.GetStringAsync("/llms.txt", TestContext.CancellationToken);
        Assert.Contains($"a Linux server, {serverLine}, and a domain", llms);
        Assert.Contains($"bitfabric.co itself runs on €{bill.Where(item => item.StartsOn).Sum(item => item.Euros)} a month", llms, "llms.txt totals this site's bill as the calculator does.");
        Assert.DoesNotMatchRegex(@"€4\b", llms);

        // The price of telemetry beyond a plan is said per GB of telemetry, wherever it is
        foreach (var text in new[] { AppPricing.PlansMore(localizer), AppPricing.Questions(localizer).Single(qa => qa.Question == AppStrings.PricingQuestionMore).Answer })
        {
            Assert.Contains($"Telemetry beyond your plan is {AppPricing.Euros(AppPricing.ExtraTelemetryGb)} per GB a month", text);
        }

        // The home page's Markdown copy keeps the server's price apart from its spec, rather than running them together
        var home = await client.GetStringAsync(PageMarkdown.MarkdownUrl(PageUrls.Home), TestContext.CancellationToken);
        Assert.Contains($"{AppPricing.Server} {AppStrings.AppHomeCostServerSpec}", home, "The server's price and its spec read apart.");
    }

    /// <summary>/new names one free disk space for a project without native apps: the summary's, the computer's needs and the FAQ's.</summary>
    [TestMethod]
    public async Task TheNewProjectPage_Should_NameOneFreeDiskSpace()
    {
        await using var server = await StartPrerenderingServer();
        var text = WebUtility.HtmlDecode(WithoutScripts(await GetPage(server, Googlebot, $"/en-US{PageUrls.NewProject}")));

        var spaces = Regex.Matches(text, @"(?<gb>\d+) GB of free space").Select(match => match.Groups["gb"].Value).ToArray();
        Assert.IsGreaterThan(1, spaces.Length, "The page names the free space more than once.");
        Assert.HasCount(1, spaces.Distinct(), $"The page names one free space, not {string.Join(" and ", spaces.Distinct())}.");
        Assert.DoesNotContain("about 20 GB", text);
    }

    /// <summary>
    /// The example month that put a hosted builder's €270 against bit Fabric's €114.40, whose saving rested on what we guessed
    /// the visitor's AI costs, is gone from /pricing, /pricing.txt, llms.txt and /evaluate.txt.
    /// </summary>
    [TestMethod]
    public async Task TheExampleMonth_Should_BeGoneEverywhere()
    {
        await using var server = await StartPrerenderingServer();
        using var client = NoRedirectClient(server);

        foreach (var (text, where) in new[]
        {
            (WebUtility.HtmlDecode(WithoutScripts(await GetPage(server, Googlebot, $"/en-US{PageUrls.Pricing}"))), "/pricing"),
            (await client.GetStringAsync(AppPricing.MarkdownUrl, TestContext.CancellationToken), "/pricing.txt"),
            (await client.GetStringAsync("/llms.txt", TestContext.CancellationToken), "llms.txt"),
            (await client.GetStringAsync(EvaluationBrief.MarkdownUrl, TestContext.CancellationToken), "/evaluate.txt")
        })
        {
            foreach (var figure in new[] { "€270", "€114.40", "€155.60", "€4.40", "example month", "You keep €" })
            {
                Assert.DoesNotContain(figure, text, StringComparison.OrdinalIgnoreCase, $"{where} says nothing of \"{figure}\".");
            }
        }
    }

    /// <summary>
    /// What a project is, in the founder's words of 2026-11-29: one app made from our project template with all its parts, in
    /// every environment, and a new app made from it, however it was made, a new project. /pricing and LICENSE.md say it the
    /// same way.
    /// </summary>
    [TestMethod]
    public async Task AProject_Should_BeDefinedTheSameWay_OnPricingAndInLicenseMd()
    {
        const string definition = "A project is one app made from our project template, which has Android, iOS, Windows, macOS and web apps, a server, a landing page, a Workbench and automated tests, running in every environment, such as Test and Production.";
        const string separate = "A new app made from it, by copying and renaming it, or made from the project template with our CLI or any other CLI, is a new project and needs a license of its own.";

        await using var server = await StartPrerenderingServer();
        var pricing = WebUtility.HtmlDecode(WithoutScripts(await GetPage(server, Googlebot, $"/en-US{PageUrls.Pricing}")));
        Assert.Contains(definition, pricing);
        Assert.Contains(separate, pricing);

        var license = Regex.Replace(LicenseMd(), @"\s+", " ");
        Assert.Contains(definition, license);
        Assert.Contains(separate, license);
    }

    /// <summary>
    /// If bit Fabric stops issuing licenses for 90 days in a row without passing them to another company, every project may keep
    /// being developed without one: /terms, LICENSE.md and /new's "What if bit Fabric disappears?" say so. LICENSE.md's lines
    /// say what they do, rather than that they never take anything away, which clause 3 contradicted.
    /// </summary>
    [TestMethod]
    public async Task IfBitFabricStopsLicensing_Should_BeOnTheTerms_InLicenseMd_AndOnNew()
    {
        const string clause = "If, for 90 days in a row, we don't issue licenses and haven't passed the licensing of bit Fabric to another company, every project may keep being developed without a license";

        var license = Regex.Replace(LicenseMd(), @"\s+", " ");
        Assert.Contains($"5. {clause}, and its license key functionality no longer limits it.", license);
        Assert.Contains("They say what the license key protects and what a license is for, and they add to what you may do.", license);
        Assert.DoesNotContain("never take anything away", license);

        await using var server = await StartPrerenderingServer();
        var terms = Regex.Replace(WebUtility.HtmlDecode(WithoutScripts(await GetPage(server, Googlebot, $"/en-US{PageUrls.Terms}"))), @"\s+", " ");
        Assert.Contains(clause, terms);

        var newProject = WebUtility.HtmlDecode(WithoutScripts(await GetPage(server, Googlebot, $"/en-US{PageUrls.NewProject}")));
        Assert.Contains(AppStrings.NewProjectFaqDisappearsAnswer, newProject);
        Assert.Contains(clause.Replace("If, for", "if, for", StringComparison.Ordinal), AppStrings.NewProjectFaqDisappearsAnswer);
        Assert.Contains("۹۰ روز پشت سر هم", AppStrings.ResourceManager.GetString(nameof(AppStrings.NewProjectFaqDisappearsAnswer), new CultureInfo("fa-IR"))!);
    }

    /// <summary>Every English text of the site, by its key.</summary>
    private static IEnumerable<(string Key, string Value)> EnglishTexts() =>
        AppStrings.ResourceManager.GetResourceSet(CultureInfo.InvariantCulture, true, true)!
            .Cast<System.Collections.DictionaryEntry>()
            .Where(entry => entry.Value is string)
            .Select(entry => ((string)entry.Key, (string)entry.Value!));

    /// <summary>The license of every project, LICENSE.md at the root of this repository.</summary>
    private static string LicenseMd()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var license = Path.Combine(folder.FullName, "LICENSE.md");
            if (File.Exists(license) && Directory.Exists(Path.Combine(folder.FullName, "src", "Cli")))
                return File.ReadAllText(license);
        }

        throw new FileNotFoundException("LICENSE.md isn't in a folder above the tests.");
    }
}
