using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

/// <summary>Invites someone into the current tenant, and lists its open invitations to send again or take back.</summary>
public partial class TenantInvitations
{
    [AutoInject] private ITenantController tenantController = default!;

    private bool isInviting;
    private InviteUserToTenantRequestDto request = new();
    private AppDataAnnotationsValidator validatorRef = default!;
    private List<TenantInvitationDto> invitations = [];

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await Load();
    }

    private async Task Load()
    {
        invitations = await tenantController.GetInvitations(CurrentCancellationToken);
    }

    private async Task InviteUser()
    {
        if (isInviting) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        isInviting = true;

        try
        {
            await Send(request);

            request = new();
        }
        catch (ResourceValidationException e)
        {
            validatorRef.DisplayErrors(e);
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }
        finally
        {
            isInviting = false;
        }
    }

    private async Task SendAgain(string invitedAs)
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        try
        {
            await Send(invitedAs.Contains('@') ? new() { Email = invitedAs } : new() { PhoneNumber = invitedAs });
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }
    }

    private async Task Send(InviteUserToTenantRequestDto invitation)
    {
        await tenantController.InviteUser(invitation, CurrentCancellationToken);

        SnackBarService.Success(Localizer[nameof(AppStrings.UserInvitedSuccessfullyMessage)]);

        await Load();
    }

    private async Task TakeBack(TenantInvitationDto invitation)
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        try
        {
            await tenantController.TakeInvitationBack(invitation.UserId, CurrentCancellationToken);
        }
        catch (KnownException e)
        {
            SnackBarService.Error(e.Message);
        }

        await Load();
    }
}
