using System.Text.Json;
using Bit.Fabric.Shared.Features.Identity;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Shared.Features.Tenants.Dtos;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Tenants.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;

/// <summary>
/// The stand-in for the app's <see cref="ITenantController"/>: for the projects page's first step, creating a team, whose new
/// team has no project yet and which the page's host shows; the app would then switch into it with a new token, which the
/// Workbench has no server to issue, so the call ends when the host replaces the page. The license page, which creates one
/// too, goes on with the new team. For the My tenants and App settings pages, the team of <see cref="WorkbenchTenants"/> the
/// view is in, changed and invited to without sending anything.
/// </summary>
public sealed class WorkbenchTenantController(IMonitoringSampleScenario scenario, MonitoringSampleWorld world, AuthenticationStateProvider authenticationStateProvider, WorkbenchTenants tenants)
    : MonitoringSampleController(scenario, world, authenticationStateProvider), ITenantController
{
    public async Task<TenantDto> Create(TenantDto request, CancellationToken cancellationToken)
    {
        await Scenario.Save(cancellationToken);

        if (World.CreateTeam(request.Title))
        {
            // The page that asked is replaced by the new team's, which cancels this.
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        return new() { Id = Guid.NewGuid(), Name = request.Name, Title = request.Title };
    }

    public Task<TenantDto?> GetCurrentTenant(CancellationToken cancellationToken)
    {
        var current = Copy(tenants.Current);
        current.ClosingDays = WorkbenchTenants.ClosingDays;
        return Task.FromResult<TenantDto?>(current);
    }

    /// <summary>The sample teams narrow no feature.</summary>
    public Task<TenantProfileDto> GetProfile(CancellationToken cancellationToken)
        => Task.FromResult(new TenantProfileDto { Id = tenants.Current.Id });

    public async Task<TenantDto> Update(TenantDto request, CancellationToken cancellationToken)
    {
        await Scenario.Save(cancellationToken);

        var updated = Copy(request);
        updated.Version++;
        tenants.Replace(updated);

        return Copy(updated);
    }

    public Task<TenantDto> Close(CloseTenantRequestDto request, CancellationToken cancellationToken) => Save(() => Copy(tenants.Close(request.Id)), cancellationToken);

    public Task<TenantDto> OpenAgain(Guid id, CancellationToken cancellationToken) => Save(() => Copy(tenants.OpenAgain(id)), cancellationToken);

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

/// <summary>
/// The stand-in for the app's <see cref="IPushNotificationService"/>: the view's device allows notifications, unless its
/// host says the browser blocks them, and subscribing goes nowhere.
/// </summary>
public sealed class WorkbenchPushNotificationService : IPushNotificationService
{
    /// <summary>The browser blocks bit Fabric's notifications on this device.</summary>
    public bool IsBlocked { get; set; }

    public string? Token { get; set; }

    public Task<bool> IsAvailable(CancellationToken cancellationToken) => Task.FromResult(IsBlocked is false);

    public Task RequestPermission(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<Bit.Fabric.Shared.Features.PushNotification.PushNotificationSubscriptionDto?> GetSubscription(CancellationToken cancellationToken)
        => Task.FromResult<Bit.Fabric.Shared.Features.PushNotification.PushNotificationSubscriptionDto?>(IsBlocked ? null : new() { Endpoint = "https://push.example/sample", P256dh = "sample", Auth = "sample" });

    public Task Subscribe(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task Unsubscribe(CancellationToken cancellationToken) => Task.CompletedTask;
}
