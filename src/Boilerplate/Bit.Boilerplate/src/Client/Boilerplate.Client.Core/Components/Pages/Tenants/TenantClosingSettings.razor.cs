using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

/// <summary>Closes the current tenant, for whoever may (See <see cref="TenantDto.ClosingDays"/>).</summary>
public partial class TenantClosingSettings
{
    private CloseTenantModal modalRef = default!;

    [Parameter, EditorRequired] public TenantDto Tenant { get; set; } = default!;

    private async Task OnClosed(TenantDto closed)
    {
        SnackBarService.Success(Localizer[nameof(AppStrings.TenantIsClosedMessage), closed.DisplayName!, TimeZoneService.ToLocalTime(closed.DeletionOn!.Value).ToString("D", CultureInfo.CurrentCulture)]);

        NavigationManager.NavigateTo(PageUrls.ManageMyTenants);

        // The server moved this session to the user's next tenant, or to none, which the token learns by a refresh.
        await AuthManager.RefreshToken(requestedBy: "CloseTenant");
    }
}
