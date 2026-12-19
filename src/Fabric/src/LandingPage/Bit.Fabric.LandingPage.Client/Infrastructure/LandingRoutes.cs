using System.Collections.Frozen;
using System.Reflection;

namespace Bit.Fabric.LandingPage.Client.Infrastructure;

// [mirror] the site's addresses - keep in sync with:
// - src/Shared/PageUrls.cs (the same addresses, which the app links to on the landing page and the assistant describes)
// [NoIndex] keeps a page out of search engines and [NotInSitemap] keeps an indexable page out of sitemap.xml.
public static class LandingRoutes
{
    public const string Home = "/";

    public const string Features = "/features";

    /// <summary>Everything about bit Fabric on one page, the home page as it was until 2026-11-18. In no menu (bitfabric-internal/specs/home-page.md).</summary>
    public const string Contents = "/contents";

    /// <summary>What bit Fabric costs today and what the visitor pays others (bitfabric-internal/specs/home-page.md, 2026-11-19); <c>/pricing.txt</c> is the same as Markdown.</summary>
    public const string Pricing = "/pricing";

    /// <summary>Who makes bit Fabric and what it sees and never sees of a project (bitfabric-internal/specs/home-page.md, 2026-11-19).</summary>
    public const string Trust = "/trust";

    /// <summary>
    /// Why a real app costs less with bit Fabric (bitfabric-internal/specs/home-page.md, "The cost page", 2026-11-21): judge
    /// the cost of the project, not the price of a token, in three steps (tokens per task, tokens per project, so the project
    /// costs less);
    /// <c>/cost.txt</c> is the same as Markdown.
    /// </summary>
    public const string Cost = "/cost";

    /// <summary>
    /// bit CLI, the tool every project is made and kept with: what each command does for the visitor, how their AI agent runs
    /// them, how to install it and how to check the build they run. bitplatform.dev's own bit CLI page leads here.
    /// <c>/cli.txt</c> is the same as Markdown.
    /// </summary>
    public const string Cli = "/cli";

    /// <summary>
    /// Feature Audit, the free skill a project's own AI agent runs to see which features today's apps are expected to have that the
    /// project lacks: why it matters, what it checks, how to install and run it. The skill is <c>skills/feature-audit</c> at bitfabric's root.
    /// </summary>
    public const string FeatureAudit = "/feature-audit";

    /// <summary>
    /// bit Fabric side by side with hosted AI builders, an AI agent on an empty project and starter kits, then a page for each
    /// (bitfabric-internal/specs/home-page.md, "The comparison pages", 2026-11-19). Each page is a literal route of
    /// <c>ComparePage</c>, so each is in the sitemap and an unknown subject answers 404.
    /// </summary>
    public const string Compare = "/compare";

    public const string CompareLovable = "/compare/lovable";

    public const string CompareBolt = "/compare/bolt";

    public const string CompareBase44 = "/compare/base44";

    public const string CompareReplit = "/compare/replit";

    public const string CompareV0 = "/compare/v0";

    public const string CompareEmptyProject = "/compare/empty-project";

    public const string CompareStarterKits = "/compare/starter-kits";

    /// <summary>
    /// The AI agents a project is ready for, then a page for each and for the models they can run
    /// (bitfabric-internal/specs/home-page.md, "The AI agent pages", 2026-11-21). Each page is a literal route of
    /// <c>ForPage</c>, so each is in the sitemap and an unknown agent answers 404.
    /// </summary>
    public const string For = "/for";

    public const string ForGitHubCopilot = "/for/github-copilot";

    public const string ForClaudeCode = "/for/claude-code";

    public const string ForCodex = "/for/codex";

    public const string ForCursor = "/for/cursor";

    public const string ForAntigravity = "/for/antigravity";

    public const string ForGeminiCli = "/for/gemini-cli";

    public const string ForJunie = "/for/junie";

    public const string ForWindsurf = "/for/windsurf";

    public const string ForLocalModels = "/for/local-models";

    public const string ForChineseModels = "/for/chinese-models";

    /// <summary>
    /// bit Fabric's release notes (bitfabric-internal/specs/home-page.md, "The release notes", 2026-12-01): every version,
    /// newest first, each with a page of its own at <see cref="Release(string)"/>, which the sitemap lists one by one.
    /// </summary>
    public const string Releases = "/releases";

    /// <summary>One version's release notes, such as <c>/releases/11.0.0</c> or <c>/releases/11.0.0-pre-26</c>.</summary>
    public static string Release(string version) => $"{Releases}/{version}";

    public const string NewProject = "/new";

    public const string SetupProject = "/setup";

    [NoIndex]
    public const string NotFound = "/not-found";

    /// <summary>
    /// /llms-full.txt as a page (bitfabric-internal/specs/home-page.md, "The AI evaluation", 2026-11-29): every page as the
    /// visitor's AI reads it, laid out for the visitor, and for an AI that reads web pages but not a text file. Out of
    /// search, since each page it holds is indexed at its own address.
    /// </summary>
    [NoIndex]
    public const string LlmsFull = "/llms-full";

    public const string Terms = "/terms";

    public const string PrivacyPolicy = "/privacy-policy";

    /// <summary>
    /// Who and what is behind bit Fabric (bitfabric-internal/specs/home-page.md, 2026-11-19). The app's own About page,
    /// which tells of the app, links here.
    /// </summary>
    public const string About = "/about";

    /// <summary>
    /// The open-source software the apps are made with, and its licenses, which the About page links. Only the app sends people
    /// there, and it names the technology underneath, which the site's own pages don't
    /// (bitfabric-internal/specs/product.md, Q09).
    /// </summary>
    [NoIndex]
    public const string OpenSourceLicenses = "/about/licenses";

    /// <summary>The app's account settings, on the app's own address (See <see cref="LandingAddresses.InApp"/>).</summary>
    public const string Settings = "/settings";

    /// <summary>The sections of the app's settings, named as the app's own addresses name them.</summary>
    public static class SettingsSections
    {
        public const string Profile = "profile";
        public const string Account = "account";
        public const string Sessions = "sessions";
        public const string Privacy = "privacy";
    }

    /// <summary>The app's sign-in page.</summary>
    public const string SignIn = "/sign-in";

    /// <summary>The app's list of the visitor's projects, where a signed-in visitor starts.</summary>
    public const string Projects = "/projects";

    /// <summary>The urls whose constant carries <see cref="NoIndexAttribute"/>.</summary>
    public static IReadOnlySet<string> NoIndexUrls { get; } = typeof(LandingRoutes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.FieldType == typeof(string) && field.IsDefined(typeof(NoIndexAttribute)))
        .Select(field => (string)field.GetValue(null)!)
        .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The urls <c>sitemap.xml</c> leaves out: those whose constant carries <see cref="NotInSitemapAttribute"/> or <see cref="NoIndexAttribute"/>.</summary>
    public static IReadOnlySet<string> NotInSitemapUrls { get; } = typeof(LandingRoutes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.FieldType == typeof(string) && (field.IsDefined(typeof(NotInSitemapAttribute)) || field.IsDefined(typeof(NoIndexAttribute))))
        .Select(field => (string)field.GetValue(null)!)
        .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Whether search engines should leave the page at <paramref name="url"/> out. The culture segment, the query and a
    /// trailing slash are ignored. Case-insensitive, like the router.
    /// </summary>
    public static bool IsNoIndex(Uri url)
    {
        var path = LandingCultures.Split(url.AbsolutePath).Path;

        return NoIndexUrls.Contains(path.Length > 1 ? path.TrimEnd('/') : path);
    }
}
