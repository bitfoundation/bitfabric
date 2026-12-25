using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Tenants;

public partial class TenantFields
{
    [Parameter, EditorRequired] public TenantDto Tenant { get; set; } = default!;
}
