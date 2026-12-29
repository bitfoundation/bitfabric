using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

public partial class TenantAddressChangeDialog
{
    private string? message;
    private BitDialog dialogRef = default!;

    /// <summary>Whether to save <paramref name="changed"/>: asked only when an address that works now would stop.</summary>
    public async Task<bool> Confirm(TenantDto saved, TenantDto changed)
    {
        List<string> stopping = [];
        if (saved.Name != changed.Name)
        {
            stopping.Add(Localizer[nameof(AppStrings.TenantNameChangeMessage), saved.Name!]);
        }
        if (saved.DomainVerifiedOn is not null && string.Equals(saved.Domain, changed.Domain?.Trim(), StringComparison.OrdinalIgnoreCase) is false)
        {
            stopping.Add(Localizer[nameof(AppStrings.TenantDomainChangeMessage), saved.Domain!]);
        }

        if (stopping.Count is 0) return true;

        message = string.Join(' ', stopping);
        StateHasChanged();

        return await dialogRef.Show() is BitDialogResult.Ok;
    }
}
