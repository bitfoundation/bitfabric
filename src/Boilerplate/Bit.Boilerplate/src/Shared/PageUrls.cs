//+:cnd:noEmit
using System.ComponentModel;

namespace Boilerplate.Shared;

// The [Description] attribute defines a short, human/AI friendly summary for a page.
// Only pages that carry a [Description] are exposed by PageUrls.GetPages() (see PageUrls.Pages.cs).
// GET /llms.txt publishes the descriptions of the pages sitemap.xml lists, PUBLICLY and WITHOUT authentication
// (Server.Web/Infrastructure/Extensions/WebApplicationExtensions.cs), and, when signalR is enabled, all of them are
// passed to the chatbot's GetAppPages tool.
// Do not describe a page here unless the description is safe for an anonymous reader.
// [NoIndex] keeps a page out of search engines (See NoIndexAttribute and PageUrls.IsNoIndex), and [NotInSitemap] keeps
// an indexable page out of sitemap.xml and llms.txt (See NotInSitemapAttribute).
public static partial class PageUrls
{
    [Description("Home page.")]
    public const string Home = "/";

    [NoIndex]
    public const string NotFound = "/not-found";

    [Description("Legal terms, conditions and end-user license agreement.")]
    public const string Terms = "/terms";

    [Description("Privacy policy.")]
    public const string PrivacyPolicy = "/privacy-policy";

    [Description("User settings hub (profile, account, two-factor authentication and sessions). Requires sign-in.")]
    public const string Settings = "/settings";

    [Description("Information about the application.")]
    public const string About = "/about";

    //#if (module == "Admin")

    [Description("View, create, edit and delete product categories. Requires sign-in.")]
    public const string Categories = "/categories";

    [Description("Analytics overview of key data such as categories and products. Requires sign-in.")]
    public const string Dashboard = "/dashboard";

    [Description("View, create, edit and delete products. Requires sign-in.")]
    public const string Products = "/products";

    [Description("Create a new product or edit an existing one. Requires sign-in.")]
    public const string AddOrEditProduct = "/add-edit-product";

    //#endif
    //#if (offlineDb == true)
    [Description("A simple personal offline to-do list. Requires sign-in.")]
    public const string OfflineTodo = "/offline-todo";
    //#elseif (sample == true)
    [Description("A simple personal to-do list. Requires sign-in.")]
    public const string Todo = "/todo";
    //#endif
    //#if (module == "Sales")
    public const string Product = "/product";

    // The store's pages still to come: each opens ComingSoonPage, which says so, and stays out of search engines until it does more.
    [NoIndex]
    public const string Orders = "/orders";

    [NoIndex]
    public const string Customers = "/customers";

    [NoIndex]
    public const string Payments = "/payments";

    [NoIndex]
    public const string Discounts = "/discounts";

    [NoIndex]
    public const string Reports = "/reports";
    //#endif

    //#if (signalR == true)
    [Description("Manage the AI assistant's system prompts. Requires sign-in.")]
    public const string SystemPrompts = "/system-prompts";

    [Description("Answer the people who asked for a person in the AI chat. Requires sign-in.")]
    public const string SupportRequests = "/support-requests";
    //#endif

    //#if (multitenant == true)
    [Description("Manage the businesses you belong to. Requires sign-in.")]
    public const string ManageMyTenants = "/manage-my-tenants";

    [Description("Administer every business of the app. Requires sign-in.")]
    public const string ManageAllTenants = "/manage-all-tenants";
    //#endif

    [Description("Manage user groups and roles. Requires sign-in.")]
    public const string Roles = "/user-groups";

    [Description("Manage users. Requires sign-in.")]
    public const string Users = "/users";

    [Description("Review and revoke the external applications authorized over OAuth. Requires sign-in.")]
    public const string OAuthClients = "/oauth-clients";

    [Description("Change the app's business settings, such as password rules and code lifetimes, without a deployment. Requires sign-in.")]
    public const string AppSettings = "/app-settings";

    [Description("See who changed what, and when: every change, sign-in and security event. Requires sign-in.")]
    public const string ActivityLog = "/activity-log";

    [Description("See and manage the app's background jobs: what waits, runs, succeeded and failed, and the recurring ones. Requires sign-in.")]
    public const string BackgroundJobs = "/background-jobs";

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
