namespace Boilerplate.Client.Core.Components.Pages.Management;

/// <summary>
/// Read-only examples of what the Quota tab of the user groups and users pages and the App settings page can hold, for whoever
/// builds on this project to see. Delete the rows of <see cref="examples"/> to take them away: a kind with no rows shows nothing.
/// </summary>
public partial class CapabilityExamples
{
    [Parameter, EditorRequired] public CapabilityExampleKind Kind { get; set; }


    private static readonly CapabilityExample[] examples =
    [
        new(CapabilityExampleKind.Quotas, nameof(AppStrings.ExampleQuotaProjects), nameof(AppStrings.ExampleQuotaProjectsDescription), 5),
        new(CapabilityExampleKind.Quotas, nameof(AppStrings.ExampleQuotaStorage), nameof(AppStrings.ExampleQuotaStorageDescription), 500),
        new(CapabilityExampleKind.Quotas, nameof(AppStrings.ExampleQuotaMessages), nameof(AppStrings.ExampleQuotaMessagesDescription), 1000),

        new(CapabilityExampleKind.Settings, nameof(AppStrings.ExampleSettingMaintenanceBanner), nameof(AppStrings.ExampleSettingMaintenanceBannerDescription), nameof(AppStrings.ExampleSettingMaintenanceBannerValue)),
        new(CapabilityExampleKind.Settings, nameof(AppStrings.ExampleSettingSupportEmail), nameof(AppStrings.ExampleSettingSupportEmailDescription), "support@yourapp.com"),
        new(CapabilityExampleKind.Settings, nameof(AppStrings.ExampleSettingFreeTrialDays), nameof(AppStrings.ExampleSettingFreeTrialDaysDescription), 14),

        new(CapabilityExampleKind.Switches, nameof(AppStrings.ExampleSwitchNewDashboard), nameof(AppStrings.ExampleSwitchNewDashboardDescription), FeatureAccess.SignedIn),
        new(CapabilityExampleKind.Switches, nameof(AppStrings.ExampleSwitchGuestCheckout), nameof(AppStrings.ExampleSwitchGuestCheckoutDescription), true),
        new(CapabilityExampleKind.Switches, nameof(AppStrings.ExampleSwitchReferralProgram), nameof(AppStrings.ExampleSwitchReferralProgramDescription), false)
    ];

    private CapabilityExample[] shown = [];


    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        shown = [.. examples.Where(example => example.Kind == Kind)];
    }

    private string Note => Kind switch
    {
        CapabilityExampleKind.Quotas => nameof(AppStrings.CapabilityExamplesQuotasNote),
        CapabilityExampleKind.Settings => nameof(AppStrings.CapabilityExamplesSettingsNote),
        _ => nameof(AppStrings.CapabilityExamplesSwitchesNote)
    };

    private List<BitDropdownItem<string>> AccessItems(FeatureAccess access) =>
    [
        new()
        {
            Value = access.ToString(),
            Text = Localizer[access switch
            {
                FeatureAccess.Off => nameof(AppStrings.FeatureAccessOff),
                FeatureAccess.SignedIn => nameof(AppStrings.FeatureAccessSignedIn),
                _ => nameof(AppStrings.FeatureAccessEveryone)
            }]
        }
    ];
}

public enum CapabilityExampleKind
{
    Quotas,
    Settings,
    Switches
}

/// <param name="Value">An int, a bool, a <see cref="FeatureAccess"/>, or a text: an <see cref="AppStrings"/> key, else shown as it is.</param>
public record CapabilityExample(CapabilityExampleKind Kind, string Name, string Description, object Value);
