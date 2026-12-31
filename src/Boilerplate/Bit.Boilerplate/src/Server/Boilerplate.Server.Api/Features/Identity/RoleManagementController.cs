//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif
//#if (notification == true)
using Boilerplate.Server.Api.Features.PushNotification;
//#endif

namespace Boilerplate.Server.Api.Features.Identity;

[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
[Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS),
    Authorize(Policy = AuthPolicies.ELEVATED_ACCESS),
    //#if (multitenant == true)
    Authorize(Policy = AuthPolicies.TENANT_SELECTED),
    //#endif
    // Everything but listing the groups and notifying them needs Roles_Manage too.
    Authorize(Policy = AppFeatures.UserGroupsPage)]
public partial class RoleManagementController : AppControllerBase, IRoleManagementController
{
    //#if (signalR == true)
    [AutoInject] private IHubContext<AppHub> appHubContext = default!;
    //#endif

    //#if (notification == true)
    [AutoInject] private PushNotificationService pushNotificationService = default!;
    //#endif

    [AutoInject] private UserManager<User> userManager = default!;
    [AutoInject] private RoleManager<Role> roleManager = default!;
    [AutoInject] private ClaimGrantRules claimGrantRules = default!;


    [HttpGet]
    public async Task<PagedResponse<RoleDto>> GetRoles(ODataQueryOptions<RoleDto> odataQuery, CancellationToken cancellationToken)
    {
        return await GetRolesQuery().ToPagedResponse(odataQuery, cancellationToken);
    }

    private IQueryable<RoleDto> GetRolesQuery()
    {
        //#if (multitenant == true)
        var currentTenantId = User.GetTenantId();
        var canManageAllTenants = User.HasFeature(AppFeatures.Management.Tenant_Manage_Global);

        return roleManager.Roles
                          .Where(r => r.TenantId == currentTenantId || (canManageAllTenants && r.TenantId == null))
                          .Project();
        //#endif
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        //#if (multitenant != true)
        var isUserGlobalAdmin = User.IsInRole(AppRoles.GlobalAdmin);

        return roleManager.Roles
                          .WhereIf(isUserGlobalAdmin is false, r => r.Name != AppRoles.GlobalAdmin)
                          .Project();
        //#endif
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
    }

    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    [HttpGet("{roleId}")]
    public async Task<PagedResponse<UserDto>> GetMembers(Guid roleId, ODataQueryOptions<UserDto> odataQuery, CancellationToken cancellationToken)
    {
        var role = await GetRoleById(roleId, cancellationToken);

        var query = userManager.Users.Where(u => u.Roles.Any(r => r.RoleId == role.Id));

        //#if (multitenant == true)
        foreach (var tenantId in TenantsToBeIn(role, joining: false))
        {
            query = query.Where(u => u.TenantMemberships.Any(tm => tm.TenantId == tenantId && tm.AcceptedOn != null));
        }
        //#endif

        var page = await query.Project().ToPagedResponse(odataQuery, cancellationToken);

        await DbContext.SetLastSeenOn(page.Items, User, cancellationToken);

        return WithoutPersonalDetails(page);
    }

    /// <summary>The confirmed users who aren't in the group and may join it.</summary>
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    [HttpGet("{roleId}")]
    public async Task<PagedResponse<UserDto>> GetNonMembers(Guid roleId, ODataQueryOptions<UserDto> odataQuery, CancellationToken cancellationToken)
    {
        var role = await GetRoleById(roleId, cancellationToken);

        var query = userManager.Users
                          .Where(u => u.EmailConfirmed || u.PhoneNumberConfirmed || u.Logins.Any() /*External sign-in*/)
                          .Where(u => u.Roles.Any(r => r.RoleId == role.Id) == false);

        //#if (multitenant == true)
        foreach (var tenantId in TenantsToBeIn(role, joining: true))
        {
            query = query.Where(u => u.TenantMemberships.Any(tm => tm.TenantId == tenantId && tm.AcceptedOn != null));
        }
        //#endif

        return WithoutPersonalDetails(await query.Project().ToPagedResponse(odataQuery, cancellationToken));
    }

    /// <summary>Whoever manages a group needs to know who its users are, not their gender or birth date.</summary>
    private static PagedResponse<UserDto> WithoutPersonalDetails(PagedResponse<UserDto> page)
    {
        foreach (var user in page.Items)
        {
            user.Gender = null;
            user.BirthDate = null;
        }

        return page;
    }

    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    [HttpGet("{roleId}"), EnableQuery]
    public IQueryable<ClaimDto> GetClaims(Guid roleId)
    {
        var query = DbContext.RoleClaims.Where(rc => rc.RoleId == roleId);

        //#if (multitenant == true)
        if (User.HasFeature(AppFeatures.Management.Tenant_Manage_Global) is false)
        {
            // Non Global admins may only see the roles of the current tenant.
            var tenantId = User.GetTenantId();
            query = query.Where(rc => rc.Role!.TenantId == tenantId);
        }
        //#endif

        return query.Project();
    }

    [HttpGet]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public List<ClaimDto> GetQuotaDefaults()
    {
        return [.. AppQuotas.All.Select(quota => new ClaimDto
        {
            ClaimType = quota.ClaimType,
            ClaimValue = claimGrantRules.GetDefault(quota).ToString(CultureInfo.InvariantCulture)
        })];
    }

    [HttpPost]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task<RoleDto> Create(RoleDto roleDto, CancellationToken cancellationToken)
    {
        var role = roleDto.Map();

        if (AppRoles.IsBuiltInRole(role.Name!))
            throw new BadRequestException(Localizer[nameof(AppStrings.CanNotChangeBuiltInRole), role.Name!]);

        //#if (multitenant == true)
        role.TenantId = User.GetTenantId();
        //#endif

        var result = await roleManager.CreateAsync(role);

        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());

        return role.Map();
    }

    [HttpPost]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task<RoleDto> Update(RoleDto roleDto, CancellationToken cancellationToken)
    {
        var role = await GetRoleById(roleDto.Id, cancellationToken);

        // Checked BEFORE Patch, against BOTH names: role.Name blocks editing/renaming an existing built-in role (e.g.
        // renaming t-admin/g-admin away, which would strip everyone's admin features), and roleDto.Name blocks renaming a
        // custom role TO a reserved built-in name (which would escalate to global admin, since built-in names become
        // elevated feature grants at token-read time - See AppJwtSecureDataFormat.Unprotect).
        if (AppRoles.IsBuiltInRole(role.Name!) || AppRoles.IsBuiltInRole(roleDto.Name!))
            throw new BadRequestException(Localizer[nameof(AppStrings.CanNotChangeBuiltInRole), role.Name!]);

        roleDto.Patch(role);

        var result = await roleManager.UpdateAsync(role);

        if (result.Succeeded is false)
            throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());

        return role.Map();
    }

    [HttpDelete("{roleId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task Delete(Guid roleId, CancellationToken cancellationToken)
    {
        var role = await GetRoleById(roleId, cancellationToken);

        if (AppRoles.IsBuiltInRole(role.Name!))
            throw new BadRequestException(Localizer[nameof(AppStrings.CanNotChangeBuiltInRole), role.Name!]);

        claimGrantRules.EnsureCallerHolds(User, await WhatItGives(role, cancellationToken));

        // Deleted here rather than by the database, so the activity log tells what the group gave and who was in it.
        DbContext.RoleClaims.RemoveRange(await DbContext.RoleClaims.Where(rc => rc.RoleId == role.Id).ToListAsync(cancellationToken));
        DbContext.UserRoles.RemoveRange(await DbContext.UserRoles.Where(ur => ur.RoleId == role.Id).Include(ur => ur.User).ToListAsync(cancellationToken));

        await roleManager.DeleteAsync(role);
    }

    [HttpPost("{roleId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task AddClaims(Guid roleId, List<ClaimDto> claims, CancellationToken cancellationToken)
    {
        var role = await GetRoleById(roleId, cancellationToken);

        EnsureRoleClaimsAreEditable(role);

        await claimGrantRules.EnsureCallerCanGrant(User, claims, cancellationToken);

        var missing = ClaimGrantRules.ExceptStored(claims, await DbContext.RoleClaims.Where(rc => rc.RoleId == role.Id).Project().ToListAsync(cancellationToken));

        await DbContext.RoleClaims.AddRangeAsync(missing.Select(claim => new RoleClaim { RoleId = role.Id, ClaimType = claim.ClaimType, ClaimValue = claim.ClaimValue }), cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    [HttpPost("{roleId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task UpdateClaims(Guid roleId, List<ClaimDto> claims, CancellationToken cancellationToken)
    {
        var role = await GetRoleById(roleId, cancellationToken);

        EnsureRoleClaimsAreEditable(role);

        await claimGrantRules.EnsureCallerCanGrant(User, claims, cancellationToken);

        ClaimGrantRules.EnsureSingleValuedClaimsAreNotRepeated(claims);

        foreach (var claim in claims)
        {
            var existing = await StoredClaims(role.Id, claim).ToListAsync(cancellationToken);

            if (existing is [var same] && same.ClaimValue == claim.ClaimValue)
                continue;

            DbContext.RoleClaims.RemoveRange(existing);
            await DbContext.RoleClaims.AddAsync(new()
            {
                RoleId = role.Id,
                ClaimType = claim.ClaimType,
                ClaimValue = claim.ClaimValue
            }, cancellationToken);
        }

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    [HttpPost("{roleId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task DeleteClaims(Guid roleId, List<ClaimDto> claims, CancellationToken cancellationToken)
    {
        var role = await GetRoleById(roleId, cancellationToken);

        EnsureRoleClaimsAreEditable(role);

        claimGrantRules.EnsureCallerCanRevoke(User, claims);

        foreach (var claim in claims)
        {
            DbContext.RoleClaims.RemoveRange(await StoredClaims(role.Id, claim).ToListAsync(cancellationToken));
        }

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Puts the user in the group or takes them out of it, and does nothing when that is so already.</summary>
    [HttpPost]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task SetUserRole(UserRoleDto dto, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(dto.UserId.ToString())
            ?? throw new ResourceNotFoundException().WithData("Reason", "User not found.");

        var role = await GetRoleById(dto.RoleId, cancellationToken);

        if (role.Name == AppRoles.GlobalAdmin && User.IsInRole(AppRoles.GlobalAdmin) is false)
            throw new ForbiddenException();

        //#if (multitenant == true)
        foreach (var tenantId in TenantsToBeIn(role, joining: dto.IsInRole))
        {
            if (await DbContext.TenantMemberships.AnyAsync(tm => tm.UserId == user.Id && tm.TenantId == tenantId && tm.AcceptedOn != null, cancellationToken) is false)
                throw new ResourceNotFoundException().WithData("Reason", "User not found in the tenant.");
        }

        // userManager.AddToRoleAsync/RemoveFromRoleAsync find the role by its name which is not unique under multi-tenant
        // (each tenant has its own t-admin role for example), so the UserRoles are managed directly here.
        //#endif
        var userRole = await DbContext.UserRoles.FirstOrDefaultAsync(ur => ur.UserId == user.Id && ur.RoleId == role.Id, cancellationToken);

        if (dto.IsInRole == userRole is not null)
            return;

        var given = await WhatItGives(role, cancellationToken);

        if (userRole is null)
        {
            await claimGrantRules.EnsureCallerCanGrant(User, given, cancellationToken);

            await DbContext.UserRoles.AddAsync(new()
            {
                UserId = user.Id,
                RoleId = role.Id,
                //#if (multitenant == true)
                TenantId = role.TenantId
                //#endif
            }, cancellationToken);
        }
        else
        {
            claimGrantRules.EnsureCallerHolds(User, given);

            if (role.Name == AppRoles.GlobalAdmin && await userManager.IsLastGlobalAdmin(user.Id, cancellationToken))
                throw new BadRequestException(Localizer[nameof(AppStrings.UserCantUnassignAllGlobalAdminsErrorMessage)]);

            //#if (multitenant == true)
            if (role.Name == AppRoles.TenantAdmin)
                await DbContext.EnsureTenantKeepsAnAdmin(role.TenantId!.Value, user.Id, User, cancellationToken);
            //#endif

            DbContext.UserRoles.Remove(userRole);
        }

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    [HttpPost("{roleId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task RemoveAllUsersFromRole(Guid roleId, CancellationToken cancellationToken)
    {
        var role = await GetRoleById(roleId, cancellationToken);

        // Emptying any other role - including members - is a legitimate bulk operation. g-admin is not: this
        // deletes every assignment at once, so it always removes the LAST global admin, which is exactly what
        // SetUserRole refuses to do one row at a time. Afterwards nobody can grant g-admin back either, because
        // doing so itself requires being a global admin - so the deployment is locked out with no in-app way back.
        if (role.Name == AppRoles.GlobalAdmin)
        {
            if (User.IsInRole(AppRoles.GlobalAdmin) is false)
                throw new ForbiddenException();

            throw new BadRequestException(Localizer[nameof(AppStrings.UserCantUnassignAllGlobalAdminsErrorMessage)]);
        }

        //#if (multitenant == true)
        if (role.Name == AppRoles.TenantAdmin && User.IsInRole(AppRoles.GlobalAdmin) is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.TenantNeedsAnAdminErrorMessage)]);
        //#endif

        claimGrantRules.EnsureCallerHolds(User, await WhatItGives(role, cancellationToken));

        // With their users, so each member's row names them without a query of its own.
        DbContext.UserRoles.RemoveRange(await DbContext.UserRoles.Where(ur => ur.RoleId == role.Id).Include(ur => ur.User).ToListAsync(cancellationToken));

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    //#if (notification == true || signalR == true)
    [HttpPost]
    public async Task SendNotification(SendNotificationToRoleDto dto, CancellationToken cancellationToken)
    {
        // Ensure the target role exists and (for non global admins) belongs to the caller's tenant before broadcasting
        // to its users - otherwise a tenant admin could push an in-app notification to another tenant's users.
        var role = await GetRoleById(dto.RoleId, cancellationToken);

        // The page url ends up in a push notification payload, and clicking that notification navigates the app
        // (or opens a window) at it. An absolute url would take the user off origin, inside the app's own chrome
        // and carrying the app's own name and icon, which is a phishing primitive - so keep it app relative.
        if (dto.PageUrl is not null && Uri.IsAppRelativeUrl(dto.PageUrl) is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.InvalidPageUrl)]);

        DbContext.Audit(AuditAction.NotificationSent, AuditItemType.UserGroup, role.Id.ToString(), role.Name,
            changes: [new("Message", null, dto.Message), .. dto.PageUrl is null ? Array.Empty<AuditChangeDto>() : [new("PageUrl", null, dto.PageUrl)]]);
        await DbContext.SaveChangesAsync(cancellationToken);

        //#if (signalR == true)
        var signalRConnectionIds = await DbContext.UserSessions.Where(us => us.NotificationStatus == UserSessionNotificationStatus.Allowed &&
                                                                            us.SignalRConnectionId != null &&
                                                                            us.User!.Roles.Any(r => r.RoleId == dto.RoleId))
                                                               //#if (multitenant == true)
                                                               // A tenant scoped role only notifies the sessions currently signed into that tenant, so a user holding
                                                               // tenant A's role but signed into tenant B doesn't receive it on her tenant B session (global roles notify all).
                                                               .Where(us => role.TenantId == null || us.TenantId == role.TenantId)
                                                               //#endif
                                                               .Select(us => us.SignalRConnectionId!).ToArrayAsync(cancellationToken);

        await appHubContext.Clients.Clients(signalRConnectionIds)
                                   .SendAsync(SharedAppMessages.SHOW_MESSAGE, dto.Message, dto.PageUrl is null ? null : new Dictionary<string, string?> { { "pageUrl", dto.PageUrl } }, cancellationToken);
        //#endif

        //#if (notification == true)
        await pushNotificationService.RequestPush(new()
        {
            Message = dto.Message,
            PageUrl = dto.PageUrl,
            UserRelatedPush = true,
            //#if (signalR == true)
            RequesterUserSessionId = User.GetSessionId()
            //#endif
        }, customSubscriptionFilter: s => s.UserSession!.User!.Roles.Any(r => r.RoleId == dto.RoleId)
                                          //#if (multitenant == true)
                                          // Same tenant scoping as the SignalR recipients above: a tenant scoped role only pushes to the sessions signed into that tenant.
                                          && (role.TenantId == null || s.UserSession!.TenantId == role.TenantId)
                                          //#endif
                                          , cancellationToken: cancellationToken);
        //#endif
    }
    //#endif


    private async Task<Role> GetRoleById(Guid id, CancellationToken cancellationToken)
    {
        var role = await roleManager.Roles.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
                    ?? throw new ResourceNotFoundException().WithData("Reason", "Role not found.");

        //#if (multitenant == true)
        // Non Global admins may only manage the roles of the current tenant.
        if (User.HasFeature(AppFeatures.Management.Tenant_Manage_Global) is false && role.TenantId != User.GetTenantId())
            throw new ResourceNotFoundException().WithData("Reason", "Role not found in the current tenant.");
        //#endif

        return role;
    }

    private void EnsureRoleClaimsAreEditable(Role role)
    {
        if (role.Name is AppRoles.GlobalAdmin
            //#if (multitenant == true)
            or AppRoles.TenantAdmin
            //#endif
            )
            throw new BadRequestException(Localizer[nameof(AppStrings.UserCantChangeSuperAdminRoleClaimsErrorMessage)]);
    }

    //#if (multitenant == true)
    /// <summary>
    /// The tenants a user has to be an accepted member of: the caller's own unless they hold Users_Manage_Global, and to join
    /// a tenant's group that tenant, since the group gives nothing outside it.
    /// </summary>
    private IEnumerable<Guid?> TenantsToBeIn(Role role, bool joining)
    {
        Guid?[] tenantIds = [User.HasFeature(AppFeatures.Management.Users_Manage_Global) ? null : User.GetTenantId(), joining ? role.TenantId : null];

        return tenantIds.Where(id => id is not null).Distinct();
    }
    //#endif

    /// <summary>What joining the group hands over, and leaving it takes away.</summary>
    private async Task<IEnumerable<ClaimDto>> WhatItGives(Role role, CancellationToken cancellationToken)
    {
        return claimGrantRules.ImpliedBy(role.Name, await DbContext.RoleClaims.Where(rc => rc.RoleId == role.Id).Project().ToListAsync(cancellationToken));
    }

    /// <summary>The rows that hold the claim: one feature, or whatever number the quota has now, since the caller's page may show an earlier one.</summary>
    private IQueryable<RoleClaim> StoredClaims(Guid roleId, ClaimDto claim)
    {
        return DbContext.RoleClaims.Where(rc => rc.RoleId == roleId && rc.ClaimType == claim.ClaimType)
                                   .WhereIf(ClaimGrantRules.IsSingleValued(claim.ClaimType) is false, rc => rc.ClaimValue == claim.ClaimValue);
    }
}
