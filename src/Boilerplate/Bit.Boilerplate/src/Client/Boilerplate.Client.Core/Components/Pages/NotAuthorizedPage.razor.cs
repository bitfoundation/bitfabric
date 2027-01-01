//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Pages;

public partial class NotAuthorizedPage
{
    /// <summary>What a page asks for that the user can give it right here, in the order they are asked for it.</summary>
    private enum Need
    {
        /// <summary>A feature the user has nowhere to get from: there is nothing to give here.</summary>
        Access,
        //#if (multitenant == true)
        Tenant,
        /// <summary>A feature the current tenant doesn't give them, though another of theirs may.</summary>
        OtherTenant,
        //#endif
        PrivilegedSession,
        ElevatedAccess
    }

    private Need need;
    private int needsLeft;
    //#if (multitenant == true)
    private bool loadFailed;
    private bool isGlobalAdmin;
    private Guid? currentTenantId;
    private List<TenantDto> tenants = [];
    //#endif
    private bool isUpdatingAuthState = true;
    private Task<AuthenticationState>? checkedAuthState;


    [SupplyParameterFromQuery(Name = "return-url"), Parameter]
    public string? ReturnUrl { get; set; }

    [SupplyParameterFromQuery(Name = "try_refreshing_token"), Parameter]
    public bool? TryRefreshingToken { get; set; }

    [Parameter] public Type? PageType { get; set; }

    private string GetSafeReturnUrl() => Uri.IsAppRelativeUrl(ReturnUrl, requireLeadingSlash: false) ? ReturnUrl : PageUrls.Home;

    [AutoInject] private SignInModalService signInModalService = default!;
    //#if (multitenant == true)
    [AutoInject] private IUserController userController = default!;
    //#endif


    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        try
        {
            var refreshToken = await StorageService.GetItem("refresh_token");

            // Let's update the access token by refreshing it when a refresh token is available.
            // Following this procedure, the newly acquired access token may now include the necessary roles or claims.
            // TryRefreshingToken is checked FIRST: arriving here having already been refreshed once for this
            // destination means the refresh cannot help, so a second round trip is pure cost. Neither can it elevate the session.
            if (TryRefreshingToken is not false && string.IsNullOrWhiteSpace(refreshToken) is false && await LacksOnlyElevation() is false)
            {
                var accessToken = await AuthManager.RefreshToken(requestedBy: nameof(NotAuthorizedPage));
                if (string.IsNullOrWhiteSpace(accessToken) is false && ReturnUrl is not null)
                {
                    var returnUrl = GetSafeReturnUrl();
                    var @char = returnUrl.Contains('?') ? '&' : '?'; // The RedirectUrl may already include a query string.
                    NavigationManager.NavigateTo($"{returnUrl}{@char}try_refreshing_token=false", replace: true);
                }
            }

            await FindNeed();
        }
        finally
        {
            isUpdatingAuthState = false;
            StateHasChanged();
        }
    }

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        // A step the user just took changed the session: what is left is asked for next.
        if (isUpdatingAuthState is false && checkedAuthState != AuthenticationStateTask)
        {
            await FindNeed();
        }
    }

    private async Task<bool> LacksOnlyElevation() => await GetFailedPolicies((await AuthenticationStateTask).User) is [AuthPolicies.ELEVATED_ACCESS];

    private async Task FindNeed()
    {
        checkedAuthState = AuthenticationStateTask;

        var user = (await AuthenticationStateTask).User;

        var failedPolicies = await GetFailedPolicies(user);

        var lacksPrivilege = failedPolicies.Remove(AuthPolicies.PRIVILEGED_ACCESS);
        var lacksElevation = failedPolicies.Remove(AuthPolicies.ELEVATED_ACCESS);
        var sessionNeeds = (lacksPrivilege ? 1 : 0) + (lacksElevation ? 1 : 0);

        //#if (multitenant == true)
        currentTenantId = user.GetTenantId();

        // Most features come from a tenant's groups, so without one nobody can tell yet whether the user has them.
        if (failedPolicies.Remove(AuthPolicies.TENANT_SELECTED))
        {
            await LoadTenants(user);
            (need, needsLeft) = (Need.Tenant, sessionNeeds + 1);
            return;
        }
        //#endif

        if (failedPolicies.Count > 0 || sessionNeeds is 0)
        {
            //#if (multitenant == true)
            // The page's data is a tenant's, so another of the user's tenants may give them what this one doesn't.
            if (PagePolicies.Contains(AuthPolicies.TENANT_SELECTED))
            {
                await LoadTenants(user);

                if (HasTenantToEnter || loadFailed)
                {
                    (need, needsLeft) = (Need.OtherTenant, 0);
                    return;
                }
            }
            //#endif

            (need, needsLeft) = (Need.Access, 0);
            return;
        }

        (need, needsLeft) = (lacksPrivilege ? Need.PrivilegedSession : Need.ElevatedAccess, sessionNeeds);
    }

    private string NeedIcon => need switch
    {
        //#if (multitenant == true)
        Need.Tenant or Need.OtherTenant => BitIconName.Org,
        //#endif
        Need.PrivilegedSession => BitIconName.Devices3,
        _ => BitIconName.Shield
    };

    /// <summary>Who only has a step left for their session may open the page, so nothing says they may not.</summary>
    private string PageTitle => need is Need.PrivilegedSession or Need.ElevatedAccess ? NeedTitle : Localizer[nameof(AppStrings.NotAuthorizedPageTitle)];

    private string NeedTitle => need switch
    {
        //#if (multitenant == true)
        Need.Tenant => HasOnlyInvitations ? Localizer[nameof(AppStrings.NotAuthorizedInvitedTitle)]
            : HasTenantToEnter || loadFailed ? Localizer[nameof(AppStrings.SelectATenant)]
            : IsDisabledInTheirTenants ? Localizer[nameof(AppStrings.TenantAccessDisabled)]
            : IsTheirTenantClosed ? Localizer[nameof(AppStrings.YourTenantIsClosed)]
            : Localizer[nameof(AppStrings.NotAuthorizedNoTenantTitle)],
        Need.OtherTenant when loadFailed is false => Localizer[nameof(AppStrings.NotAuthorizedOtherTenantTitle), CurrentTenantName ?? ""],
        //#endif
        Need.PrivilegedSession => Localizer[nameof(AppStrings.NotAuthorizedDevicesTitle)],
        Need.ElevatedAccess => Localizer[nameof(AppStrings.ElevatedAccessTitle)],
        _ => Localizer[nameof(AppStrings.NotAuthorizedAccessTitle)]
    };

    private string? NeedMessage => need switch
    {
        //#if (multitenant == true)
        Need.Tenant => HasOnlyInvitations ? Localizer[nameof(AppStrings.NotAuthorizedInvitedMessage)]
            : HasTenantToEnter || loadFailed ? Localizer[nameof(AppStrings.NotAuthorizedSelectTenantMessage)]
            : IsDisabledInTheirTenants || IsTheirTenantClosed ? null // The list below says where, and whom to ask or until when it stays.
            : Localizer[nameof(AppStrings.NotAuthorizedNoTenantMessage)],
        Need.OtherTenant when loadFailed is false => Localizer[nameof(AppStrings.NotAuthorizedOtherTenantMessage)],
        //#endif
        Need.PrivilegedSession => Localizer[nameof(AppStrings.NotAuthorizedDevicesMessage)],
        Need.ElevatedAccess => Localizer[nameof(AppStrings.NotAuthorizedVerifyMessage)],
        _ => Localizer[nameof(AppStrings.NotAuthorizedAccessMessage)]
    };

    //#if (multitenant == true)
    private IEnumerable<TenantDto> TenantsToEnter => tenants
        .Where(tenant => tenant.Id != currentTenantId && tenant.DeletionOn is null && (isGlobalAdmin || tenant.CurrentUserMembershipStatus is not TenantMembershipStatus.Disabled));

    private bool HasTenantToEnter => TenantsToEnter.Any();

    private bool HasOnlyInvitations => isGlobalAdmin is false && HasTenantToEnter && TenantsToEnter.All(tenant => tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Invited);

    private bool IsDisabledInTheirTenants => HasTenantToEnter is false && tenants.Any(tenant => tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Disabled);

    private bool IsTheirTenantClosed => HasTenantToEnter is false && tenants.Any(tenant => tenant.DeletionOn is not null);

    private string? CurrentTenantName => tenants.FirstOrDefault(tenant => tenant.Id == currentTenantId)?.DisplayName;

    private async Task LoadTenants(ClaimsPrincipal user)
    {
        try
        {
            isGlobalAdmin = await AuthorizationService.IsAuthorized(user, AppFeatures.Management.Tenant_Manage_Global);
            tenants = await userController.GetTenants(CurrentCancellationToken);
            loadFailed = false;
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
    }

    private async Task SwitchTenant(TenantDto tenant)
    {
        await AuthManager.SwitchTenant(tenant.Id, CurrentCancellationToken);
    }
    //#endif

    private IEnumerable<string> PagePolicies => PageType is null ? [] : PageType.GetCustomAttributes(inherit: true)
        .OfType<IAuthorizeData>()
        .Select(authorizeData => authorizeData.Policy)
        .OfType<string>()
        .Distinct();

    private async Task<List<string>> GetFailedPolicies(ClaimsPrincipal user)
    {
        List<string> failedPolicies = [];

        foreach (var policy in PagePolicies)
        {
            if (await AuthorizationService.IsAuthorized(user, policy) is false)
            {
                failedPolicies.Add(policy);
            }
        }

        return failedPolicies;
    }

    private async Task SignIn()
    {
        var returnUrl = ReturnUrl is null ? NavigationManager.GetRelativePath() : GetSafeReturnUrl();

        if (await signInModalService.SignIn(returnUrl) && ReturnUrl is not null)
        {
            NavigationManager.NavigateTo(returnUrl, replace: true);
        }

        // Alternatively, you can redirect the user to the sign-in page.
        // NavigationManager.NavigateTo($"{PageUrls.SignIn}?return-url={Uri.EscapeDataString(returnUrl)}");
    }
}
