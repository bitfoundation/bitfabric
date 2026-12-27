using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

public partial class TenantFields
{
    [Parameter, EditorRequired] public TenantDto Tenant { get; set; } = default!;

    /// <summary>The domain the tenant has already, if it has one.</summary>
    [Parameter] public string? SavedDomain { get; set; }
}
