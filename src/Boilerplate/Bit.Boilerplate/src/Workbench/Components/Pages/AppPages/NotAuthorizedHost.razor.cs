//+:cnd:noEmit
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Workbench.Components.Pages.AppPages;

public partial class NotAuthorizedHost
{
    public const string PageKey = "not-authorized";
    public const string CaseSwitch = "case";

    //#if (multitenant == true)
    public const string NoTenantCase = "no-tenant";
    /// <summary>No tenant selected and none to pick: the stand-in of UserController.GetTenants answers none in it.</summary>
    public const string NoTenantsCase = "no-tenants";
    //#endif
    public const string PrivilegeCase = "privilege";
    public const string ForbiddenCase = "forbidden";
    public const string SignedOutCase = "signed-out";

    private string pageCase = default!;
    private Type? pageType;
    private Task<AuthenticationState> authenticationState = default!;

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        pageCase = WorkbenchPageCatalog.Find(PageKey)!.Switches.Single(s => s.Key == CaseSwitch).Resolve(Scenario).Value;

        // A page that asks for what the view's user lacks in this case; the forbidden case is a page none of whose policies fail.
        (pageType, var lacking) = pageCase switch
        {
            //#if (multitenant == true)
            NoTenantCase or NoTenantsCase => (typeof(NeedsATenant), AppClaimTypes.TENANT_ID),
            //#endif
            PrivilegeCase => (typeof(NeedsAPrivilegedSession), AppClaimTypes.PRIVILEGED_SESSION),
            _ => (null, null)
        };

        // Signed out in its own case only, and signed in as the view's user in the others.
        var user = pageCase is SignedOutCase
            ? new ClaimsPrincipal(new ClaimsIdentity())
            : new ClaimsPrincipal(new ClaimsIdentity(WorkbenchClaims.Of(Scenario with { Auth = WorkbenchAuthState.SignedIn }).Where(claim => claim.Type != lacking), authenticationType: "Workbench"));

        authenticationState = Task.FromResult(new AuthenticationState(user));
    }

    //#if (multitenant == true)
    [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
    private sealed class NeedsATenant { }
    //#endif

    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    private sealed class NeedsAPrivilegedSession { }
}
