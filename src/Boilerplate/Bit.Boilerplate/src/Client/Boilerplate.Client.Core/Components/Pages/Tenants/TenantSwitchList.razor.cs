using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

public partial class TenantSwitchList
{
    /// <summary>From how many tenants on the list gets a search.</summary>
    private const int SearchFrom = 8;

    private string? searchText;
    private Guid? switchingTenantId;
    private TenantDto[] closed = [];
    private TenantDto[] disabledIn = [];
    private TenantDto[] invitations = [];
    private TenantDto[] switchTargets = [];


    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    [Parameter] public IReadOnlyList<TenantDto> Tenants { get; set; } = [];

    /// <summary>A global admin is listed every active tenant and enters any of them, so none of them is an invitation to her or keeps her out.</summary>
    [Parameter] public bool IsGlobalAdmin { get; set; }

    /// <summary>The tenant the session is in, which the list leaves out.</summary>
    [Parameter] public Guid? CurrentTenantId { get; set; }

    [Parameter] public EventCallback<TenantDto> OnSwitch { get; set; }


    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        closed = [.. Tenants.Where(IsClosed)];
        disabledIn = [.. Tenants.Where(IsDisabledIn)];
        invitations = [.. Tenants.Where(IsPendingInvitation)];
        switchTargets = [.. Tenants.Where(tenant => tenant.Id != CurrentTenantId && IsClosed(tenant) is false && IsPendingInvitation(tenant) is false && IsDisabledIn(tenant) is false)];
    }

    private IEnumerable<TenantDto> FoundTargets => string.IsNullOrWhiteSpace(searchText)
        ? switchTargets
        : switchTargets.Where(tenant => Has(tenant.Title) || Has(tenant.Name));

    private bool Has(string? text) => text?.Contains(searchText!.Trim(), StringComparison.CurrentCultureIgnoreCase) is true;

    private static bool IsClosed(TenantDto tenant) => tenant.DeletionOn is not null;

    private bool IsDisabledIn(TenantDto tenant) => IsGlobalAdmin is false && tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Disabled;

    private bool IsPendingInvitation(TenantDto tenant) => IsGlobalAdmin is false && tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Invited;

    private bool IsSwitching(TenantDto tenant) => switchingTenantId == tenant.Id;

    private bool IsWaiting(TenantDto tenant) => switchingTenantId is not null && switchingTenantId != tenant.Id;

    private static string? GetDisplayName(TenantDto tenant) => string.IsNullOrWhiteSpace(tenant.Title) ? tenant.Name : tenant.Title;

    private async Task SwitchTo(TenantDto tenant)
    {
        if (switchingTenantId is not null) return;

        switchingTenantId = tenant.Id;

        try
        {
            await OnSwitch.InvokeAsync(tenant);
        }
        finally
        {
            switchingTenantId = null;
        }
    }
}
