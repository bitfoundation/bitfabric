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
                          // Non Global admins may only see the roles of the current tenant.
                          .WhereIf(canManageAllTenants is false, r => r.TenantId == currentTenantId)
                          // A global admin sees every tenant's roles only while NO tenant is selected; once one is, the
                          // list narrows to that tenant's roles plus the global ones (g-admin), which is the same
                          // scoping UserClaimsService applies when it builds a token. Otherwise the page grows by one
                          // t-admin (and one members, ...) per tenant and stops being usable.
                          .WhereIf(canManageAllTenants && currentTenantId is not null, r => r.TenantId == null || r.TenantId == currentTenantId)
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
        var query = userManager.Users.Where(u => u.Roles.Any(r => r.RoleId == roleId));

        //#if (multitenant == true)
        if (User.HasFeature(AppFeatures.Management.Tenant_Manage_Global) is false)
        {
            var tenantId = User.GetTenantId();
            query = query.Where(u => u.Roles.Any(r => r.RoleId == roleId && r.Role!.TenantId == tenantId)
                                     && u.TenantMemberships.Any(tm => tm.TenantId == tenantId && tm.AcceptedOn != null));
        }
        //#endif

        var page = await query.Project().ToPagedResponse(odataQuery, cancellationToken);

        await DbContext.SetLastSeenOn(page.Items, User, cancellationToken);

        return page;
    }

    /// <summary>The confirmed users who aren't in the group.</summary>
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    [HttpGet("{roleId}")]
    public async Task<PagedResponse<UserDto>> GetNonMembers(Guid roleId, ODataQueryOptions<UserDto> odataQuery, CancellationToken cancellationToken)
    {
        var query = userManager.Users
                          .Where(u => u.EmailConfirmed || u.PhoneNumberConfirmed || u.Logins.Any() /*External sign-in*/)
                          .Where(u => u.Roles.Any(r => r.RoleId == roleId) == false);

        //#if (multitenant == true)
        if (User.HasFeature(AppFeatures.Management.Tenant_Manage_Global) is false)
        {
            // Non Global admins may only see the users of the current tenant that have accepted their invitation.
            var tenantId = User.GetTenantId();
            query = query.Where(u => u.TenantMemberships.Any(tm => tm.TenantId == tenantId && tm.AcceptedOn != null));
        }
        //#endif

        return await query.Project().ToPagedResponse(odataQuery, cancellationToken);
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

        await roleManager.DeleteAsync(role);
    }

    [HttpPost("{roleId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task AddClaims(Guid roleId, List<ClaimDto> claims, CancellationToken cancellationToken)
    {
        List<RoleClaim> entities = [];

        var role = await GetRoleById(roleId, cancellationToken);

        EnsureRoleClaimsAreEditable(role);

        await claimGrantRules.EnsureCallerCanGrant(User, claims, cancellationToken);

        // A role may hold at most one row of a single valued claim type, which is what lets every reader (and the roles
        // page) treat it as a single value. Two rows have to be rejected rather than silently accepted - the unique
        // index on (RoleId, ClaimType, ClaimValue) only stops an identical duplicate, not two different values.
        // Both sources have to be checked: what the role already holds, AND what this one request carries twice.
        ClaimGrantRules.EnsureSingleValuedClaimsAreNotRepeated(claims);

        foreach (var claimType in ClaimGrantRules.SingleValuedClaimTypesIn(claims))
        {
            if (await DbContext.RoleClaims.AnyAsync(rc => rc.RoleId == role.Id && rc.ClaimType == claimType, cancellationToken))
                throw new BadRequestException().WithData("Reason", $"The role already has a '{claimType}' claim. Use UpdateClaims to change its value.");
        }

        var duplicatePairInRequest = claims.GroupBy(c => (c.ClaimType, c.ClaimValue)).FirstOrDefault(g => g.Count() > 1);

        if (duplicatePairInRequest is not null)
            throw new BadRequestException().WithData("Reason", $"The claim '{duplicatePairInRequest.Key.ClaimType}' with value '{duplicatePairInRequest.Key.ClaimValue}' is listed more than once.");

        foreach (var claim in claims)
        {
            if (await DbContext.RoleClaims.AnyAsync(rc => rc.RoleId == role.Id && rc.ClaimType == claim.ClaimType && rc.ClaimValue == claim.ClaimValue, cancellationToken))
                throw new BadRequestException().WithData("Reason", $"The role already has the claim '{claim.ClaimType}' with value '{claim.ClaimValue}'.");
        }

        foreach (var claim in claims)
        {
            var result = await roleManager.AddClaimAsync(role, new(claim.ClaimType!, claim.ClaimValue!));

            if (result.Succeeded is false)
                throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());
        }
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
            var existing = await (ClaimGrantRules.IsSingleValued(claim.ClaimType)
                ? DbContext.RoleClaims.Where(rc => rc.RoleId == role.Id && rc.ClaimType == claim.ClaimType)
                : DbContext.RoleClaims.Where(rc => rc.RoleId == role.Id && rc.ClaimType == claim.ClaimType && rc.ClaimValue == claim.ClaimValue)).ToListAsync(cancellationToken);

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
            var result = await roleManager.RemoveClaimAsync(role, new(claim.ClaimType!, claim.ClaimValue!));

            if (result.Succeeded is false)
                throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());
        }
    }

    [HttpPost]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task ToggleUserRole(UserRoleDto dto, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(dto.UserId.ToString())
            ?? throw new ResourceNotFoundException().WithData("Reason", "User not found.");

        var role = await GetRoleById(dto.RoleId, cancellationToken);

        var isGlobalAdminRole = role.Name == AppRoles.GlobalAdmin;
        var isGlobalAdminUser = User.IsInRole(AppRoles.GlobalAdmin);

        if (isGlobalAdminRole && isGlobalAdminUser is false)
            throw new UnauthorizedException();

        //#if (multitenant == true)
        // Non Global admins may only toggle roles on users of the current tenant that have accepted their invitation.
        if (User.HasFeature(AppFeatures.Management.Tenant_Manage_Global) is false)
        {
            var tenantId = User.GetTenantId();

            if (await DbContext.TenantMemberships.AnyAsync(tm => tm.UserId == user.Id && tm.TenantId == tenantId && tm.AcceptedOn != null, cancellationToken) is false)
                throw new ResourceNotFoundException().WithData("Reason", "User not found in the current tenant.");
        }

        // userManager.AddToRoleAsync/RemoveFromRoleAsync find the role by its name which is not unique under multi-tenant
        // (each tenant has its own t-admin role for example), so the UserRoles are managed directly here.
        var userRole = await DbContext.UserRoles.FirstOrDefaultAsync(ur => ur.UserId == user.Id && ur.RoleId == role.Id, cancellationToken);

        if (userRole is not null)
        {
            if (isGlobalAdminRole)
            {
                var otherGlobalAdminsCount = await userManager.Users.CountAsync(u => u.Roles.Any(r => r.RoleId == role.Id) && u.Id != user.Id && u.DisabledOn == null, cancellationToken);

                if (otherGlobalAdminsCount == 0)
                    throw new BadRequestException(Localizer[nameof(AppStrings.UserCantUnassignAllGlobalAdminsErrorMessage)]);
            }

            if (role.Name == AppRoles.TenantAdmin)
                await DbContext.EnsureTenantKeepsAnAdmin(role.TenantId!.Value, user.Id, User, cancellationToken);

            DbContext.UserRoles.Remove(userRole);
        }
        else
        {
            await EnsureCallerCanGrantRole(role, cancellationToken);

            await DbContext.UserRoles.AddAsync(new() { UserId = user.Id, RoleId = role.Id, TenantId = role.TenantId }, cancellationToken);
        }

        await DbContext.SaveChangesAsync(cancellationToken);
        //#endif
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        //#if (multitenant != true)
        if (await userManager.IsInRoleAsync(user, role.Name!))
        {
            if (isGlobalAdminRole)
            {
                var otherGlobalAdminsCount = await userManager.Users.CountAsync(u => u.Roles.Any(r => r.RoleId == role.Id) && u.Id != user.Id && u.DisabledOn == null, cancellationToken);

                if (otherGlobalAdminsCount == 0)
                    throw new BadRequestException(Localizer[nameof(AppStrings.UserCantUnassignAllGlobalAdminsErrorMessage)]);
            }
            var result = await userManager.RemoveFromRoleAsync(user, role.Name!);
            if (result.Succeeded is false)
                throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());
        }
        else
        {
            await EnsureCallerCanGrantRole(role, cancellationToken);

            var result = await userManager.AddToRoleAsync(user, role.Name!);
            if (result.Succeeded is false)
                throw new ResourceValidationException(result.Errors.Select(e => new LocalizedString(e.Code, e.Description)).ToArray());
        }
        //#endif
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
    }

    [HttpPost("{roleId}")]
    [Authorize(Policy = AppFeatures.Management.Roles_Manage)]
    public async Task RemoveAllUsersFromRole(Guid roleId, CancellationToken cancellationToken)
    {
        var role = await GetRoleById(roleId, cancellationToken);

        // Emptying any other role - including members - is a legitimate bulk operation. g-admin is not: this
        // deletes every assignment at once, so it always removes the LAST global admin, which is exactly what
        // ToggleUserRole refuses to do one row at a time. Afterwards nobody can grant g-admin back either, because
        // doing so itself requires being a global admin - so the deployment is locked out with no in-app way back.
        if (role.Name == AppRoles.GlobalAdmin)
        {
            if (User.IsInRole(AppRoles.GlobalAdmin) is false)
                throw new UnauthorizedException();

            throw new BadRequestException(Localizer[nameof(AppStrings.UserCantUnassignAllGlobalAdminsErrorMessage)]);
        }

        //#if (multitenant == true)
        if (role.Name == AppRoles.TenantAdmin && User.IsInRole(AppRoles.GlobalAdmin) is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.TenantNeedsAnAdminErrorMessage)]);
        //#endif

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

    /// <summary>Joining a role hands over everything it grants, so the caller must be able to grant each of its claims and the features and quotas its name implies.</summary>
    private async Task EnsureCallerCanGrantRole(Role role, CancellationToken cancellationToken)
    {
        var roleClaims = await DbContext.RoleClaims
            .Where(rc => rc.RoleId == role.Id)
            .Select(rc => new ClaimDto { ClaimType = rc.ClaimType, ClaimValue = rc.ClaimValue })
            .ToListAsync(cancellationToken);

        await claimGrantRules.EnsureCallerCanGrant(User, claimGrantRules.ImpliedBy(role.Name, roleClaims), cancellationToken);
    }
}
