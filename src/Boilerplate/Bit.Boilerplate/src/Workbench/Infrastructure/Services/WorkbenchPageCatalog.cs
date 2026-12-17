//+:cnd:noEmit
//#if (module == "Admin")
using Boilerplate.Workbench.Components.Pages.AppPages.Dashboard;
using Boilerplate.Workbench.Components.Pages.AppPages.Products;
//#endif
using Boilerplate.Workbench.Components.Pages.AppPages.Audit;
using Boilerplate.Workbench.Components.Pages.AppPages.BackgroundJobs;
using Boilerplate.Workbench.Components.Pages.AppPages.BackgroundJobs.Data;
using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;

[assembly: System.Reflection.Metadata.MetadataUpdateHandler(typeof(Boilerplate.Workbench.Infrastructure.Services.WorkbenchPageCatalog))]

namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>
/// The pages the Workbench shows, with their texts, icons, categories, design options and switches. A new page is added here,
/// in <see cref="Build"/>, and shows up while the Workbench runs: hot reload applies an edit to a method, not to an
/// initializer, which would need a restart, and <see cref="ClearCache"/> has the list built again after it.
/// </summary>
public static class WorkbenchPageCatalog
{
    private static IReadOnlyList<WorkbenchPageInfo>? pages;

    public static IReadOnlyList<WorkbenchPageInfo> Pages => pages ??= Build();

    /// <summary>Called by hot reload after it applies an edit (<see cref="System.Reflection.Metadata.MetadataUpdateHandlerAttribute"/>).</summary>
    public static void ClearCache(Type[]? updatedTypes) => pages = null;

    private static IReadOnlyList<WorkbenchPageInfo> Build() =>
    [
        new("theme",
            nameof(WorkbenchStrings.ThemePageTitle),
            nameof(WorkbenchStrings.ThemePageDescription),
            BitIconName.Color,
            typeof(ThemePage),
            nameof(WorkbenchStrings.CategoryDesignSystem),
            ["BitButton", "BitTextField", "BitDropdown", "BitNavBar", "BitDialog", "BitDataGrid", "BitAiChat"],
            nameof(WorkbenchStrings.ThemePageCaption))
        {
            Switches =
            [
                // The page's tabs, in their order: the token families, the overlays, then the demo's categories of components.
                new("section", nameof(WorkbenchStrings.ThemeSwitchSection),
                [
                    new("colors", nameof(WorkbenchStrings.ThemeColors)),
                    new("typography", nameof(WorkbenchStrings.ThemeTypography)),
                    new("shape", nameof(WorkbenchStrings.ThemeShape)),
                    new("shadows", nameof(WorkbenchStrings.ThemeShadows)),
                    new("sizes", nameof(WorkbenchStrings.ThemeSizes)),
                    new("motion", nameof(WorkbenchStrings.ThemeMotion)),
                    new("layers", nameof(WorkbenchStrings.ThemeLayers)),
                    new("overlays", nameof(WorkbenchStrings.ThemeOverlays)),
                    new("buttons", nameof(WorkbenchStrings.ThemeButtons)),
                    new("inputs", nameof(WorkbenchStrings.ThemeInputs)),
                    new("pickers", nameof(WorkbenchStrings.ThemePickers)),
                    new("layouts", nameof(WorkbenchStrings.ThemeLayouts)),
                    new("lists", nameof(WorkbenchStrings.ThemeLists)),
                    new("navs", nameof(WorkbenchStrings.ThemeNavigation)),
                    new("notifications", nameof(WorkbenchStrings.ThemeNotifications)),
                    new("progress", nameof(WorkbenchStrings.ThemeProgressSection)),
                    new("surfaces", nameof(WorkbenchStrings.ThemeSurfaces)),
                    new("utilities", nameof(WorkbenchStrings.ThemeUtilities)),
                    new("extras", nameof(WorkbenchStrings.ThemeExtras)),
                    new("ai", nameof(WorkbenchStrings.ThemeAi)),
                    new("theming", nameof(WorkbenchStrings.ThemeTheming)),
                    //#if (IsInsideProjectTemplate == true)
                    new("design-systems", nameof(WorkbenchStrings.DesignSystems))
                    //#endif
                ]),
                new("density", nameof(WorkbenchStrings.ThemeSwitchDensity),
                [
                    new("default", nameof(WorkbenchStrings.ThemeStateDefault)),
                    new("compact", nameof(WorkbenchStrings.ThemeDensityCompact)),
                    new("spacious", nameof(WorkbenchStrings.ThemeDensitySpacious))
                ]),
                new("overlay", nameof(WorkbenchStrings.ThemeSwitchOverlay),
                [
                    new("none", nameof(WorkbenchStrings.ThemeOverlayNone)),
                    new("dropdown", nameof(WorkbenchStrings.ThemeOverlayDropdown)),
                    new("date", nameof(WorkbenchStrings.ThemeOverlayDatePicker)),
                    new("menu", nameof(WorkbenchStrings.ThemeOverlayMenu)),
                    new("callout", nameof(WorkbenchStrings.ThemeOverlayCallout)),
                    new("dialog", nameof(WorkbenchStrings.ThemeOverlayDialog)),
                    new("modal", nameof(WorkbenchStrings.ThemeOverlayModal)),
                    new("panel", nameof(WorkbenchStrings.ThemeOverlayPanel)),
                    new("snackbar", nameof(WorkbenchStrings.ThemeOverlaySnackBar))
                ])
            ]
        },
        //#if (IsInsideProjectTemplate == true)
        new("buildings",
            nameof(WorkbenchStrings.BuildingsTitle),
            nameof(WorkbenchStrings.BuildingsDescription),
            BitIconName.MapPin,
            typeof(BuildingsPage),
            nameof(WorkbenchStrings.CategoryDataAndMaps),
            ["BitDataGrid", "BitMap", "BitModal", "BitMessageBox", "BitSnackBar"],
            nameof(WorkbenchStrings.BuildingsCaption))
        {
            Variants =
            [
                new("table", nameof(WorkbenchStrings.BuildingsVariantTable)),
                new("cards", nameof(WorkbenchStrings.BuildingsVariantCards))
            ],
            Switches =
            [
                new("amount", nameof(WorkbenchStrings.BuildingsSwitchAmount),
                [
                    new("normal", nameof(WorkbenchStrings.BuildingsAmountNormal)),
                    new("few", nameof(WorkbenchStrings.BuildingsAmountFew)),
                    new("many", nameof(WorkbenchStrings.BuildingsAmountMany))
                ]),
                new("names", nameof(WorkbenchStrings.BuildingsSwitchNames),
                [
                    new("short", nameof(WorkbenchStrings.BuildingsNamesAsTheyAre)),
                    new("long", nameof(WorkbenchStrings.BuildingsNamesLong))
                ])
            ]
        },
        //#endif
        new("assistant",
            nameof(WorkbenchStrings.AssistantTitle),
            nameof(WorkbenchStrings.AssistantDescription),
            BitIconName.Robot,
            typeof(AssistantPage),
            nameof(WorkbenchStrings.CategoryAi),
            ["BitAiChat", "BitAiConversationList", "BitAiToolCallView", "BitAiGenerativeUiView", "BitAiArtifactView"],
            nameof(WorkbenchStrings.AssistantCaption)),
        //#if (IsInsideProjectTemplate == true)
        new("shifts",
            nameof(WorkbenchStrings.ShiftsTitle),
            nameof(WorkbenchStrings.ShiftsDescription),
            BitIconName.Calendar,
            typeof(ShiftsPage),
            nameof(WorkbenchStrings.CategoryPlanning),
            ["BitFullCalendar", "BitMessage", "bit Blex"],
            nameof(WorkbenchStrings.ShiftsCaption)),
        //#endif
        //#if (module == "Admin")
        new("dashboard",
            nameof(WorkbenchStrings.AppDashboardTitle),
            nameof(WorkbenchStrings.AppDashboardDescription),
            BitIconName.BarChartVerticalFill,
            // The app's own page, on a sample product catalog (See DashboardHost).
            typeof(DashboardHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitChart", "BitCard", "BitPersona", "BitProgress", "BitShimmer", "BitSortable"],
            nameof(WorkbenchStrings.AppDashboardCaption)),
        //#endif
        new("activity-mine",
            nameof(WorkbenchStrings.ActivityMineTitle),
            nameof(WorkbenchStrings.ActivityMineDescription),
            BitIconName.History,
            // The app's own section of its settings page, on the activity log's sample rows (See ActivityHost).
            typeof(ActivityHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitButton", "BitShimmer", "BitEmptyState"],
            nameof(WorkbenchStrings.ActivityMineCaption)),
        new(ActivityLogHost.PageKey,
            nameof(WorkbenchStrings.ActivityLogTitle),
            nameof(WorkbenchStrings.ActivityLogDescription),
            BitIconName.FullHistory,
            // The app's own page, on the activity log's sample rows (See ActivityLogHost).
            typeof(ActivityLogHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDataGrid", "BitDropdown", "BitPanel", "BitTag"],
            nameof(WorkbenchStrings.ActivityLogCaption))
        {
            Switches =
            [
                //#if (module == "Admin" || module == "Sales")
                new(ActivityLogHost.ItemSwitch, nameof(WorkbenchStrings.ActivityLogItem),
                [
                    new("all", nameof(WorkbenchStrings.ActivityLogItemAll)),
                    new(ActivityLogHost.OneProduct, nameof(WorkbenchStrings.ActivityLogItemProduct))
                ]),
                //#endif
                new(ActivityLogHost.RowSwitch, nameof(WorkbenchStrings.ActivityLogRow),
                [
                    new("closed", nameof(WorkbenchStrings.AuditPanelClosed)),
                    new(ActivityLogHost.Open, nameof(WorkbenchStrings.AuditPanelOpen))
                ])
            ]
        },
        new(BackgroundJobsHost.PageKey,
            nameof(WorkbenchStrings.BackgroundJobsTitle),
            nameof(WorkbenchStrings.BackgroundJobsDescription),
            BitIconName.TaskManager,
            // The app's own page, on the sample jobs (See BackgroundJobsHost).
            typeof(BackgroundJobsHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDataGrid", "BitChart", "BitPanel", "BitTimeline"],
            nameof(WorkbenchStrings.BackgroundJobsCaption))
        {
            Switches =
            [
                new(BackgroundJobsSamples.FailuresSwitch, nameof(WorkbenchStrings.BackgroundJobsFailures),
                [
                    new(BackgroundJobsSamples.SomeFailures, nameof(WorkbenchStrings.BackgroundJobsFailuresSome)),
                    new(BackgroundJobsSamples.NoFailures, nameof(WorkbenchStrings.BackgroundJobsFailuresNone)),
                    new(BackgroundJobsSamples.ManyFailures, nameof(WorkbenchStrings.BackgroundJobsFailuresMany))
                ]),
                new(BackgroundJobsSamples.ServersSwitch, nameof(WorkbenchStrings.BackgroundJobsServers),
                [
                    new(BackgroundJobsSamples.ServersRunning, nameof(WorkbenchStrings.BackgroundJobsServersRunning)),
                    new(BackgroundJobsSamples.ServersStopped, nameof(WorkbenchStrings.BackgroundJobsServersStopped))
                ]),
                new(BackgroundJobsHost.JobSwitch, nameof(WorkbenchStrings.BackgroundJobsJob),
                [
                    new("closed", nameof(WorkbenchStrings.AuditPanelClosed)),
                    new(BackgroundJobsHost.Open, nameof(WorkbenchStrings.BackgroundJobsJobFailed))
                ])
            ]
        },
        //#if (module == "Admin")
        new("product-history",
            nameof(WorkbenchStrings.ProductHistoryTitle),
            nameof(WorkbenchStrings.ProductHistoryDescription),
            BitIconName.History,
            // The app's own page, on the activity log's sample catalog (See ProductsHost).
            typeof(ProductsHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDataGrid", "BitPanel", "BitPersona"],
            nameof(WorkbenchStrings.ProductHistoryCaption))
        {
            Switches =
            [
                new(ProductsHost.AccessSwitch, nameof(WorkbenchStrings.ProductHistoryAccess),
                [
                    new("audit", nameof(WorkbenchStrings.ProductHistoryWithAudit)),
                    new(ProductsHost.NoAuditAccess, nameof(WorkbenchStrings.ProductHistoryWithoutAudit))
                ]),
                new(ProductsHost.HistorySwitch, nameof(WorkbenchStrings.ProductHistoryPanel),
                [
                    new("closed", nameof(WorkbenchStrings.AuditPanelClosed)),
                    new(ActivityLogHost.Open, nameof(WorkbenchStrings.AuditPanelOpen))
                ])
            ]
        },
        //#endif
        new("settings",
            nameof(WorkbenchStrings.SettingsTitle),
            nameof(WorkbenchStrings.SettingsDescription),
            BitIconName.Equalizer,
            // The app's own page, on the view's sample account (See SettingsHost).
            typeof(SettingsHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitAccordionList", "BitPivot", "BitOtpInput", "BitFileUpload"],
            nameof(WorkbenchStrings.SettingsCaption))
        {
            Switches =
            [
                new(SettingsHost.SectionSwitch, nameof(WorkbenchStrings.SettingsSwitchSection),
                [
                    new(PageUrls.SettingsSections.Profile, nameof(WorkbenchStrings.SettingsSectionProfile)),
                    new(PageUrls.SettingsSections.Account, nameof(WorkbenchStrings.SettingsSectionAccount)),
                    new(PageUrls.SettingsSections.Tfa, nameof(WorkbenchStrings.SettingsSectionTfa)),
                    new(PageUrls.SettingsSections.Sessions, nameof(WorkbenchStrings.SettingsSectionSessions)),
                    new(PageUrls.SettingsSections.Activity, nameof(WorkbenchStrings.SettingsSectionActivity)),
                    new(PageUrls.SettingsSections.Privacy, nameof(WorkbenchStrings.SettingsSectionPrivacy)),
                    //#if (ads == true)
                    new(PageUrls.SettingsSections.UpgradeAccount, nameof(WorkbenchStrings.SettingsSectionUpgrade)),
                    //#endif
                ]),
                new(SettingsSampleAccount.TwoFactorSwitch, nameof(WorkbenchStrings.SettingsSwitchTwoFactor),
                [
                    new("off", nameof(WorkbenchStrings.SettingsTwoFactorOff)),
                    new(SettingsSampleAccount.On, nameof(WorkbenchStrings.SettingsTwoFactorOn))
                ]),
                new(SettingsSampleAccount.PasskeySwitch, nameof(WorkbenchStrings.SettingsSwitchPasskey),
                [
                    new("off", nameof(WorkbenchStrings.SettingsPasskeyOff)),
                    new(SettingsSampleAccount.On, nameof(WorkbenchStrings.SettingsPasskeyOn))
                ]),
                // What removing a session, changing the email or deleting the account first ask for (AuthManager.TryEnterElevatedAccessMode).
                new(WorkbenchElevation.Switch, nameof(WorkbenchStrings.SettingsSwitchConfirm),
                [
                    new("recent", nameof(WorkbenchStrings.SettingsConfirmRecent)),
                    new(WorkbenchElevation.AskCase, nameof(WorkbenchStrings.SettingsConfirmAsk))
                ])
            ]
        },
        new(NotAuthorizedHost.PageKey,
            nameof(WorkbenchStrings.NotAuthorizedTitle),
            nameof(WorkbenchStrings.NotAuthorizedDescription),
            BitIconName.Lock,
            typeof(NotAuthorizedHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitImage", "BitStack", "BitButton"],
            nameof(WorkbenchStrings.NotAuthorizedCaption))
        {
            Switches =
            [
                // One per branch of the app's page; its loading one is the Loading data state.
                new(NotAuthorizedHost.CaseSwitch, nameof(WorkbenchStrings.NotAuthorizedSwitchCase),
                [
                    //#if (multitenant == true)
                    new(NotAuthorizedPage.NoTenantCase, nameof(WorkbenchStrings.NotAuthorizedCaseNoTenant)),
                    new(NotAuthorizedPage.NoTenantsCase, nameof(WorkbenchStrings.NotAuthorizedCaseNoTenants)),
                    //#endif
                    new(NotAuthorizedPage.PrivilegeCase, nameof(WorkbenchStrings.NotAuthorizedCasePrivilege)),
                    new(NotAuthorizedPage.ForbiddenCase, nameof(WorkbenchStrings.NotAuthorizedCaseForbidden)),
                    new(NotAuthorizedPage.SignedOutCase, nameof(WorkbenchStrings.SignedOut))
                ])
            ]
        },
        new("landing-minimal",
            nameof(WorkbenchStrings.LandingMinimalTitle),
            nameof(WorkbenchStrings.LandingMinimalDescription),
            BitIconName.Globe,
            typeof(MinimalLandingPage),
            nameof(WorkbenchStrings.CategoryLandingPages),
            ["BitTextField", "BitCheckbox", "BitPanel"],
            nameof(WorkbenchStrings.LandingMinimalCaption))
        {
            HasAppShell = false,
            Switches =
            [
                new("consent", nameof(WorkbenchStrings.LandingSwitchConsent),
                [
                    new("decided", nameof(WorkbenchStrings.LandingConsentDecided)),
                    new("first-visit", nameof(WorkbenchStrings.LandingConsentFirstVisit))
                ])
            ]
        }
    ];

    /// <summary>The page with this key, ignoring case, or null.</summary>
    public static WorkbenchPageInfo? Find(string? key) => Pages.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
}
