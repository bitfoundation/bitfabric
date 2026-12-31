//+:cnd:noEmit
using Boilerplate.Shared.Features.Audit;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Server.Api.Features.Identity;

public partial class UserManagementController
{
    /// <summary>
    /// Keeps the user out until they are enabled again, and ends their sessions now, the ones their connected apps hold included.
    /// </summary>
    [HttpPost("{userId}")]
    [Authorize(Policy = AppFeatures.Management.Users_Manage)]
    public async Task Disable(Guid userId, CancellationToken cancellationToken)
    {
        var user = await FindUserToDisable(userId, cancellationToken);

        //#if (multitenant == true)
        if (User.HasFeature(AppFeatures.Management.Users_Manage_Global) is false)
        {
            // As in Delete, only Users_Manage_Global reaches the account itself. Anyone else disables the user in the
            // current tenant, and they still sign in and use their other tenants.
            await DisableInCurrentTenant(user, cancellationToken);
            return;
        }
        //#endif

        if (user.DisabledOn is not null)
            return;

        user.DisabledOn = TimeProvider.GetUtcNow();

        var userSessions = await DbContext.RemoveSessions(DbContext.UserSessions.Where(us => us.UserId == userId), cancellationToken);

        AuditAccountState(AuditAction.Disabled, user);

        await SaveAccountState(user);

        //#if (signalR == true)
        await appHubContext.Clients.PublishSessionRevoked(userSessions.Select(us => us.Id), cancellationToken);
        //#endif
    }

    /// <summary>Lets a user <see cref="Disable"/> kept out back in. Their ended sessions stay ended.</summary>
    [HttpPost("{userId}")]
    [Authorize(Policy = AppFeatures.Management.Users_Manage)]
    public async Task Enable(Guid userId, CancellationToken cancellationToken)
    {
        var user = await FindUserToDisable(userId, cancellationToken);

        //#if (multitenant == true)
        // Enabling a disabled account leaves what its tenants disabled as they left it. Once the account is enabled, a
        // Users_Manage_Global holder enables the user in the tenant they are signed into, which is the way back when that
        // tenant has no other user manager.
        if (user.DisabledOn is null || User.HasFeature(AppFeatures.Management.Users_Manage_Global) is false)
        {
            await EnableInCurrentTenant(user, cancellationToken);
            return;
        }
        //#else
        if (user.DisabledOn is null)
            return;
        //#endif

        user.DisabledOn = null;

        AuditAccountState(AuditAction.Enabled, user);

        await SaveAccountState(user);
    }

    /// <summary>
    /// Not the caller, who could be disabled themselves with an access token still valid for minutes, and an admin only for
    /// another one (See EnsureCallerCanManage).
    /// </summary>
    private async Task<User> FindUserToDisable(Guid userId, CancellationToken cancellationToken)
    {
        if (User.GetUserId() == userId)
            throw new BadRequestException(Localizer[nameof(AppStrings.UserCantDisableItselfErrorMessage)]);

        //#if (multitenant == true)
        // Before the global-admin guard, for the reason Delete spells out: the two throw different status codes.
        await EnsureUserIsInCurrentTenant(userId, cancellationToken);
        //#endif

        await EnsureCallerCanManage(userId, cancellationToken,
                                    Localizer[nameof(AppStrings.UserCantDisableGlobalAdminErrorMessage)]);

        return await userManager.FindByIdAsync(userId.ToString())
            ?? throw new ResourceNotFoundException().WithData("Reason", "User not found.");
    }

    private void AuditAccountState(AuditAction action, User user)
    {
        var row = DbContext.Audit(action, AuditItemType.User, user.Id.ToString(), user.DisplayName, user.Id);
        //#if (multitenant == true)
        row.TenantId = null; // The account is no tenant's, so the tenant the caller happens to be in doesn't log it.
        //#endif
    }

    /// <summary>
    /// Through Identity, which renews the concurrency stamp: a request that loaded the user before this can't save its copy
    /// over the new state.
    /// </summary>
    private async Task SaveAccountState(User user)
    {
        var result = await userManager.UpdateAsync(user);

        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray()).WithData("UserId", user.Id);
    }

    //#if (multitenant == true)
    private async Task DisableInCurrentTenant(User user, CancellationToken cancellationToken)
    {
        if (await FindCurrentTenantMembership(user.Id, cancellationToken) is not { DisabledOn: null } membership)
            return;

        await DbContext.EnsureTenantKeepsAnAdmin(membership.TenantId, user.Id, User, cancellationToken);

        membership.DisabledOn = TimeProvider.GetUtcNow();

        var userSessions = await DbContext.RemoveSessions(DbContext.UserSessions.Where(us => us.UserId == user.Id && us.TenantId == membership.TenantId), cancellationToken);

        AuditMembershipState(AuditAction.Disabled, membership, user);

        await DbContext.SaveChangesAsync(cancellationToken);

        //#if (signalR == true)
        await appHubContext.Clients.PublishSessionRevoked(userSessions.Select(us => us.Id), cancellationToken);
        //#endif
    }

    private async Task EnableInCurrentTenant(User user, CancellationToken cancellationToken)
    {
        if (await FindCurrentTenantMembership(user.Id, cancellationToken) is not { DisabledOn: not null } membership)
            return;

        membership.DisabledOn = null;

        AuditMembershipState(AuditAction.Enabled, membership, user);

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private Task<TenantMembership?> FindCurrentTenantMembership(Guid userId, CancellationToken cancellationToken)
    {
        var tenantId = User.GetTenantId();

        return DbContext.TenantMemberships.Include(tm => tm.Tenant).FirstOrDefaultAsync(tm => tm.UserId == userId && tm.TenantId == tenantId, cancellationToken);
    }

    private void AuditMembershipState(AuditAction action, TenantMembership membership, User user)
    {
        // The tenant's name tells the row apart from the account's own, in the lists that show both.
        DbContext.Audit(action, AuditItemType.User, user.Id.ToString(), user.DisplayName, user.Id,
            [new(nameof(AppStrings.Tenant), null, membership.Tenant!.Title ?? membership.Tenant.Name)]);
    }

    /// <summary>Sets <see cref="UserDto.DisabledInTenantOn"/> of a page of users from their memberships of the current tenant, in one query.</summary>
    private async Task SetDisabledInTenantOn(UserDto[] users, CancellationToken cancellationToken)
    {
        var tenantId = User.GetTenantId();
        var userIds = users.Select(u => u.Id).ToArray();

        var disabledOn = await DbContext.TenantMemberships
            .Where(tm => tm.TenantId == tenantId && tm.DisabledOn != null && userIds.Contains(tm.UserId))
            .ToDictionaryAsync(tm => tm.UserId, tm => tm.DisabledOn, cancellationToken);

        foreach (var user in users)
        {
            user.DisabledInTenantOn = disabledOn.GetValueOrDefault(user.Id);
        }
    }
    //#endif
}
