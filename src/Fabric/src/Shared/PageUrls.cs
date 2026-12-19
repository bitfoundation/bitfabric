// [mirror] the site's addresses - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Infrastructure/LandingRoutes.cs
using System.ComponentModel;

namespace Bit.Fabric.Shared;

// The [Description] attribute defines a short, human/AI friendly summary for a page.
// Only pages that carry a [Description] are exposed by PageUrls.GetPages() (see PageUrls.Pages.cs), which the chatbot's
// GetAppPages tool reads, and only the app's own pages have one: the landing page's are on another host, which the
// chatbot can't navigate to.
// Do not describe a page here unless the description is safe for an anonymous reader.
// [NoIndex] keeps a page out of search engines (See NoIndexAttribute and PageUrls.IsNoIndex), and [NotInSitemap] keeps an
// indexable page out of sitemap.xml (See NotInSitemapAttribute).
public static partial class PageUrls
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

    [Description("User settings hub (profile, account, two-factor authentication and sessions). Requires sign-in.")]
    public const string Settings = "/settings";

    /// <summary>
    /// What the app tells of itself, its version above all (See AboutThisApp); the landing page's /about tells who makes bit
    /// Fabric.
    /// </summary>
    [Description("The app's version and where it runs, with links to the open-source software it is made with and to who makes bit Fabric.")]
    public const string About = "/about";

    /// <summary>
    /// The open-source software the apps are made with, and its licenses, which the About page links. Only the app sends people
    /// there, and it names the technology underneath, which the site's own pages don't
    /// (bitfabric-internal/specs/product.md, Q09).
    /// </summary>
    [NoIndex]
    public const string OpenSourceLicenses = "/about/licenses";


    [Description("Manage the AI assistant's system prompts. Requires sign-in.")]
    public const string SystemPrompts = "/system-prompts";

    [Description("Manage the tenants you own. Requires sign-in.")]
    public const string ManageMyTenants = "/manage-my-tenants";

    [Description("Administer all tenants. Requires sign-in.")]
    public const string ManageAllTenants = "/manage-all-tenants";

    [Description("Manage user groups and roles. Requires sign-in.")]
    public const string Roles = "/user-groups";

    [Description("Manage users. Requires sign-in.")]
    public const string Users = "/users";

    [Description("Review and revoke the external applications authorized over OAuth. Requires sign-in.")]
    public const string OAuthClients = "/oauth-clients";

    [Description("Change the app's business settings, such as password rules and code lifetimes, without a deployment. Requires sign-in.")]
    public const string AppSettings = "/app-settings";

    [Description("See who in your team changed what, and when: every change, sign-in and security event. Requires sign-in.")]
    public const string ActivityLog = "/activity-log";

    [Description("See and manage the app's background jobs: what waits, runs, succeeded and failed, and the recurring ones. Requires sign-in.")]
    public const string BackgroundJobs = "/background-jobs";

    [Description("Projects, Trials and Licenses over time, every team's together, as totals only. Requires sign-in.")]
    public const string Growth = "/growth";

    /// <summary>
    /// Signed out, it only says what signing in gives (bitfabric-internal/specs/monitoring.md), so it isn't in the sitemap
    /// (bitfabric-internal/specs/home-page.md, 2026-11-19).
    /// </summary>
    [Description("The customer's own apps that bit Fabric watches: how each one is doing, and adding another by its address. Requires sign-in.")]
    [NotInSitemap]
    public const string Projects = "/projects";

    /// <summary>
    /// One environment of a project, such as its Test deployment: <c>/projects/{projectId}/{monitoringId}</c>, where alerts,
    /// emails and the project switcher lead. <c>/projects/{projectId}</c> alone opens its Production environment, or its first.
    /// </summary>
    public static string ProjectEnvironment(Guid projectId, Guid monitoringId) => $"{Projects}/{projectId}/{monitoringId}";

    [Description("Add an app to watch: its address, then an approval in the app's own sign-in page. Requires sign-in.")]
    public const string AddProject = "/projects/add";

    /// <summary>Every license of each team the signed-in account is in (bitfabric-internal/specs/product.md, Seeing licenses).</summary>
    [Description("The licenses your teams hold for their projects: until when each lasts, and the prompt that puts one into its project. Requires sign-in.")]
    [NotInSitemap]
    public const string Licenses = "/licenses";

    /// <summary>
    /// The add page with an approval's answer, which web-interop-app.html opens when no add page waits for it, such as
    /// when the browser blocked the popup (See MonitoringClientController.Callback); no [Description] because only that
    /// redirect reaches it.
    /// </summary>
    public const string AddProjectCallback = "/projects/add/callback";

    /// <summary>
    /// A free license for the project the link bit CLI prints names: <c>?project=&amp;id=&amp;commit=&amp;code=</c>. No
    /// [Description] because only that link reaches it.
    /// </summary>
    [NoIndex]
    public const string License = "/license";

    /// <summary>
    /// Where <c>/oauth/authorize</c> sends the browser; no [Description] because only that redirect reaches it. An app
    /// link on both platforms: whoever installed the app is usually signed in there, and even a cold hybrid start beats
    /// booting Blazor WebAssembly in an Android browser (ConsentPage.LeaveFor gets back out). Deliberately not under
    /// /oauth/, which belongs to the server, so the service worker, the AASA and the Android filter need no carve-out.
    /// </summary>
    [NoIndex]
    public const string OAuthConsent = "/oauth-consent";

    /// <summary>
    /// The device's telemetry and what the server sees of the request, for troubleshooting. No [Description]: it is
    /// not part of the app's navigation.
    /// </summary>
    [NoIndex]
    public const string Diagnostic = "/diagnostic";

    public const string WebInteropApp = "/web-interop-app.html";
}
