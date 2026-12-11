namespace Boilerplate.Client.Core.Components.Pages.Management;

/// <summary>
/// The Quota tab of a user group and of a user: one number per quota, blank for the app-wide default, or no limit where
/// the quota has one. On a user, what their groups give shows under each.
/// </summary>
public partial class QuotasEditor
{
    [AutoInject] private SharedSettings sharedSettings = default!;

    /// <summary>The quotas set here, as claims.</summary>
    [Parameter] public IReadOnlyList<ClaimDto> Claims { get; set; } = [];

    /// <summary>What the user's groups give them, on a user's tab.</summary>
    [Parameter] public IReadOnlyList<UserGroupClaimDto>? GroupClaims { get; set; }

    /// <summary>The app-wide default of each quota (See IRoleManagementController.GetQuotaDefaults).</summary>
    [Parameter] public IReadOnlyList<ClaimDto> Defaults { get; set; } = [];

    [Parameter] public bool Disabled { get; set; }

    [Parameter] public string? Hint { get; set; }

    [Parameter] public EventCallback<List<ClaimDto>> OnAdd { get; set; }

    [Parameter] public EventCallback<List<ClaimDto>> OnUpdate { get; set; }

    [Parameter] public EventCallback<List<ClaimDto>> OnDelete { get; set; }


    private AppQuota[] quotas = [];
    private readonly Dictionary<string, QuotaInput> inputs = [];
    private IReadOnlyList<ClaimDto>? inputsClaims;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        var user = (await AuthenticationStateTask).User;

        quotas = [.. AppQuotas.All.Where(q => q.RequiredFeature is null || user.HasFeature(q.RequiredFeature))];
    }

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        // The fields follow what is stored whenever another group or user is loaded, and keep what is typed meanwhile.
        if (ReferenceEquals(inputsClaims, Claims)) return;

        inputsClaims = Claims;

        foreach (var quota in AppQuotas.All)
        {
            var stored = Stored(quota);
            inputs[quota.ClaimType] = new() { Value = stored is AppQuotas.UNLIMITED ? null : stored, Unlimited = stored is AppQuotas.UNLIMITED };
        }
    }

    private int? Stored(AppQuota quota)
    {
        var value = Claims.FirstOrDefault(c => c.ClaimType == quota.ClaimType)?.ClaimValue;

        return int.TryParse(value, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    private int? Entered(AppQuota quota)
    {
        var input = inputs[quota.ClaimType];

        return input.Unlimited ? AppQuotas.UNLIMITED : input.Value;
    }

    private bool IsChanged(AppQuota quota) => Entered(quota) != Stored(quota);

    private string? Default(AppQuota quota) => Defaults.FirstOrDefault(d => d.ClaimType == quota.ClaimType)?.ClaimValue;

    private string ShowValue(AppQuota quota, int value)
    {
        return value is AppQuotas.UNLIMITED && quota.AllowsUnlimited ? Localizer[nameof(AppStrings.QuotaNoLimit)] : value.ToString(CultureInfo.CurrentCulture);
    }

    /// <summary>The highest value the user's groups give, with the groups that give it.</summary>
    private (int Value, string[] RoleNames)? FromGroups(AppQuota quota)
    {
        var values = (GroupClaims ?? []).Where(c => c.ClaimType == quota.ClaimType)
                                        .Select(c => (RoleName: c.RoleName!, Value: int.TryParse(c.ClaimValue, CultureInfo.InvariantCulture, out var v) ? v : (int?)null))
                                        .Where(c => c.Value is not null)
                                        .ToArray();

        if (values.Length == 0) return null;

        var best = quota.AllowsUnlimited && values.Any(v => v.Value is AppQuotas.UNLIMITED) ? AppQuotas.UNLIMITED : values.Max(v => v.Value!.Value);

        return (best, [.. values.Where(v => v.Value == best).Select(v => v.RoleName).Distinct()]);
    }

    private async Task Save(AppQuota quota)
    {
        var entered = Entered(quota);
        var stored = Stored(quota);

        if (entered == stored) return;

        if (entered is null)
        {
            await OnDelete.InvokeAsync([new() { ClaimType = quota.ClaimType, ClaimValue = stored!.Value.ToString(CultureInfo.InvariantCulture) }]);
            return;
        }

        List<ClaimDto> claims = [new() { ClaimType = quota.ClaimType, ClaimValue = entered.Value.ToString(CultureInfo.InvariantCulture) }];

        await (stored is null ? OnAdd : OnUpdate).InvokeAsync(claims);
    }

    private class QuotaInput
    {
        public int? Value { get; set; }

        public bool Unlimited { get; set; }
    }
}
