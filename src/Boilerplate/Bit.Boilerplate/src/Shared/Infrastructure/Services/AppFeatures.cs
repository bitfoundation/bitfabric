//+:cnd:noEmit
using System.Reflection;

namespace Boilerplate.Shared.Infrastructure.Services;

/// <summary>
/// Values for the <see cref="AppClaimTypes.FEATURES"/>
/// These features will be implemented as a policy. If the user has the specified value in the <see cref="AppClaimTypes.FEATURES"/> claim,
/// the policy will be fulfilled, granting the user access to the resource <see cref="ISharedServiceCollectionExtensions.ConfigureAuthorizationCore"/>
/// The <see cref="DisplayAttribute"/> of each feature names and describes it on the User groups and Users pages.
/// </summary>
public class AppFeatures
{
    // A feature is named Resource_Action_Scope. The resource is what the action is done on, such as Todo in Todo_Manage_Self.
    // What every signed-in user may do gets no feature, so there is no Todo_View_Self.
    // _Self limits the action to the user's own items: Todo_Manage_Self adds, edits and deletes the user's own to-do items.
    //#if (multitenant == true)
    // No scope reaches every item of the tenant the user is signed into: Todo_Manage, given to a user or a group, would manage that tenant's to-do items.
    // _Global is for a page that shows every tenant's items together: Tenant_Manage_Global's Manage all businesses page and Users_Manage_Global's Users page. Everywhere
    // else even a global admin switches into a tenant to see its items, so a resource gets a _Global feature only once it has such a page.
    // System features act on the whole deployment, which no tenant owns, so they take no scope and tenant admins don't get them.
    //#else
    // No scope reaches every item: Todo_Manage, given to a user or a group, would manage every to-do item.
    //#endif

    public class Management
    {
        /// <summary>
        /// The value can be anything (1.0, 1.0.0, m-1.0, m-ai etc), but it has to be unique.
        /// The reason behind small feature values is that they're stored in jwt token, so in order to keep jwt token payload small, such a short-unique values has been assigned.
        /// </summary>
        [Display(Name = nameof(AppStrings.FeatureSystemPromptsWrite), Description = nameof(AppStrings.FeatureSystemPromptsWriteDescription))]
        public const string SystemPrompts_Write = "1.0";

        [Display(Name = nameof(AppStrings.FeatureRolesManage), Description = nameof(AppStrings.FeatureRolesManageDescription))]
        public const string Roles_Manage = "1.1";

        [Display(Name = nameof(AppStrings.FeatureUsersManage), Description = nameof(AppStrings.FeatureUsersManageDescription))]
        public const string Users_Manage = "1.2";

        //#if (multitenant == true)
        [Display(Name = nameof(AppStrings.FeatureTenantManage), Description = nameof(AppStrings.FeatureTenantManageDescription))]
        public const string Tenant_Manage = "1.3";

        [Display(Name = nameof(AppStrings.FeatureTenantManageGlobal), Description = nameof(AppStrings.FeatureTenantManageGlobalDescription))]
        public const string Tenant_Manage_Global = "1.4";
        //#endif

        //#if (notification == true || signalR == true)
        [Display(Name = nameof(AppStrings.FeatureNotificationsSend), Description = nameof(AppStrings.FeatureNotificationsSendDescription))]
        public const string Notifications_Send = "1.5";
        //#endif

        [Display(Name = nameof(AppStrings.FeatureUsersView), Description = nameof(AppStrings.FeatureUsersViewDescription))]
        public const string Users_View = "1.7";

        //#if (multitenant == true)
        [Display(Name = nameof(AppStrings.FeatureTenantInvite), Description = nameof(AppStrings.FeatureTenantInviteDescription))]
        public const string Tenant_Invite = "1.8";

        [Display(Name = nameof(AppStrings.FeatureUsersManageGlobal), Description = nameof(AppStrings.FeatureUsersManageGlobalDescription))]
        public const string Users_Manage_Global = "1.9";
        //#endif

        [Display(Name = nameof(AppStrings.FeatureAppSettingsManage), Description = nameof(AppStrings.FeatureAppSettingsManageDescription))]
        public const string AppSettings_Manage = "1.10";

        [Display(Name = nameof(AppStrings.FeatureAuditView), Description = nameof(AppStrings.FeatureAuditViewDescription))]
        public const string Audit_View = "1.11";

        //#if (signalR == true)
        [Display(Name = nameof(AppStrings.FeatureSupportRequestsManage), Description = nameof(AppStrings.FeatureSupportRequestsManageDescription))]
        public const string SupportRequests_Manage = "1.12";
        //#endif
    }

    public class System
    {
        [Display(Name = nameof(AppStrings.FeatureJobsManage), Description = nameof(AppStrings.FeatureJobsManageDescription))]
        public const string Jobs_Manage = "2.1";

        /// <summary>
        /// Not 2.0: that value used to mean Logs_View.
        /// </summary>
        [Display(Name = nameof(AppStrings.FeatureDevToolsUse), Description = nameof(AppStrings.FeatureDevToolsUseDescription))]
        public const string DevTools_Use = "2.2";

        /// <summary>
        /// A System feature rather than a Management one - an OAuth client is registered against the deployment, not a tenant - which is what makes
        /// it global-admin only, see <see cref="GetTenantAdminFeatures"/>.
        /// </summary>
        [Display(Name = nameof(AppStrings.FeatureOAuthClientsManage), Description = nameof(AppStrings.FeatureOAuthClientsManageDescription))]
        public const string OAuthClients_Manage = "2.3";

        [Display(Name = nameof(AppStrings.FeatureOperationsView), Description = nameof(AppStrings.FeatureOperationsViewDescription))]
        public const string Operations_View = "2.4";

        /// <summary>
        /// An export holds all the app keeps of the user, whichever tenant it is from, so no tenant's admin has it.
        /// </summary>
        [Display(Name = nameof(AppStrings.FeaturePersonalDataExport), Description = nameof(AppStrings.FeaturePersonalDataExportDescription))]
        public const string PersonalData_Export = "1.6";
    }
    //#if (module == "Admin" || module == "Sales")

    public class AdminPanel
    {
        //#if (module == "Admin")
        [Display(Name = nameof(AppStrings.FeatureDashboardView), Description = nameof(AppStrings.FeatureDashboardViewDescription))]
        public const string Dashboard_View = "3.0";

        //#endif
        [Display(Name = nameof(AppStrings.FeatureProductCatalogManage), Description = nameof(AppStrings.FeatureProductCatalogManageDescription))]
        public const string ProductCatalog_Manage = "3.1";
        //#if (module == "Admin")

        [Display(Name = nameof(AppStrings.FeatureDashboardCustomize), Description = nameof(AppStrings.FeatureDashboardCustomizeDescription))]
        public const string Dashboard_Customize = "3.2";

        [Display(Name = nameof(AppStrings.FeatureProductCatalogView), Description = nameof(AppStrings.FeatureProductCatalogViewDescription))]
        public const string ProductCatalog_View = "3.3";
        //#endif
    }
    //#endif

    public class Todo
    {
        [Display(Name = nameof(AppStrings.FeatureTodoManageSelf), Description = nameof(AppStrings.FeatureTodoManageSelfDescription))]
        public const string Todo_Manage_Self = "4.0";
    }

    /// <summary>
    /// What opens the User groups page and lists its groups: notifying them, which <see cref="Management.Roles_Manage"/> includes.
    /// </summary>
    //#if (notification == true || signalR == true)
    public const string UserGroupsPage = Management.Notifications_Send;
    //#endif
    //#if (notification != true && signalR != true)
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string UserGroupsPage = Management.Roles_Manage;
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    /// <summary>
    /// A feature that does everything another one does: whoever holds the key passes the policy of each value too
    /// (See <see cref="ClaimsPrincipalExtensions"/>'s HasFeature), so neither has to be granted alongside the other.
    /// </summary>
    private static readonly Dictionary<string, string[]> includedFeatures = new()
    {
        //#if (notification == true || signalR == true)
        [Management.Roles_Manage] = [Management.Notifications_Send],
        //#endif
        [Management.Users_Manage] = [Management.Users_View],
        //#if (multitenant == true)
        [Management.Tenant_Manage] = [Management.Tenant_Invite],
        [Management.Users_Manage_Global] = [Management.Users_Manage, Management.Users_View],
        //#endif
        //#if (module == "Admin")
        [AdminPanel.ProductCatalog_Manage] = [AdminPanel.ProductCatalog_View],
        //#endif
    };

    /// <summary>The <see cref="AppStrings"/> key of each group's name.</summary>
    public static string GetGroupNameKey(Type group)
    {
        return group.Name switch
        {
            nameof(Management) => nameof(AppStrings.FeatureGroupManagement),
            nameof(System) => nameof(AppStrings.FeatureGroupSystem),
            //#if (module == "Admin" || module == "Sales")
            nameof(AdminPanel) => nameof(AppStrings.FeatureGroupAdminPanel),
            //#endif
            nameof(Todo) => nameof(AppStrings.FeatureGroupTodo),
            _ => group.Name
        };
    }

    /// <summary>The <see cref="AppStrings"/> key of a feature's name, or null for a value the app no longer has.</summary>
    public static string? GetNameKey(string feature)
    {
        var (name, _, group) = GetGlobalAdminFeatures().FirstOrDefault(f => f.Value == feature);

        return group?.GetField(name)?.GetCustomAttribute<DisplayAttribute>()?.Name;
    }

    /// <summary>The features that include <paramref name="feature"/>.</summary>
    public static IEnumerable<string> GetIncludingFeatures(string feature)
    {
        return includedFeatures.Where(f => f.Value.Contains(feature)).Select(f => f.Key);
    }

    private static (string Name, string Value, Type Group)[]? globalAdminFeatures;
    public static (string Name, string Value, Type Group)[] GetGlobalAdminFeatures()
    {
        return globalAdminFeatures ??= [.. typeof(AppFeatures)
            .GetNestedTypes()
            .SelectMany(t => t.GetFields())
            .Select(t => (t.Name, t.GetRawConstantValue()!.ToString()!, t.DeclaringType!))];
    }

    private static (string Name, string Value, Type Group)[]? membersFeatures;
    //#if (multitenant == true)
    /// <summary>
    /// A tenant gets these as rows of its members group when it is created. So the migration of a new one also inserts its
    /// row for the members group of every tenant that already exists; the seed reaches only the tenants the app came with.
    /// </summary>
    //#endif
    public static (string Name, string Value, Type Group)[] GetMembersFeatures()
    {
        return membersFeatures ??= [.. GetGlobalAdminFeatures().Where(f => f.Group != typeof(System) && f.Group != typeof(Management))];
    }

    //#if (multitenant == true)
    private static (string Name, string Value, Type Group)[]? tenantAdminFeatures;
    /// <summary>
    /// Tenant admins have access to every feature but the _Global ones, such as <see cref="Management.Tenant_Manage_Global"/>, and the
    /// <see cref="System"/> ones, because those aren't scoped to a tenant and are for global admins only.
    /// </summary>
    public static (string Name, string Value, Type Group)[] GetTenantAdminFeatures()
    {
        return tenantAdminFeatures ??= [.. GetGlobalAdminFeatures().Where(f => f.Name.EndsWith("_Global") is false && f.Group != typeof(System))];
    }
    //#endif

    /// <summary>
    /// The features a role implies without a claim of its own. Every token reader applies this - the api's protector,
    /// the web host's bearer handler, the client's token reader, the OAuth token service - so it is defined once.
    /// </summary>
    public static (string Name, string Value, Type Group)[] GetRoleImpliedFeatures(Func<string, bool> containsRole)
    {
        if (containsRole(AppRoles.GlobalAdmin))
            return GetGlobalAdminFeatures();

        //#if (multitenant == true)
        if (containsRole(AppRoles.TenantAdmin))
            return GetTenantAdminFeatures();
        //#endif

        return [];
    }
}
