namespace Boilerplate.Client.Core.Components;

/// <summary>
/// AuthorizeRouteView, except that a page asks for <see cref="AuthPolicies.ELEVATED_ACCESS"/> only as it opens. The page the
/// user works in stays when the elevation ends, and what it reads or changes next asks for it again (See <see cref="AuthManager.TryEnterElevatedAccessMode"/>).
/// </summary>
public partial class AppAuthorizeRouteView
{
    [AutoInject] private NavigationManager navigationManager = default!;
    [AutoInject] private IAuthorizationService authorizationService = default!;
    [AutoInject] private IAuthorizationPolicyProvider policyProvider = default!;

    [CascadingParameter] private Task<AuthenticationState> AuthenticationStateTask { get; set; } = default!;

    [Parameter, EditorRequired] public RouteData RouteData { get; set; } = default!;

    private Type? openPage;
    private bool? isAuthorized;

    protected override async Task OnParametersSetAsync()
    {
        var page = RouteData.PageType;

        isAuthorized = null;

        var user = (await AuthenticationStateTask).User;

        // The page of a link for another account waits for the switch to it (See AppClientCoordinator.SwitchToAccountInUrl).
        if (user.IsAuthenticated() && AccountSwitchService.GetAccountInUrl(navigationManager.Uri) is Guid userId && userId != user.GetUserId())
            return;

        var requirements = page.GetCustomAttributes(inherit: true)
            .OfType<IAuthorizeData>()
            .Where(data => page != openPage || data.Policy is not AuthPolicies.ELEVATED_ACCESS);

        var policy = await AuthorizationPolicy.CombineAsync(policyProvider, requirements);

        isAuthorized = policy is null || (await authorizationService.AuthorizeAsync(user, resource: null, policy)).Succeeded;

        openPage = isAuthorized is true ? page : null;
    }
}
