using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>
/// The stand-in for the app's <see cref="ITenantController"/>, on the view's <see cref="WorkbenchTenants"/>, which the My
/// tenants page creates and invites through and App settings changes the current tenant through. An invitation sends nothing.
/// </summary>
public sealed class WorkbenchTenantController(WorkbenchScenarioState scenarioState, WorkbenchTenants tenants)
    : WorkbenchStandIn(scenarioState, "tenant"), ITenantController
{
    /// <summary>Not a read of a page, so it doesn't follow the view's data state.</summary>
    public Task<TenantDto?> GetCurrentTenant(CancellationToken cancellationToken) => Task.FromResult(Copy(tenants.Current));

    /// <summary>Not a read of a page either.</summary>
    public Task<TenantProfileDto> GetProfile(CancellationToken cancellationToken) => Task.FromResult(tenants.Profile);

    public Task<TenantDto> Create(TenantDto request, CancellationToken cancellationToken)
        => Save(() =>
        {
            var created = Copy(request);
            created.Id = Guid.NewGuid();
            created.CurrentUserMembershipStatus = TenantMembershipStatus.Member;
            created.DomainVerificationToken = string.IsNullOrWhiteSpace(created.Domain) ? null : TenantSamples.VerificationToken;
            created.Version = 1;
            return tenants.Add(created);
        }, cancellationToken);

    public Task<TenantDto> Update(TenantDto request, CancellationToken cancellationToken) => Save(() => tenants.Replace(Copy(request)), cancellationToken);

    public Task<TenantDto> Close(CloseTenantRequestDto request, CancellationToken cancellationToken) => Save(() => tenants.Close(request.Id), cancellationToken);

    public Task<TenantDto> OpenAgain(Guid id, CancellationToken cancellationToken) => Save(() => tenants.OpenAgain(id), cancellationToken);

    public Task<TenantDto> VerifyDomain(CancellationToken cancellationToken) => Save(() => tenants.VerifyDomain(tenants.Current!.Id), cancellationToken);

    public Task InviteUser(InviteUserToTenantRequestDto request, CancellationToken cancellationToken)
        => Save(() =>
        {
            var invitedAs = request.Email ?? request.PhoneNumber;

            if (invitations.Any(invitation => invitation.InvitedAs == invitedAs) is false)
            {
                invitations.Insert(0, new() { UserId = Guid.NewGuid(), InvitedAs = invitedAs, DisplayName = invitedAs });
            }
        }, cancellationToken);

    public Task<List<TenantInvitationDto>> GetInvitations(CancellationToken cancellationToken) => Load("invitations", () => invitations, () => [], cancellationToken);

    public Task TakeInvitationBack(Guid userId, CancellationToken cancellationToken)
        => Save(() => { invitations.RemoveAll(invitation => invitation.UserId == userId); }, cancellationToken);

    private readonly List<TenantInvitationDto> invitations = TenantSamples.Invitations();
}
