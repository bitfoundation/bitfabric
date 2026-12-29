using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

public partial class TenantInvitations
{
    [AutoInject] private ITenantController tenantController = default!;

    private Guid? takingBackUserId;
    private List<TenantInvitationDto> invitations = [];

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await Load();
    }

    public async Task Load()
    {
        invitations = await tenantController.GetInvitations(CurrentCancellationToken);

        StateHasChanged();
    }

    private async Task TakeBack(TenantInvitationDto invitation)
    {
        if (takingBackUserId is not null) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        takingBackUserId = invitation.UserId;

        try
        {
            await tenantController.TakeInvitationBack(invitation.UserId, CurrentCancellationToken);
        }
        catch (KnownException exp)
        {
            SnackBarService.Error(exp.Message);
        }
        finally
        {
            takingBackUserId = null;
        }

        await Load();
    }
}
