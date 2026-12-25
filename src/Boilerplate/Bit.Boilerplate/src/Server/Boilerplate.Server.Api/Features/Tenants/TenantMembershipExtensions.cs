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
}
