using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

public partial class TenantAddressSettings
{
    [AutoInject] private ITenantController tenantController = default!;

    [Parameter, EditorRequired] public TenantDto Tenant { get; set; } = default!;

    /// <summary><inheritdoc cref="TenantBrandSettings.OnChanged"/></summary>
    [Parameter] public EventCallback<TenantDto> OnChanged { get; set; }

    private bool isSaving;
    private TenantDto editing = new();
    private AppDataAnnotationsValidator validatorRef = default!;
    private TenantAddressChangeDialog addressChangeDialogRef = default!;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        Tenant.Patch(editing);
    }

    private async Task Save()
    {
        if (isSaving) return;

        if (await addressChangeDialogRef.Confirm(Tenant, editing) is false) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        isSaving = true;

        try
        {
            // The rest as it is stored: the brand may have changed since this form was filled.
            TenantDto request = new();
            Tenant.Patch(request);
            (request.Name, request.Title, request.Domain) = (editing.Name, editing.Title, editing.Domain);

            var updated = await tenantController.Update(request, CurrentCancellationToken);

            updated.Patch(editing);

            await OnChanged.InvokeAsync(updated);

            SnackBarService.Success(Localizer[nameof(AppStrings.TenantSaved)]);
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
            isSaving = false;
        }
    }
}
