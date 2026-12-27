namespace Boilerplate.Workbench.Infrastructure.Models;

/// <summary>
/// A sample account a view can be signed in as, with one of the app's roles, or a user group of the store's own with
/// <paramref name="Features"/>.
/// </summary>
public sealed record WorkbenchDemoUser(string NameKey, string Email, string Role, string[]? Features = null)
{
    /// <summary>The resource key of the role's display name.</summary>
    public string RoleKey => Role switch
    {
        AppRoles.GlobalAdmin => nameof(WorkbenchStrings.RoleGlobalAdmin),
        AppRoles.Members => nameof(WorkbenchStrings.RoleMember),
        WorkbenchDemoUsers.SupportRole => nameof(WorkbenchStrings.RoleSupport),
        _ => nameof(WorkbenchStrings.RoleTenantAdmin)
    };
}
