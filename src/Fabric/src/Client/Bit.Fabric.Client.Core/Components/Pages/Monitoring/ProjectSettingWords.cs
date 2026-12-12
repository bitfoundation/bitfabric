using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Monitoring;

/// <summary>
/// How an app's settings read on its Deployments tab (See ProjectSettingsJson): a name and an icon for each group, a name
/// for each value in the reader's language, and a sentence for each change, for an owner who never saw the settings
/// themselves. A value a newer template adds keeps the name it came with.
/// </summary>
public static class ProjectSettingWords
{
    private static readonly Dictionary<string, string> labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["template.version"] = nameof(AppStrings.MonitoringSettingTemplateVersion),
        ["deployment.environment"] = nameof(AppStrings.MonitoringEnvironment),
        ["deployment.applicationVersion"] = nameof(AppStrings.MonitoringAppVersion),
        ["deployment.commit"] = nameof(AppStrings.MonitoringCommit),
        [ProjectSettingsJson.StartedAtPath] = nameof(AppStrings.MonitoringSettingStartedAt),
        ["deployment.dotnetVersion"] = nameof(AppStrings.MonitoringSettingDotnetVersion),
        ["rendering.blazorMode"] = nameof(AppStrings.MonitoringSettingBlazorMode),
        ["rendering.prerenderEnabled"] = nameof(AppStrings.MonitoringSettingPrerender),
        ["rendering.serviceWorkerAssetsUrl"] = nameof(AppStrings.MonitoringSettingServiceWorkerAssets),
        ["caching.outputCachingEnabled"] = nameof(AppStrings.MonitoringSettingOutputCaching),
        ["caching.cdnEdgeCachingEnabled"] = nameof(AppStrings.MonitoringSettingCdnEdgeCaching),
        ["caching.cloudflareCachePurgeConfigured"] = nameof(AppStrings.MonitoringSettingCloudflarePurge),
        ["security.strictTransportSecurity"] = nameof(AppStrings.MonitoringSettingHsts),
        ["security.contentSecurityPolicy"] = nameof(AppStrings.MonitoringSettingCsp),
        ["security.rateLimitPolicies"] = nameof(AppStrings.MonitoringSettingRateLimits),
        ["security.twoFactorRequired"] = nameof(AppStrings.MonitoringSettingTwoFactorRequired),
        ["security.passkeysEnabled"] = nameof(AppStrings.MonitoringSettingPasskeys),
        ["security.signUpOpen"] = nameof(AppStrings.MonitoringSettingSignUpOpen),
        ["languages.supported"] = nameof(AppStrings.MonitoringSettingLanguagesSupported),
        ["languages.default"] = nameof(AppStrings.MonitoringSettingLanguagesDefault),
        ["apps.appStoreId"] = nameof(AppStrings.MonitoringSettingAppStoreId),
        ["apps.googlePlayId"] = nameof(AppStrings.MonitoringSettingGooglePlayId),
        ["apps.microsoftStoreId"] = nameof(AppStrings.MonitoringSettingMicrosoftStoreId),
        ["apps.minimumAndroidVersion"] = nameof(AppStrings.MonitoringSettingMinimumAndroid),
        ["apps.minimumIosVersion"] = nameof(AppStrings.MonitoringSettingMinimumIos),
        ["apps.minimumMacOSVersion"] = nameof(AppStrings.MonitoringSettingMinimumMacOS),
        ["apps.minimumWindowsVersion"] = nameof(AppStrings.MonitoringSettingMinimumWindows),
        ["apps.minimumLinuxVersion"] = nameof(AppStrings.MonitoringSettingMinimumLinux),
        ["apps.minimumWebVersion"] = nameof(AppStrings.MonitoringSettingMinimumWeb),
        ["telemetry.samplingRatio"] = nameof(AppStrings.MonitoringSettingSampling),
        ["telemetry.dashboardMaxLogCount"] = nameof(AppStrings.MonitoringSettingDashboardLogs),
        ["telemetry.dashboardMaxTraceCount"] = nameof(AppStrings.MonitoringSettingDashboardTraces),
        ["telemetry.otlpExporterConfigured"] = nameof(AppStrings.MonitoringSettingOtlp),
        ["telemetry.azureMonitorConfigured"] = nameof(AppStrings.MonitoringSettingAzureMonitor),
        ["telemetry.sentryConfigured"] = nameof(AppStrings.MonitoringSettingSentry)
    };

    /// <summary>The changes an owner looks for first, tinted more strongly than the rest.</summary>
    private static readonly HashSet<string> keyPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        ProjectSettingsJson.TemplateVersionPath, "deployment.dotnetVersion", "rendering.blazorMode", "rendering.prerenderEnabled",
        "caching.outputCachingEnabled", "caching.cdnEdgeCachingEnabled", "security.twoFactorRequired", "security.signUpOpen"
    };

    /// <summary>What a value is called: "Output caching", "SignalR option", or the last part of a path a newer template added.</summary>
    public static string Label(IStringLocalizer localizer, string? path)
    {
        if (path is null)
            return "";

        if (labels.TryGetValue(path, out var key))
            return localizer[key];

        if (path.StartsWith($"{ProjectSettingsJson.OptionsPath}.", StringComparison.OrdinalIgnoreCase))
            return localizer[nameof(AppStrings.MonitoringSettingOption), Capitalized(path[(ProjectSettingsJson.OptionsPath.Length + 1)..])];

        return Capitalized(path[(path.LastIndexOf('.') + 1)..]);
    }

    /// <summary>"signalR" as "SignalR", the way a name starts a line.</summary>
    private static string Capitalized(string name) => name.Length is 0 ? name : $"{char.ToUpperInvariant(name[0])}{name[1..]}";

    public static string GroupTitle(IStringLocalizer localizer, string group) => group.ToLowerInvariant() switch
    {
        "template" => localizer[nameof(AppStrings.MonitoringSettingsGroupTemplate)],
        "deployment" => localizer[nameof(AppStrings.MonitoringSettingsGroupDeployment)],
        "rendering" => localizer[nameof(AppStrings.MonitoringSettingsGroupRendering)],
        "caching" => localizer[nameof(AppStrings.MonitoringSettingsGroupCaching)],
        "security" => localizer[nameof(AppStrings.MonitoringSettingsGroupSecurity)],
        "languages" => localizer[nameof(AppStrings.MonitoringSettingsGroupLanguages)],
        "apps" => localizer[nameof(AppStrings.MonitoringSettingsGroupApps)],
        "telemetry" => localizer[nameof(AppStrings.MonitoringSettingsGroupTelemetry)],
        _ => localizer[nameof(AppStrings.MonitoringSettingsGroupOther)]
    };

    public static string GroupIcon(string group) => group.ToLowerInvariant() switch
    {
        "template" => BitIconName.Package,
        "deployment" => BitIconName.Deploy,
        "rendering" => BitIconName.WebComponents,
        "caching" => BitIconName.SpeedHigh,
        "security" => BitIconName.Shield,
        "languages" => BitIconName.LocaleLanguage,
        "apps" => BitIconName.CellPhone,
        "telemetry" => BitIconName.Diagnostic,
        _ => BitIconName.Settings
    };

    public static bool IsKey(string? path) => path is not null && keyPaths.Contains(path);

    /// <summary>
    /// What a change did, as a sentence: "Output caching turned on" for a switch, "Template upgraded" for the template, and
    /// the value's name for anything else, which its values before and after then show.
    /// </summary>
    public static string Sentence(IStringLocalizer localizer, ProjectSettingChangeDto change)
    {
        if (string.Equals(change.Path, ProjectSettingsJson.TemplateVersionPath, StringComparison.OrdinalIgnoreCase) && change.Before is not null and not "null")
            return localizer[nameof(AppStrings.MonitoringTemplateUpgraded)];

        return SwitchOf(change.Path, change.After) switch
        {
            true => localizer[nameof(AppStrings.MonitoringSettingTurnedOn), Label(localizer, change.Path)],
            false => localizer[nameof(AppStrings.MonitoringSettingTurnedOff), Label(localizer, change.Path)],
            _ => Label(localizer, change.Path)
        };
    }

    /// <summary>
    /// Whether a value is a switch, and which way: JSON's true and false, and an option of the template's, which
    /// <c>bit.json</c> records as "True" and "False". Null for anything else.
    /// </summary>
    public static bool? SwitchOf(string? path, string? json)
    {
        if (json is null)
            return null;

        if (json is "true")
            return true;

        if (json is "false")
            return false;

        if (path?.StartsWith($"{ProjectSettingsJson.OptionsPath}.", StringComparison.OrdinalIgnoreCase) is true)
        {
            if (string.Equals(json, "\"True\"", StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(json, "\"False\"", StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return null;
    }

    /// <summary>Blazor's render modes by the names Microsoft gives them.</summary>
    public static string BlazorModeName(string mode) => mode switch
    {
        "BlazorServer" => "Blazor Server",
        "BlazorWebAssembly" => "Blazor WebAssembly",
        "BlazorAuto" => "Blazor Auto",
        "BlazorSsr" => "Static SSR",
        _ => mode
    };
}
