namespace Boilerplate.Client.Core.Components.Pages.Management;

/// <summary>
/// The Features tab of a user group and of a user: every feature the admin holds, searchable, granted or revoked one
/// at a time or a group at a time. On a user, the features their groups give show as granted, with the groups' names.
/// </summary>
public partial class FeaturesEditor
{
    /// <summary>The features granted here, as claims.</summary>
    [Parameter] public IReadOnlyList<ClaimDto> Claims { get; set; } = [];

    /// <summary>What the user's groups give them, on a user's tab.</summary>
    [Parameter] public IReadOnlyList<UserGroupClaimDto>? GroupClaims { get; set; }

    [Parameter] public bool Disabled { get; set; }

    [Parameter] public string? Hint { get; set; }

    [Parameter] public EventCallback<List<ClaimDto>> OnGrant { get; set; }

    [Parameter] public EventCallback<List<ClaimDto>> OnRevoke { get; set; }


    private string? searchText;
    private List<FeatureGroup> groups = [];
    private string[] featuresAdminLacks = [];
    private readonly HashSet<string> collapsedGroups = [];


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        // Only the features the admin holds, since those are all they may grant.
        var user = (await AuthenticationStateTask).User;

        featuresAdminLacks = [.. AppFeatures.GetGlobalAdminFeatures().Select(f => f.Value).Where(f => user.HasFeature(f) is false)];

        groups = [.. AppFeatures.GetGlobalAdminFeatures()
                                .Where(f => user.HasFeature(f.Value))
                                .GroupBy(f => f.Group)
                                .Select(g => new FeatureGroup(g.Key.Name,
                                                              Localizer[AppFeatures.GetGroupNameKey(g.Key)].Value,
                                                              [.. g.Select(f =>
                                                              {
                                                                  var display = f.Group.GetField(f.Name)!.GetCustomAttribute<DisplayAttribute>();
                                                                  return new Feature(f.Value,
                                                                                     f.Name,
                                                                                     display?.Name is { } name ? Localizer[name].Value : f.Name,
                                                                                     display?.Description is { } description ? Localizer[description].Value : null);
                                                              })]))];
    }

    private IEnumerable<(FeatureGroup Group, Feature[] Features)> VisibleGroups()
    {
        var text = searchText?.Trim();

        foreach (var group in groups)
        {
            Feature[] features = string.IsNullOrEmpty(text) || group.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                ? group.Features
                : [.. group.Features.Where(f => f.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                                                 || f.Description?.Contains(text, StringComparison.CurrentCultureIgnoreCase) is true
                                                 || f.Key.Contains(text, StringComparison.OrdinalIgnoreCase))];

            if (features.Length > 0)
                yield return (group, features);
        }
    }

    private void Search(string? text)
    {
        searchText = text;

        // A match inside a collapsed group would stay out of sight.
        collapsedGroups.Clear();
    }

    private void SetExpanded(FeatureGroup group, bool expanded)
    {
        if (expanded)
            collapsedGroups.Remove(group.Key);
        else
            collapsedGroups.Add(group.Key);
    }

    private bool HasOwn(Feature feature) => Claims.Any(c => c.ClaimType == AppClaimTypes.FEATURES && c.ClaimValue == feature.Value);

    private string[] GivingGroups(Feature feature)
    {
        return [.. (GroupClaims ?? []).Where(c => c.ClaimType == AppClaimTypes.FEATURES && c.ClaimValue == feature.Value)
                                      .Select(c => c.RoleName!)
                                      .Distinct()];
    }

    /// <summary>The names of the granted features that do all this one does (See AppFeatures.GetIncludingFeatures).</summary>
    private string[] IncludingFeatures(Feature feature)
    {
        return [.. AppFeatures.GetIncludingFeatures(feature.Value).Where(IsGiven).Select(NameOf)];
    }

    private string NameOf(string feature) => Localizer[AppFeatures.GetNameKey(feature) ?? feature];

    private bool IsGiven(string feature)
    {
        return Claims.Any(c => c.ClaimType == AppClaimTypes.FEATURES && c.ClaimValue == feature)
            || GroupClaims?.Any(c => c.ClaimType == AppClaimTypes.FEATURES && c.ClaimValue == feature) is true;
    }

    private bool IsGranted(Feature feature) => IsGiven(feature.Value) || AppFeatures.GetIncludingFeatures(feature.Value).Any(IsGiven);

    /// <summary>The names of the granted features left out of the list, since the admin can't change what they lack themselves.</summary>
    private string[] HiddenFeatures() => [.. featuresAdminLacks.Where(IsGiven).Select(NameOf)];

    private int GrantedCount() => groups.SelectMany(g => g.Features).Count(IsGranted);

    private int FeaturesCount() => groups.Sum(g => g.Features.Length);

    private async Task SetFeature(Feature feature, bool granted)
    {
        if (granted == HasOwn(feature)) return;

        List<ClaimDto> claims = [new() { ClaimType = AppClaimTypes.FEATURES, ClaimValue = feature.Value }];

        await (granted ? OnGrant : OnRevoke).InvokeAsync(claims);
    }

    private async Task SetGroup(Feature[] features, bool granted)
    {
        List<ClaimDto> claims = [.. features.Where(f => granted ? IsGranted(f) is false : HasOwn(f))
                                            .Select(f => new ClaimDto { ClaimType = AppClaimTypes.FEATURES, ClaimValue = f.Value })];

        if (claims.Count == 0) return;

        await (granted ? OnGrant : OnRevoke).InvokeAsync(claims);
    }

    private record FeatureGroup(string Key, string Name, Feature[] Features);

    /// <summary>A feature, with its field's name as Key, such as Roles_Manage, which a developer searches by.</summary>
    private record Feature(string Value, string Key, string Name, string? Description);
}
