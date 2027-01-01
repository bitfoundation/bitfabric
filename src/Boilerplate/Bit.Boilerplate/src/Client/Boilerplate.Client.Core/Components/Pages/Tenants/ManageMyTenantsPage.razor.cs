using Boilerplate.Client.Core.Components.Pages.Management;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

public partial class ManageMyTenantsPage
{
    private const string CreateSection = "create";
    private const string InviteSection = "invite";

    private string? expandedSection;
    private bool isLoading;
    private bool loadFailed;
    private bool isSaving;
    private bool isGlobalAdmin;
    private Guid? editingTenantId;
    private Guid? leavingTenantId;
    private Guid? openingTenantId;
    private Guid? switchingTenantId;
    private TenantDto? tenantToLeave;
    private bool isLeaveTenantDialogOpen;
    private TenantDto? currentTenant;
    private TenantDto newTenant = new();
    private List<TenantDto> tenants = [];
    private AppDataAnnotationsValidator createValidatorRef = default!;


    [AutoInject] IUserController userController = default!;
    [AutoInject] ITenantController tenantController = default!;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await LoadTenants();
    }

    private async Task LoadTenants()
    {
        isLoading = true;

        try
        {
            var user = (await AuthenticationStateTask).User;
            // The tenant currently selected in the user's claims (if any) is highlighted in the list.
            // Global admins see every active tenant and can freely switch into any of them, so they never see the Accept (invitation) action.
            isGlobalAdmin = await AuthorizationService.IsAuthorized(user, AppFeatures.Management.Tenant_Manage_Global);
            tenants = await userController.GetTenants(CurrentCancellationToken);
            currentTenant = tenants.FirstOrDefault(t => t.Id == user.GetTenantId());
            loadFailed = false;

            if (tenants.Count is 0)
            {
                expandedSection ??= CreateSection;
            }
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
        finally
        {
            isLoading = false;
        }
    }

    private bool IsSelected(TenantDto tenant) => tenant.Id == currentTenant?.Id;

    // A pending invitation (Accept action) is only relevant for regular users; global admins always just switch.
    private bool IsPendingInvitation(TenantDto tenant) => tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Invited && isGlobalAdmin is false;

    // The tenant disabled the user, who can neither switch into it nor leave it. A global admin enters any tenant all the same.
    private bool IsDisabledIn(TenantDto tenant) => tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Disabled && isGlobalAdmin is false;

    private static bool IsClosed(TenantDto tenant) => tenant.DeletionOn is not null;

    private string ClosedMessage(TenantDto tenant)
        => Localizer[nameof(AppStrings.TenantIsClosedMessage), tenant.DisplayName!, TimeZoneService.ToLocalTime(tenant.DeletionOn!.Value).ToString("D", CultureInfo.CurrentCulture)];

    // Whether the current user has a membership row for this tenant that she can leave. None means she has none, which only
    // happens for a global admin (she is listed every active tenant) - and leaving a tenant she never joined can only 404.
    private bool IsMemberOf(TenantDto tenant) => tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Invited or TenantMembershipStatus.Member;

    // Keyed off AcceptedOn exactly like the server: leaving a membership that was never accepted DELETES it (declining
    // the invitation) rather than resetting it, and that is irreversible without a fresh invite. Deliberately not
    // IsPendingInvitation, which also ands in isGlobalAdmin and so would promise the recoverable outcome to a global
    // admin whose row the server is about to delete.
    private bool IsDecliningInvitation(TenantDto tenant) => tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Invited;

    // One switches first: a tenant is changed only from inside (See TenantController.Update).
    private bool CanEdit(TenantDto tenant) => tenant.CanCurrentUserEdit && IsClosed(tenant) is false && IsPendingInvitation(tenant) is false && IsDisabledIn(tenant) is false;

    /// <summary>Reopening the form starts it fresh, without what an unsaved visit left in it.</summary>
    private void OnSectionExpand(BitAccordionListOption section)
    {
        if (section.Key is CreateSection)
        {
            newTenant = new();
        }
    }

    /// <summary>
    /// Switches into (or accepts the invitation of) the given tenant. Accepting and switching share the exact same code path,
    /// since the server accepts a pending invitation the first time the user switches into the tenant (See IdentityController.Refresh).
    /// </summary>
    private async Task SwitchTo(TenantDto tenant)
    {
        if (switchingTenantId is not null || IsSelected(tenant)) return;

        switchingTenantId = tenant.Id;

        try
        {
            await AuthManager.SwitchTenant(tenant.Id, CurrentCancellationToken);
        }
        finally
        {
            switchingTenantId = null;
        }
    }

    /// <summary>Opens the tenant's own tab of App settings, after entering the tenant when it isn't the current one.</summary>
    private async Task Edit(TenantDto tenant)
    {
        if (editingTenantId is not null) return;

        editingTenantId = tenant.Id;

        try
        {
            if (IsSelected(tenant) is false && await AuthManager.SwitchTenant(tenant.Id, CurrentCancellationToken) is false) return;

            NavigationManager.NavigateTo($"{PageUrls.AppSettings}?{AppSettingsPage.ViewQueryKey}={AppSettingsPage.TenantView}");
        }
        finally
        {
            editingTenantId = null;
        }
    }

    private async Task OpenAgain(TenantDto tenant)
    {
        if (openingTenantId is not null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        openingTenantId = tenant.Id;

        try
        {
            await tenantController.OpenAgain(tenant.Id, CurrentCancellationToken);

            SnackBarService.Success(Localizer[nameof(AppStrings.TenantIsOpenAgain), tenant.DisplayName!]);

            await LoadTenants();
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }
        finally
        {
            openingTenantId = null;
        }
    }

    private async Task CreateTenant()
    {
        if (isSaving) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        isSaving = true;

        try
        {
            // Creating a tenant makes the current user its t-admin, so she gets switched into it right away.
            var createdTenant = await tenantController.Create(newTenant, CurrentCancellationToken);
            newTenant = new();

            if (await AuthManager.SwitchTenant(createdTenant.Id, CurrentCancellationToken) is false)
            {
                await LoadTenants();
            }
        }
        catch (ResourceValidationException e)
        {
            createValidatorRef.DisplayErrors(e);
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }
        finally
        {
            isSaving = false;
        }
    }

    /// <summary>
    /// Leaves the given tenant (whether it's the current one or not) without having to pick another tenant first.
    /// The server moves the user's affected sessions to her next accepted tenant or none, then the token gets refreshed
    /// so the client picks up the new (or empty) tenant claim.
    /// </summary>
    private void ConfirmLeaveTenant(TenantDto tenant)
    {
        tenantToLeave = tenant;
        isLeaveTenantDialogOpen = true;
    }

    private async Task LeaveTenant()
    {
        if (leavingTenantId is not null) return;

        if (tenantToLeave is null) return;

        var tenant = tenantToLeave;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        leavingTenantId = tenant.Id;

        try
        {
            await userController.LeaveTenant(tenant.Id, CurrentCancellationToken);

            // Refreshing the token makes the server re-evaluate the tenant claim (falling back to another accepted tenant or none).
            await AuthManager.RefreshToken(requestedBy: "LeaveTenant");

            // Leaving the current one restarted the app.
            if (IsSelected(tenant) is false)
            {
                await LoadTenants();
            }
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }
        finally
        {
            leavingTenantId = null;
            tenantToLeave = null;
        }
    }
}
