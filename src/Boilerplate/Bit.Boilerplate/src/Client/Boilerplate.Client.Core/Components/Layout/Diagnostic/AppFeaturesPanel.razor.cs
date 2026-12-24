//+:cnd:noEmit
using System.Reflection;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Layout.Diagnostic;

/// <summary>
/// The Features tab in bit BevTools (<see cref="AppBevTools.FeaturesPanelId"/>): each switch of <see cref="FeatureSwitches"/>
/// and each of <see cref="AppFeatures"/>, and whether it is on for this user now, read again whenever the sign-in changes.
/// A plain component of the app that names no Bit.BevTools type, so it may be public here while Bit.BevTools.wasm is lazily
/// loaded (See <see cref="AppBevTools"/>).
/// </summary>
public partial class AppFeaturesPanel
{
    //#if (multitenant == true)
    [CascadingParameter] public TenantProfileDto? TenantProfile { get; set; }

    //#endif
    private Item[] switches = [];
    private Group[] groups = [];

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        var user = (await AuthenticationStateTask).User;
        var current = FeatureSwitches;
        //#if (multitenant == true)
        current = TenantProfile?.FeatureSwitches ?? current;
        //#endif

        switches = [.. typeof(FeatureSwitches).GetProperties()
            .Select(property => (Property: property, Setting: property.GetCustomAttribute<EditableSettingAttribute>()))
            .Where(s => s.Setting is not null)
            .Select(s =>
            {
                var (value, isOn) = s.Property.GetValue(current) switch
                {
                    FeatureAccess access => (access.ToString(), access.Allows(user)),
                    bool on => (on ? "On" : "Off", on),
                    var other => throw new NotSupportedException($"{s.Property.Name} is {other?.GetType().Name}: a feature switch is a bool or a {nameof(FeatureAccess)}.")
                };

                return new Item(Localizer[s.Setting!.Name], $"{nameof(SharedSettings.FeatureSwitches)}:{s.Property.Name}", value, isOn);
            })];

        groups = [.. AppFeatures.GetGlobalAdminFeatures()
            .GroupBy(f => f.Group)
            .Select(g => new Group(Localizer[AppFeatures.GetGroupNameKey(g.Key)], [.. g.Select(f =>
                new Item(g.Key.GetField(f.Name)!.GetCustomAttribute<DisplayAttribute>()?.Name is { } name ? Localizer[name] : f.Name, f.Name, f.Value, user.HasFeature(f.Value)))]))];
    }

    private static BitColor ColorOf(bool isOn) => isOn ? BitColor.Success : BitColor.SecondaryForeground;

    private record Item(string Name, string Key, string Value, bool IsOn);

    private record Group(string Name, Item[] Features);
}
