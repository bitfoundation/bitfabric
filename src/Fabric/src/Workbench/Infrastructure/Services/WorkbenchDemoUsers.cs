namespace Bit.Fabric.Workbench.Infrastructure.Services;

/// <summary>
/// The sample accounts a view can be signed in as (a global admin, a tenant admin, a demo user and someone of a user group that only looks) and the sample tenants.
/// </summary>
public static class WorkbenchDemoUsers
{
    /// <summary>A user group the tenant made itself: its people see the users and the user groups, and change none.</summary>
    public const string SupportRole = "support";

    public static IReadOnlyList<WorkbenchDemoUser> All { get; } =
    [
        new(nameof(WorkbenchStrings.DemoUserYas), "yas@bitfabric.co", AppRoles.GlobalAdmin),
        new(nameof(WorkbenchStrings.DemoUserSaleh), "saleh@bitfabric.co", StoreManagerRole),
        new(nameof(WorkbenchStrings.DemoUserZahra), "zahra@bitfabric.co", AppRoles.Members),
        new(nameof(WorkbenchStrings.DemoUserMina), "mina@bitfabric.co", SupportRole,
            [AppFeatures.Management.Users_View, AppFeatures.UserGroupsPage, AppFeatures.AdminPanel.Dashboard_View]),
    ];

    public static IReadOnlyList<string> TenantKeys { get; } =
    [
        nameof(WorkbenchStrings.DemoTenantStore),
        nameof(WorkbenchStrings.DemoTenantHeadOffice),
    ];

    /// <summary>The user at this index, clamped to the list.</summary>
    public static WorkbenchDemoUser Find(int index) => All[Math.Clamp(index, 0, All.Count - 1)];

    // The store manager is a tenant admin, or a second global admin when the app has no multitenancy.
    private const string StoreManagerRole = AppRoles.TenantAdmin;
}
