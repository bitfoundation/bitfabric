//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.AppPages.Management.Data;

/// <summary>The row and the tab a view of the Users or the User groups page opens, through the address both pages read them from.</summary>
public static class ManagementSwitches
{
    public static WorkbenchPageSwitch[] Users =>
    [
        new("person", nameof(WorkbenchStrings.ManagementSwitchOpen),
        [
            new("none", nameof(WorkbenchStrings.ManagementOpenNothing)),
            Person("admin", nameof(WorkbenchStrings.RoleGlobalAdmin), 0),
            Person("member", nameof(WorkbenchStrings.RoleMember), 2),
            Person("disabled", nameof(WorkbenchStrings.ManagementPersonDisabled), 5),
            Person("phone", nameof(WorkbenchStrings.ManagementPersonPhone), 6),
            //#if (multitenant == true)
            Person("disabled-in-tenant", nameof(WorkbenchStrings.ManagementPersonDisabledInTenant), 4),
            Person("other-tenant", nameof(WorkbenchStrings.ManagementPersonOtherTenant), ManagementSamples.OtherTenantsUser)
            //#endif
        ]),
        Tabs(Tab("profile", nameof(WorkbenchStrings.SettingsSectionProfile)), Tab("sessions", nameof(WorkbenchStrings.SettingsSectionSessions)), features, quota),
        WorkbenchSampleRows.PageSwitch
    ];

    public static WorkbenchPageSwitch[] Roles =>
    [
        new("group", nameof(WorkbenchStrings.ManagementSwitchOpen),
        [
            new("none", nameof(WorkbenchStrings.ManagementOpenNothing)),
            Group("admins", nameof(WorkbenchStrings.RoleGlobalAdmin), 1),
            //#if (multitenant == true)
            Group("tenant-admins", nameof(WorkbenchStrings.RoleTenantAdmin), 2),
            //#endif
            Group("members", nameof(WorkbenchStrings.ManagementTabMembers), 3),
            Group("support", nameof(WorkbenchStrings.RoleSupport), 6),
            Group("operations", nameof(WorkbenchStrings.ManagementGroupOperations), 7)
        ]),
        Tabs(Tab("members", nameof(WorkbenchStrings.ManagementTabMembers)), features, quota
            //#if (notification == true || signalR == true)
            , Tab("notify", nameof(WorkbenchStrings.ManagementTabNotify))
            //#endif
            ),
        WorkbenchSampleRows.PageSwitch
    ];

    private static readonly WorkbenchPageSwitchOption features = Tab("features", nameof(WorkbenchStrings.ManagementTabFeatures));

    private static readonly WorkbenchPageSwitchOption quota = Tab("quota", nameof(WorkbenchStrings.ManagementTabQuota));

    private static WorkbenchPageSwitch Tabs(params WorkbenchPageSwitchOption[] tabs) => new("tab", nameof(WorkbenchStrings.ManagementSwitchTab), tabs);

    private static WorkbenchPageSwitchOption Person(string value, string textKey, int user) => Open(value, textKey, "id", WorkbenchClaims.UserIdOf(user).ToString());

    private static WorkbenchPageSwitchOption Group(string value, string textKey, int role) => Open(value, textKey, "id", ManagementSamples.RoleId(role).ToString());

    private static WorkbenchPageSwitchOption Tab(string key, string textKey) => Open(key, textKey, "tab", key);

    private static WorkbenchPageSwitchOption Open(string value, string textKey, string queryKey, string query) => new(value, textKey) { Query = new Dictionary<string, string?> { [queryKey] = query } };
}
