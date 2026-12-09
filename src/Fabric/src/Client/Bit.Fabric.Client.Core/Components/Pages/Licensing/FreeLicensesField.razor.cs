using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Shared.Features.Licensing.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Licensing;

/// <summary>
/// The number of projects an account gets a free license for, which a global admin changes on the Users page
/// (bitfabric-internal/specs/product.md, Some accounts get more free licenses). Empty is the default every account gets.
/// </summary>
public partial class FreeLicensesField
{
    [AutoInject] private IFreeLicenseController freeLicenseController = default!;

    [Parameter, EditorRequired] public Guid UserId { get; set; }

    private FreeLicensesDto? licenses;
    private int? value;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        licenses = await freeLicenseController.Get(UserId, CurrentCancellationToken);
        value = licenses.Licenses;
    }

    private async Task Save()
    {
        licenses = await freeLicenseController.Set(new() { UserId = UserId, Licenses = value, Version = licenses!.Version }, CurrentCancellationToken);
        value = licenses.Licenses;
    }
}
