using System.Text.Json.Nodes;
using Bit.Fabric.Client.Core.Components.Pages.Home.Parts;

namespace Bit.Fabric.Client.Core.Components.Pages.Home;

/// <summary>
/// bitfabric.co/feature-audit: Feature Audit, the free skill a project's own AI agent runs to find the features today's apps are
/// expected to have that the project lacks. It introduces the skill, not bit Fabric: why apps have a new standard, what it
/// checks, that only the visitor's own AI reads the code, and how to install and run it. Its end can fill the screen with a QR
/// code of its own address, for showing it at a talk or a stand.
/// </summary>
public partial class FeatureAuditPage
{
    [AutoInject] private Clipboard clipboard = default!;

    /// <summary>The line copied last, which its button says was copied.</summary>
    private string? copied;

    /// <summary>Whether the QR code fills the screen, for phones a few metres away.</summary>
    private bool isQrLarge;

    private static string GitHubUrl => AppFeatureAuditGuide.RepositoryUrl;

    /// <summary>A place on this page, with the page's own path: the site's base address is its root, so a bare #anchor leads home.</summary>
    private string InPage(string anchor) => $"{new Uri(NavigationManager.Uri).AbsolutePath}#{anchor}";

    /// <summary>What the skill is, around {0}, where its name goes.</summary>
    private string[] IntroParts => Localizer["{0} is a free skill your own AI agent runs on your project. It checks the code against nearly 500 features today's apps are expected to have, from two-step sign-in and force update to push notifications and GDPR rights, and shows you on one page what is missing and what to add first."].Value.Split("{0}");

    private string AskLine => Localizer["Install the Feature Audit skill from {0}: put its files in a feature-audit folder where you read your skills.", AppFeatureAuditGuide.RepositoryUrl];

    private async Task Copy(string text)
    {
        await clipboard.WriteText(text);
        copied = text;
    }

    /// <summary>Why the bar moved: building got fast, so users expect more, and checking all of it got within reach.</summary>
    private AppHomeTile[] Why =>
    [
        new(BitIconName.Rocket, Localizer["Building got fast"],
            Localizer["An AI agent turns an idea into a working app in days, for your customers and your competitors as much as for you."]),
        new(BitIconName.FavoriteStar, Localizer["Expectations went up"],
            Localizer["Two-step sign-in, an app on every platform, notifications, offline use, a copy of their data on request, a status page when something breaks: what only the best products had is what users now expect."]),
        new(BitIconName.CheckList, Localizer["Checking got within reach"],
            Localizer["The same AI can go through all of it on your own code in one sitting, without hiring anyone, and tell you what is missing before your users do."])
    ];

    /// <summary>The checklist's groups, each with a few of its features.</summary>
    private (string Icon, string Name, string Examples)[] Groups =>
    [
        (BitIconName.Devices3, Localizer["Platforms & devices"], Localizer["Web, Android, iOS, Windows and macOS apps, deep links, installable web app"]),
        (BitIconName.Fingerprint, Localizer["Identity"], Localizer["Password reset, two-step sign-in, passkeys, social sign-in, delete my account"]),
        (BitIconName.Permissions, Localizer["Access & tenants"], Localizer["Roles, every action checked on the server, multi-tenancy"]),
        (BitIconName.Database, Localizer["Data & storage"], Localizer["Migrations, server-side validation, edit conflicts, file storage"]),
        (BitIconName.Server, Localizer["Backend & APIs"], Localizer["Background and scheduled jobs, real-time updates, retries"]),
        (BitIconName.ChatBot, Localizer["AI features"], Localizer["An assistant that takes actions within the user's rights, streaming, speech"]),
        (BitIconName.Translate, Localizer["Experience & languages"], Localizer["Responsive screens, languages, accessibility, dark mode"]),
        (BitIconName.Ringer, Localizer["Messaging"], Localizer["Transactional emails, push notifications, text messages"]),
        (BitIconName.PaymentCard, Localizer["Payments"], Localizer["Subscriptions, invoices, VAT, payment events handled"]),
        (BitIconName.ViewDashboard, Localizer["Admin & support"], Localizer["Admin panel, user management, audit log"]),
        (BitIconName.Shield, Localizer["Security"], Localizer["Safe output, injection-safe queries, secrets kept out of the code"]),
        (BitIconName.Lock, Localizer["Privacy & compliance"], Localizer["Privacy policy, cookie consent, see, download and erase my data"]),
        (BitIconName.Health, Localizer["Observability"], Localizer["Logs in one place, error tracking, health checks, uptime"]),
        (BitIconName.ProductRelease, Localizer["Releases & updates"], Localizer["Force update, update prompt, feature flags"]),
        (BitIconName.SpeedHigh, Localizer["Performance & scale"], Localizer["Fast first screen, CDN, compression, lazy loading"]),
        (BitIconName.Search, Localizer["SEO & growth"], Localizer["Pages search engines read, link previews, sitemap, analytics"]),
        (BitIconName.TestBeaker, Localizer["Testing & quality"], Localizer["Unit, integration and UI tests, checks before merging"]),
        (BitIconName.Deploy, Localizer["DevOps & delivery"], Localizer["CI/CD, a test environment, your domain, containers"]),
        (BitIconName.Robot, Localizer["AI-ready development"], Localizer["Instructions and skills for AI agents, not tied to one AI company"]),
        (BitIconName.PlugConnected, Localizer["Integrations & collaboration"], Localizer["Slack and Teams, Zapier and n8n, calendar sync"]),
        (BitIconName.Puzzle, Localizer["Architecture"], Localizer["One codebase for every platform, one component library"])
    ];

    /// <summary>
    /// What happens to the visitor's code: their own AI reads it, on their AI provider's terms, and nothing about the review
    /// reaches bit Fabric, unless the visitor says yes to the fit check it offers at the end.
    /// </summary>
    private AppHomeTile[] Privacy =>
    [
        new(BitIconName.Robot, Localizer["Your own AI reads it"], Localizer["The agent you already use reads your code, on your AI provider's terms, as on any other task. The skill brings in no one else."]),
        new(BitIconName.BlockedSite, Localizer["Nothing reaches us"], Localizer["No telemetry and no logs on our side: nothing about the review is sent to us. Only the fit check it offers at the end asks us, if you say yes, and it never sends your code."]),
        new(BitIconName.View, Localizer["It only reads"], Localizer["It doesn't install, build, run or deploy anything, and changes none of your files."]),
        new(BitIconName.FileHTML, Localizer["A file on your computer"], Localizer["The report is one HTML file your agent saves on your computer and opens in your browser."])
    ];

    private (string Question, string Answer)[] Questions =>
    [
        (Localizer["Is it free?"],
            Localizer["Yes. Running it uses your own AI agent, so it counts on your AI plan or API usage like any other task you give it."]),
        (Localizer["Which languages and stacks does it work with?"],
            Localizer["Any. It reads what is there, whether you wrote it by hand, built it with an AI agent or made it on a hosted builder such as Lovable, Bolt, Replit, Base44 or v0. A hosted builder keeps your code on its platform: export it to GitHub or download it first, and the skill tells you how."]),
        (Localizer["Does my app need all of it before it goes live?"],
            Localizer["No. A first version needs what its first users can't do without. The weights show what matters most, so you add the rest as your app grows, whatever stage it's at."]),
        (Localizer["Does it change my code?"],
            Localizer["No. It only reads your files. The one file it writes is its report, which it keeps out of what git picks up."]),
        (Localizer["Why do some features say to check them yourself?"],
            Localizer["Some things don't live in code: whether backups run at your hosting provider, a penetration test, a status page, your email's DNS records. Your own AI agent can plan and check these too, but it needs more than your source code for them, so they're outside this skill. The report lists them apart, says where each is decided, and leaves them out of the score."]),
        (Localizer["How is the score worked out?"],
            Localizer["Every feature has a weight, from 1 for nice to have to 5 for users or the business being hurt without it. Each group's score counts what your project has by that weight, the way Lighthouse scores a page."]),
        (Localizer["Who makes it?"],
            Localizer["The team behind bit Fabric. It lives in bit Fabric's public repository on GitHub, where you can read every line of it before you run it."]),
        (Localizer["What does it offer at the end?"],
            Localizer["To check, as a skeptical reviewer, whether bit Fabric fits your project, and its verdict can be no. Only if you say yes, your AI asks bit Fabric's public MCP server, with a short description of your business and your app, never your code or anything that names you, and reads bit Fabric's license and code on GitHub before it judges. bit Fabric keeps the concerns it was asked about, anonymized, and nothing of its answer."])
    ];

    /// <summary>The page as JSON-LD: the page, the skill's source code on GitHub, and the way back to the home page.</summary>
    private string BuildJsonLd()
    {
        var siteUrl = AppHomeJsonLd.SiteUrlOf(NavigationManager);
        var skillId = $"{siteUrl}/#feature-audit";
        var title = Localizer["Feature Audit: check your app against the new standard, with your own AI"].Value;
        var description = Localizer["A free skill for your own AI agent. It checks your project against nearly 500 features today's apps are expected to have and shows what is missing, on your own computer."].Value;

        var skill = new JsonObject
        {
            ["@type"] = "SoftwareSourceCode",
            ["@id"] = skillId,
            ["name"] = "Feature Audit",
            ["description"] = description,
            ["codeRepository"] = AppFeatureAuditGuide.RepositoryUrl,
            ["url"] = CanonicalUrl,
            ["publisher"] = AppHomeJsonLd.Ref(AppHomeJsonLd.OrganizationId(siteUrl))
        };

        return AppHomeJsonLd.Document(
            AppHomeJsonLd.WebPage(CanonicalUrl, siteUrl, title, description, skillId),
            skill,
            AppHomeJsonLd.Breadcrumb(CanonicalUrl, siteUrl, Localizer[nameof(AppStrings.Home)], "Feature Audit"));
    }
}
