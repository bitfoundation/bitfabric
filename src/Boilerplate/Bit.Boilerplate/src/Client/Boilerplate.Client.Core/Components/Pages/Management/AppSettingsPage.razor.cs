//+:cnd:noEmit
using Boilerplate.Shared.Features.AppSettings;
using Boilerplate.Shared.Features.AppSettings.Dtos;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Pages.Management;

/// <summary>
/// The business settings an admin changes without a deployment (See <see cref="AppSettingsCatalog"/>): the server's,
/// from the api, then those of the classes this app runs with, then Server.Web's, which a client doesn't have the
/// classes of (See <see cref="ServerWebCatalogUrl"/>), each once.
/// </summary>
public partial class AppSettingsPage
{
    /// <summary>Where Server.Web lists its own settings, for the clients that don't have its classes.</summary>
    public const string ServerWebCatalogUrl = "/app-settings-catalog";

    //#if (multitenant == true)
    /// <summary>In the address with <see cref="TenantView"/>, it opens the page on the current tenant rather than on the whole app.</summary>
    public const string ViewQueryKey = "view";
    public const string TenantView = "tenant";

    [AutoInject] private ITenantController tenantController = default!;
    //#endif
    [AutoInject] private IConfiguration configuration = default!;
    [AutoInject] private ClientCoreSettings clientCoreSettings = default!;
    [AutoInject] private IAuthorizationService authorizationService = default!;
    [AutoInject] private IAppSettingsController appSettingsController = default!;
    [AutoInject] private ILogger<AppSettingsPage> logger = default!;

    //#if (multitenant == true)
    [SupplyParameterFromQuery(Name = ViewQueryKey)] private string? View { get; set; }

    [CascadingParameter] public TenantDto? CurrentTenant { get; set; }

    //#endif
    private bool isLoading = true;
    private bool loadFailed;
    private bool canManageUserGroups;
    private bool canManageUsers;
    private List<EditableSettingDto> settings = [];
    private List<AppSettingRowDto> rows = [];
    private readonly Dictionary<string, SettingInput> inputs = new(StringComparer.OrdinalIgnoreCase);
    //#if (multitenant == true)
    private bool canChangeWholeApp;
    private bool canManageTenant;
    private bool canManageSettings;

    /// <summary>The current tenant as the server stores it, for whoever may change it.</summary>
    private TenantDto? tenant;

    /// <summary>A global admin switches between the whole app's values and the current tenant's; anyone else sees the tenant's alone.</summary>
    private bool showWholeApp;
    //#endif

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        var user = (await AuthenticationStateTask).User;

        (canManageUserGroups, canManageUsers) = await (authorizationService.IsAuthorized(user, AppFeatures.UserGroupsPage),
            authorizationService.IsAuthorized(user, AppFeatures.Management.Users_View));

        //#if (multitenant == true)
        canManageTenant = user.HasFeature(AppFeatures.Management.Tenant_Manage);
        canManageSettings = user.HasFeature(AppFeatures.Management.AppSettings_Manage);
        canChangeWholeApp = canManageSettings && user.HasFeature(AppFeatures.Management.Tenant_Manage_Global);
        showWholeApp = canChangeWholeApp && View is not TenantView;
        //#endif

        await Load();
    }

    private async Task Load()
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
        {
            (isLoading, loadFailed) = (false, true);
            return;
        }

        isLoading = true;

        try
        {
            //#if (multitenant == true)
            tenant = canManageTenant ? await tenantController.GetCurrentTenant(CurrentCancellationToken) : null;

            //#endif
            var fromServer =
                //#if (multitenant == true)
                canManageSettings is false ? new() :
                //#endif
                await appSettingsController.GetSettings(CurrentCancellationToken);

            List<EditableSettingDto> all = [.. fromServer.Settings];

            //#if (multitenant == true)
            // The settings only Server.Web and the clients read are the whole app's alone, which only global admins see.
            if (canChangeWholeApp)
            {
                //#endif
                all.AddRange(configuration.SavedAppSettings?.Describe(configuration) ?? []);

                // On the server the classes above are Server.Web's own; a client asks Server.Web for its settings.
                if (AppPlatform.IsBlazorHybridOrBrowser)
                {
                    all.AddRange(await GetServerWebSettings());
                }
                //#if (multitenant == true)
            }
            //#endif

            settings = [.. all.DistinctBy(setting => setting.Key, StringComparer.OrdinalIgnoreCase)];
            rows = fromServer.Rows;

            ResetInputs();
            loadFailed = false;
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
        finally
        {
            isLoading = false;
        }
    }

    /// <summary>Server.Web's settings, or none where it doesn't run, such as a Blazor WebAssembly standalone app.</summary>
    private async Task<List<EditableSettingDto>> GetServerWebSettings()
    {
        var webAppUrl = AppPlatform.IsBrowser ? new Uri(NavigationManager.BaseUri) : clientCoreSettings.WebAppUrl ?? AbsoluteServerAddress.GetAddress();

        try
        {
            // A plain client: Server.Web's list needs none of the api's handlers, the access token included.
            using HttpClient httpClient = new() { Timeout = TimeSpan.FromSeconds(10) };

            return await httpClient.GetFromJsonAsync(new Uri(webAppUrl, ServerWebCatalogUrl.TrimStart('/')), JsonSerializerOptions.GetTypeInfo<List<EditableSettingDto>>(), CurrentCancellationToken) ?? [];
        }
        catch (Exception exp) when (exp is HttpRequestException or JsonException or NotSupportedException or TaskCanceledException && CurrentCancellationToken.IsCancellationRequested is false)
        {
            logger.LogInformation(exp, "Server.Web's settings aren't available at {WebAppUrl}.", webAppUrl);
            return [];
        }
    }

    private IEnumerable<AppSettingGroup> ShownGroups()
    {
        return Enum.GetValues<AppSettingGroup>().Where(group => ShownSettings(group).Any()
            //#if (multitenant == true)
            || (group is AppSettingGroup.Brand && ShowsTenant)
            //#endif
            );
    }

    private IEnumerable<EditableSettingDto> ShownSettings(AppSettingGroup group) => settings.Where(setting => setting.Group == group && IsShown(setting));

    private bool IsShown(EditableSettingDto setting)
    {
        //#if (multitenant == true)
        if (IsTenantView && setting.Scope is not AppSettingScope.Tenant)
            return false;

        //#endif
        return true;
    }

    //#if (multitenant == true)
    private bool IsTenantView => showWholeApp is false;

    /// <summary>Whether the page shows the tenant's own brand, name and address, above the settings.</summary>
    private bool ShowsTenant => IsTenantView && tenant is not null;

    private string? TenantName => (tenant ?? CurrentTenant)?.DisplayName;

    private void OnTenantChanged(TenantDto updated)
    {
        updated.ClosingDays = tenant?.ClosingDays; // A change's answer doesn't carry it.
        tenant = updated;

        PubSubService.Publish(ClientAppMessages.TENANT_UPDATED);
    }

    //#endif
    private string SubTitle
    {
        get
        {
            //#if (multitenant == true)
            if (IsTenantView && TenantName is { } name)
                return Localizer[nameof(AppStrings.AppSettingsOfTenantSubtitle), name];

            //#endif
            return Localizer[nameof(AppStrings.AppSettingsSubTitle)];
        }
    }

    private AppSettingRowDto? Row(EditableSettingDto setting)
    {
        return rows.FirstOrDefault(row => string.Equals(row.Key, setting.Key, StringComparison.OrdinalIgnoreCase)
            //#if (multitenant == true)
            && row.IsTenantValue == IsTenantView
            //#endif
            );
    }

    /// <summary>What the setting is without a row of this view: the whole app's value for a tenant, else appsettings.json's.</summary>
    private string? Fallback(EditableSettingDto setting)
    {
        //#if (multitenant == true)
        if (IsTenantView)
            return setting.WholeAppValue;

        //#endif
        return setting.DefaultValue;
    }

    private string? Effective(EditableSettingDto setting)
    {
        if (Row(setting) is not { } row)
            return Fallback(setting);

        //#if (multitenant == true)
        if (IsTenantView && OpensMore(setting, row.Value))
            return setting.WholeAppValue;

        //#endif
        return row.Value;
    }

    private bool CanTurnOn(EditableSettingDto setting)
    {
        //#if (multitenant == true)
        if (IsTenantView && OpensMore(setting, "true"))
            return false;

        //#endif
        return true;
    }

    //#if (multitenant == true)
    /// <summary>
    /// Whether a tenant's value would open a feature to more people than the whole app's, which the server doesn't apply (See
    /// AppSettingsCatalog.OpensMore), so the page doesn't offer it. The choices go from the narrowest to the widest.
    /// </summary>
    private static bool OpensMore(EditableSettingDto setting, string? value)
    {
        return setting.Group is AppSettingGroup.Features && Width(value) > Width(setting.WholeAppValue);

        int Width(string? value) => setting.Kind is AppSettingKind.Boolean
            ? (bool.TryParse(value, out var isOn) && isOn ? 1 : 0)
            : Array.FindIndex(setting.Choices ?? [], choice => string.Equals(choice, value, StringComparison.OrdinalIgnoreCase));
    }

    //#endif

    private bool IsChanged(EditableSettingDto setting) => Entered(setting) != Normalize(setting, Effective(setting));

    /// <summary>The fields follow what is stored, after a load or a switch between the whole app and the tenant.</summary>
    private void ResetInputs()
    {
        inputs.Clear();

        foreach (var setting in settings)
        {
            inputs[setting.Key] = SettingInput.From(setting, Effective(setting));
        }
    }

    //#if (multitenant == true)
    private void SwitchView(string? key)
    {
        showWholeApp = key is nameof(AppStrings.AppSettingsWholeApp);

        ResetInputs();
    }

    //#endif
    private string? Entered(EditableSettingDto setting) => inputs[setting.Key].ToValue(setting);

    private static string? Normalize(EditableSettingDto setting, string? value) => SettingInput.From(setting, value).ToValue(setting);

    private async Task Save(EditableSettingDto setting)
    {
        var value = Entered(setting);

        if (configuration.SavedAppSettings?.Find(setting.Key) is { } local && AppSettingsCatalog.Validate(local, value, Localizer) is { Count: > 0 } errors)
        {
            SnackBarService.Error(string.Join(Environment.NewLine, errors));
            return;
        }

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        var saved = await appSettingsController.Save(new()
        {
            Key = setting.Key,
            Value = value,
            //#if (multitenant == true)
            IsTenantValue = IsTenantView,
            //#endif
            Version = Row(setting)?.Version ?? 0
        }, CurrentCancellationToken);

        if (Row(setting) is { } existing)
        {
            rows.Remove(existing);
        }

        rows.Add(saved);
        inputs[setting.Key] = SettingInput.From(setting, saved.Value);

        //#if (multitenant == true)
        if (IsTenantView is false)
        {
            setting.WholeAppValue = saved.Value;
        }

        PubSubService.Publish(ClientAppMessages.TENANT_UPDATED);
        //#endif

        SnackBarService.Success(Localizer[nameof(AppStrings.AppSettingsSaved)]);
    }

    private async Task Reset(EditableSettingDto setting)
    {
        if (Row(setting) is not { } row) return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await appSettingsController.Reset(row, CurrentCancellationToken);

        rows.Remove(row);

        //#if (multitenant == true)
        if (IsTenantView is false)
        {
            setting.WholeAppValue = setting.DefaultValue;
        }

        PubSubService.Publish(ClientAppMessages.TENANT_UPDATED);
        //#endif
        inputs[setting.Key] = SettingInput.From(setting, Fallback(setting));

        SnackBarService.Success(Localizer[nameof(AppStrings.AppSettingsSaved)]);
    }

    private string ResetText()
    {
        //#if (multitenant == true)
        if (IsTenantView)
            return Localizer[nameof(AppStrings.AppSettingsResetToWholeApp)];

        //#endif
        return Localizer[nameof(AppStrings.AppSettingsResetToDefault)];
    }

    /// <summary>A value as the page shows it, in the current culture.</summary>
    private string Show(EditableSettingDto setting, string? value)
    {
        var input = SettingInput.From(setting, value);

        return setting.Kind switch
        {
            AppSettingKind.Boolean => Localizer[input.Boolean ? nameof(AppStrings.AppSettingsOn) : nameof(AppStrings.AppSettingsOff)],
            AppSettingKind.Integer when input.Unlimited => Localizer[nameof(AppStrings.QuotaNoLimit)],
            AppSettingKind.Integer => input.Integer?.ToString("N0", CultureInfo.CurrentCulture) ?? "",
            AppSettingKind.Number => input.Number?.ToString(CultureInfo.CurrentCulture) ?? "",
            AppSettingKind.Duration => input.Amount is null ? "" : $"{input.Amount.Value.ToString("N0", CultureInfo.CurrentCulture)} {UnitName(input.Unit)}",
            AppSettingKind.Choice => ChoiceName(setting, input.Choice),
            _ => value ?? ""
        };
    }

    private string ChoiceName(EditableSettingDto setting, string? choice)
    {
        var index = Array.FindIndex(setting.Choices ?? [], c => string.Equals(c, choice, StringComparison.OrdinalIgnoreCase));

        return index < 0 ? choice ?? "" : Localizer[setting.ChoiceNames![index]];
    }

    private List<BitDropdownItem<string>> ChoiceItems(EditableSettingDto setting)
    {
        return [.. (setting.Choices ?? [])
            //#if (multitenant == true)
            .Where(choice => IsTenantView is false || OpensMore(setting, choice) is false)
            //#endif
            .Select(choice => new BitDropdownItem<string> { Value = choice, Text = ChoiceName(setting, choice) })];
    }

    private List<BitDropdownItem<string>> UnitItems() =>
        [.. Enum.GetValues<DurationUnit>().Select(unit => new BitDropdownItem<string> { Value = unit.ToString(), Text = UnitName(unit) })];

    private string UnitName(DurationUnit unit) => unit switch
    {
        DurationUnit.Seconds => Localizer[nameof(AppStrings.AppSettingsSeconds)],
        DurationUnit.Minutes => Localizer[nameof(AppStrings.AppSettingsMinutes)],
        DurationUnit.Hours => Localizer[nameof(AppStrings.AppSettingsHours)],
        _ => Localizer[nameof(AppStrings.AppSettingsDays)]
    };

    private string GroupName(AppSettingGroup group) => group switch
    {
        //#if (multitenant == true || signalR == true)
        AppSettingGroup.Brand => Localizer[nameof(AppStrings.AppSettingGroupBrand)],
        //#endif
        AppSettingGroup.Features => Localizer[nameof(AppStrings.AppSettingGroupFeatures)],
        AppSettingGroup.Security => Localizer[nameof(AppStrings.AppSettingGroupSecurity)],
        //#if (signalR == true)
        AppSettingGroup.AI => Localizer[nameof(AppStrings.AppSettingGroupAI)],
        //#endif
        AppSettingGroup.Advanced => Localizer[nameof(AppStrings.AppSettingGroupAdvanced)],
        _ => Localizer[nameof(AppStrings.General)]
    };

    /// <summary>A number with "No limit" beside it, as the quotas have, for a setting whose range starts at <see cref="AppQuotas.UNLIMITED"/>.</summary>
    private static bool AllowsUnlimited(EditableSettingDto setting) => setting.Kind is AppSettingKind.Integer && setting.Minimum == AppQuotas.UNLIMITED.ToString(CultureInfo.InvariantCulture);

    private enum DurationUnit { Seconds, Minutes, Hours, Days }

    /// <summary>What a setting's field holds, read from and written as the value configuration stores.</summary>
    private class SettingInput
    {
        public bool Boolean { get; set; }

        public long? Integer { get; set; }

        public bool Unlimited { get; set; }

        public double? Number { get; set; }

        public string? Text { get; set; }

        public long? Amount { get; set; }

        public DurationUnit Unit { get; set; }

        public string UnitKey
        {
            get => Unit.ToString();
            set => Unit = Enum.TryParse<DurationUnit>(value, out var unit) ? unit : DurationUnit.Minutes;
        }

        public string? Choice { get; set; }

        public static SettingInput From(EditableSettingDto setting, string? value)
        {
            var invariant = CultureInfo.InvariantCulture;
            SettingInput input = new() { Unit = DurationUnit.Minutes };

            switch (setting.Kind)
            {
                case AppSettingKind.Boolean:
                    input.Boolean = bool.TryParse(value, out var boolean) && boolean;
                    break;
                case AppSettingKind.Integer:
                    input.Integer = long.TryParse(value, NumberStyles.Integer, invariant, out var integer) ? integer : null;
                    input.Unlimited = AllowsUnlimited(setting) && input.Integer == AppQuotas.UNLIMITED;
                    if (input.Unlimited) input.Integer = null;
                    break;
                case AppSettingKind.Number:
                    input.Number = double.TryParse(value, NumberStyles.Float, invariant, out var number) ? number : null;
                    break;
                case AppSettingKind.Duration when TimeSpan.TryParse(value, invariant, out var duration):
                    // The largest unit the value is a whole number of.
                    (input.Amount, input.Unit) = duration switch
                    {
                        _ when duration.Ticks % TimeSpan.TicksPerDay == 0 => (duration.Ticks / TimeSpan.TicksPerDay, DurationUnit.Days),
                        _ when duration.Ticks % TimeSpan.TicksPerHour == 0 => (duration.Ticks / TimeSpan.TicksPerHour, DurationUnit.Hours),
                        _ when duration.Ticks % TimeSpan.TicksPerMinute == 0 => (duration.Ticks / TimeSpan.TicksPerMinute, DurationUnit.Minutes),
                        _ => ((long?)(duration.Ticks / TimeSpan.TicksPerSecond), DurationUnit.Seconds)
                    };
                    break;
                case AppSettingKind.Choice:
                    input.Choice = setting.Choices?.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase)) ?? value;
                    break;
                case AppSettingKind.Text:
                    input.Text = value;
                    break;
            }

            return input;
        }

        public string? ToValue(EditableSettingDto setting)
        {
            return setting.Kind switch
            {
                AppSettingKind.Boolean => Boolean ? "true" : "false",
                AppSettingKind.Integer when Unlimited => AppQuotas.UNLIMITED.ToString(CultureInfo.InvariantCulture),
                AppSettingKind.Integer => Integer?.ToString(CultureInfo.InvariantCulture),
                AppSettingKind.Number => Number?.ToString(CultureInfo.InvariantCulture),
                AppSettingKind.Duration => Amount is null ? null : AppSettingsCatalog.Format(Unit switch
                {
                    DurationUnit.Seconds => TimeSpan.FromSeconds(Amount.Value),
                    DurationUnit.Minutes => TimeSpan.FromMinutes(Amount.Value),
                    DurationUnit.Hours => TimeSpan.FromHours(Amount.Value),
                    _ => TimeSpan.FromDays(Amount.Value)
                }),
                AppSettingKind.Choice => Choice,
                _ => string.IsNullOrEmpty(Text) ? null : Text
            };
        }
    }
}
