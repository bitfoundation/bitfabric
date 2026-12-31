using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

public partial class CloseTenantModal
{
    private bool isOpen;
    private bool isClosing;
    private TenantDto? tenant;
    private CloseTenantRequestDto request = new();
    private AppDataAnnotationsValidator validatorRef = default!;

    [AutoInject] private ITenantController tenantController = default!;

    /// <summary>Passes the tenant that was closed.</summary>
    [Parameter] public EventCallback<TenantDto> OnClosed { get; set; }

    private bool IsNameTyped => string.Equals(request.Name?.Trim(), tenant?.DisplayName, StringComparison.OrdinalIgnoreCase);

    public void Show(TenantDto tenantToClose)
    {
        tenant = tenantToClose;
        request = new() { Id = tenantToClose.Id };
        isOpen = true;
        StateHasChanged();
    }

    private async Task Close()
    {
        if (isClosing || IsNameTyped is false) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        isClosing = true;

        try
        {
            var closed = await tenantController.Close(request, CurrentCancellationToken);

            isOpen = false;

            await OnClosed.InvokeAsync(closed);
        }
        catch (ResourceValidationException exp)
        {
            validatorRef.DisplayErrors(exp);
        }
        catch (KnownException exp)
        {
            SnackBarService.Error(exp.Message);
        }
        finally
        {
            isClosing = false;
        }
    }
}
