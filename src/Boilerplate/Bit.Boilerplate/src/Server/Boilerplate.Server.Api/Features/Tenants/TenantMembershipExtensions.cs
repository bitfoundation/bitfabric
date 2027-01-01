namespace Boilerplate.Server.Api.Features.Tenants;

public static class TenantMembershipExtensions
{
    extension(IQueryable<TenantMembership> memberships)
    {
        /// <summary>
        /// The tenants the memberships let their user enter without asking for one, best first: the one they were in last, then the
        /// one accepted first. An invitation is only accepted by switching into it.
        /// </summary>
        public IQueryable<Guid?> SelectTenantToEnter()
        {
            return memberships
                .Where(tm => tm.AcceptedOn != null && tm.DisabledOn == null && tm.Tenant!.IsActive)
                .OrderBy(tm => tm.LastUsedOn == null) // The databases disagree on where nulls go.
                .ThenByDescending(tm => tm.LastUsedOn)
                .ThenBy(tm => tm.AcceptedOn)
                .Select(tm => (Guid?)tm.TenantId);
        }
    }

    extension(AppDbContext dbContext)
    {
        /// <summary>The tenant's admins who can act: joined and not disabled.</summary>
        public IQueryable<User> AdminsOf(Guid tenantId)
        {
            return dbContext.Users.Where(user => user.DisabledOn == null
                && user.Roles.Any(ur => ur.TenantId == tenantId && ur.Role!.Name == AppRoles.TenantAdmin)
                && user.TenantMemberships.Any(tm => tm.TenantId == tenantId && tm.AcceptedOn != null && tm.DisabledOn == null));
        }

        /// <summary>
        /// Refuses to take the tenant's last admin who can act (joined and not disabled) away, unless a global admin asks. Call it
        /// before the change, and save both together.
        /// </summary>
        public async Task EnsureTenantKeepsAnAdmin(Guid tenantId, Guid userId, ClaimsPrincipal caller, CancellationToken cancellationToken)
        {
            if (caller.IsInRole(AppRoles.GlobalAdmin))
                return;

            var adminRole = await dbContext.Roles.FirstAsync(role => role.TenantId == tenantId && role.Name == AppRoles.TenantAdmin, cancellationToken);

            var adminIds = await dbContext.AdminsOf(tenantId).Select(user => user.Id).ToListAsync(cancellationToken);

            if (adminIds.Contains(userId) is false)
                return;

            if (adminIds.Count == 1)
                throw new BadRequestException(nameof(AppStrings.TenantNeedsAnAdminErrorMessage));

            // The group's concurrency token: of two admins who leave at the same moment, the second one's save is refused.
            adminRole.ConcurrencyStamp = Guid.NewGuid().ToString();
        }
    }
}
