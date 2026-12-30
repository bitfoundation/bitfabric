//+:cnd:noEmit
using ClientPages = Boilerplate.Client.Core.Components.Pages;
using Boilerplate.Client.Core.Components.Layout.Diagnostic;
using Boilerplate.Client.Core.Components.Pages.Home;
using Boilerplate.Client.Core.Components.Pages.Identity;
using Boilerplate.Client.Core.Components.Pages.Identity.SignIn;
using Boilerplate.Client.Core.Components.Pages.Identity.SignUp;
using Boilerplate.Client.Core.Components.Pages.Management;
using Boilerplate.Client.Core.Components.Pages.Management.BackgroundJobs;
using Boilerplate.Client.Core.Components.Pages.OAuth;
using Boilerplate.Client.Core.Components.Pages.Settings;
//#if (module == "Admin")
using Boilerplate.Client.Core.Components.Pages.Categories;
using Boilerplate.Client.Core.Components.Pages.Dashboard;
using Boilerplate.Client.Core.Components.Pages.Products;
using Boilerplate.Workbench.Components.Pages.AppPages.Categories.Data;
using Boilerplate.Workbench.Components.Pages.AppPages.Products;
//#endif
//#if (multitenant == true)
using Boilerplate.Client.Core.Components.Pages.Tenants;
//#endif
//#if (signalR == true)
using Boilerplate.Workbench.Components.Pages.AppPages.AiChat;
using Boilerplate.Workbench.Components.Pages.AppPages.Chatbot;
//#endif
using Boilerplate.Workbench.Components.Pages.AppPages.Audit;
using Boilerplate.Workbench.Components.Pages.AppPages.BackgroundJobs;
using Boilerplate.Workbench.Components.Pages.AppPages.BackgroundJobs.Data;
using Boilerplate.Workbench.Components.Pages.AppPages.OAuth.Data;
//#if (offlineDb == true)
using Boilerplate.Workbench.Components.Pages.AppPages.OfflineTodo;
//#endif
//#if (module == "Sales")
using Boilerplate.Workbench.Components.Pages.AppPages.Sales.Data;
//#endif
using Boilerplate.Workbench.Components.Pages.AppPages.Settings.Data;
//#if (multitenant == true)
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;
//#endif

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

    /// <summary>The page here that stands for the one the app's router shows at this address.</summary>
    public static WorkbenchPageInfo? FindByAppAddress(Uri address)
    {
        var segments = new Uri(address.GetUrlWithoutCulture()).AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        return Pages.FirstOrDefault(page => page.AppPageType?.GetCustomAttributes<RouteAttribute>().Any(route => IsMatch(route.Template, segments)) is true);
    }

    /// <summary>Whether a route template of the app matches the address's segments, its culture left out.</summary>
    private static bool IsMatch(string template, string[] segments)
    {
        var parts = template.Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Each page has the same route without its culture too.
        if (parts.FirstOrDefault()?.StartsWith("{culture", StringComparison.Ordinal) is true)
            return false;

        for (var i = 0; i < parts.Length; i++)
        {
            var isParameter = parts[i].StartsWith('{');

            if (isParameter && parts[i].StartsWith("{*", StringComparison.Ordinal))
                return true;

            if (i >= segments.Length)
            {
                if (isParameter && parts[i].EndsWith("?}", StringComparison.Ordinal))
                    continue;

                return false;
            }

            if (isParameter is false && string.Equals(parts[i], segments[i], StringComparison.OrdinalIgnoreCase) is false)
                return false;
        }

        return segments.Length <= parts.Length;
    }

    /// <summary>What removing a session, deleting the account and the like first ask for (AuthManager.TryEnterElevatedAccessMode).</summary>
    private static WorkbenchPageSwitch ConfirmSwitch() => new(WorkbenchElevation.Switch, nameof(WorkbenchStrings.SettingsSwitchConfirm),
    [
        new("recent", nameof(WorkbenchStrings.SettingsConfirmRecent)),
        new(WorkbenchElevation.AskCase, nameof(WorkbenchStrings.SettingsConfirmAsk))
    ]);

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
                new(ThemePage.OverlaySwitch, nameof(WorkbenchStrings.ThemeSwitchOverlay),
                [
                    new("none", nameof(WorkbenchStrings.ThemeOverlayNone)),
                    new("dropdown", nameof(WorkbenchStrings.ThemeOverlayDropdown)),
                    new("date", nameof(WorkbenchStrings.ThemeOverlayDatePicker)),
                    new("menu", nameof(WorkbenchStrings.ThemeOverlayMenu)),
                    new("callout", nameof(WorkbenchStrings.ThemeOverlayCallout)),
                    new("dialog", nameof(WorkbenchStrings.ThemeOverlayDialog)),
                    new("modal", nameof(WorkbenchStrings.ThemeOverlayModal)),
                    new("panel", nameof(WorkbenchStrings.ThemeOverlayPanel)),
                    new("message-box", nameof(WorkbenchStrings.ThemeOverlayMessageBox)),
                    new(ThemePage.SnackBarOverlay, nameof(WorkbenchStrings.ThemeOverlaySnackBar)),
                    new(ThemePage.UpdateOverlay, nameof(WorkbenchStrings.ThemeOverlayUpdate)),
                    new(WorkbenchStatusPageService.Outage, nameof(WorkbenchStrings.ThemeOverlayOutage)),
                    new(WorkbenchStatusPageService.Maintenance, nameof(WorkbenchStrings.ThemeOverlayMaintenance))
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
            BitIconName.ChatBot,
            typeof(AssistantPage),
            nameof(WorkbenchStrings.CategoryAi),
            ["BitAiChat", "BitAiConversationList", "BitAiToolCallView", "BitAiGenerativeUiView", "BitAiArtifactView"],
            nameof(WorkbenchStrings.AssistantCaption)),
        //#if (signalR == true)
        // The app's own chat, on an answer of each kind from the sample hub (See WorkbenchAiChatHub).
        new(AiChatHost.PageKey,
            nameof(WorkbenchStrings.AiChatTitle),
            nameof(WorkbenchStrings.AiChatDescription),
            BitIconName.ChatBot,
            typeof(AiChatHost),
            nameof(WorkbenchStrings.CategoryAi),
            ["BitAiChat", "BitAiAgentRunView", "BitAiToolApproval"])
        {
            Switches =
            [
                new(AiChatHost.AnswerSwitch, nameof(WorkbenchStrings.AiChatSwitchAnswer),
                [
                    new(AiChatHost.NothingAsked, nameof(WorkbenchStrings.AiChatNothingAsked)),
                    new("long", nameof(WorkbenchStrings.AiChatAskLong)),
                    new("steps", nameof(WorkbenchStrings.AiChatAskSteps)),
                    new("arriving", nameof(WorkbenchStrings.AiChatAskArriving)),
                    //#if (module == "Sales")
                    //#if (database == "PostgreSQL" || database == "SqlServer")
                    new("products", nameof(WorkbenchStrings.AiChatAskProducts)),
                    //#endif
                    //#endif
                    new("person", nameof(WorkbenchStrings.AiChatAskPerson)),
                    new("approval", nameof(WorkbenchStrings.AiChatAskApproval)),
                    new("failure", nameof(WorkbenchStrings.AiChatAskFailure)),
                    new("too-fast", nameof(WorkbenchStrings.AiChatAskTooFast))
                ])
            ]
        },
        // The app's own button, on a status of its own for each of its states.
        new("ai-chat-button",
            nameof(WorkbenchStrings.AiChatButtonTitle),
            nameof(WorkbenchStrings.AiChatButtonDescription),
            BitIconName.ChatBot,
            typeof(Components.Pages.AppPages.AiChatButton.AiChatButtonHost),
            nameof(WorkbenchStrings.CategoryAi),
            ["BitButton"],
            nameof(WorkbenchStrings.AiChatButtonCaption)),
        //#endif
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
            // The app's own page, on a sample product catalog (See WorkbenchDashboardController).
            typeof(DashboardPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitChart", "BitCard", "BitPersona", "BitProgress", "BitShimmer", "BitSortable"],
            nameof(WorkbenchStrings.AppDashboardCaption)),
        //#endif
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
            AppPageType = typeof(ActivityLogPage),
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
            AppPageType = typeof(BackgroundJobsPage),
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
            AppPageType = typeof(ProductsPage),
            Switches =
            [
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
            AppPageType = typeof(SettingsPage),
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
                    new(SettingsSampleAccount.On, nameof(WorkbenchStrings.SettingsTwoFactorOn)),
                    new(SettingsSampleAccount.OneCodeLeft, nameof(WorkbenchStrings.SettingsTwoFactorOneCodeLeft))
                ]),
                new(SettingsSampleAccount.PasskeySwitch, nameof(WorkbenchStrings.SettingsSwitchPasskey),
                [
                    new("off", nameof(WorkbenchStrings.SettingsPasskeyOff)),
                    new(SettingsSampleAccount.On, nameof(WorkbenchStrings.SettingsPasskeyOn)),
                    new(SettingsSampleAccount.Unavailable, nameof(WorkbenchStrings.SettingsPasskeyUnavailable))
                ]),
                new(SettingsSampleAccount.PrivilegedSwitch, nameof(WorkbenchStrings.SettingsSwitchPrivileged),
                [
                    new("yes", nameof(WorkbenchStrings.SettingsPrivileged)),
                    new(SettingsSampleAccount.NotPrivileged, nameof(WorkbenchStrings.SettingsNotPrivileged))
                ]),
                ConfirmSwitch()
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
            AppPageType = typeof(ClientPages.NotAuthorizedPage),
            Switches =
            [
                // One per case of the app's page, each ending on the page it kept back; the check before it is the Loading data state.
                new(NotAuthorizedHost.CaseSwitch, nameof(WorkbenchStrings.NotAuthorizedSwitchCase),
                [
                    //#if (multitenant == true)
                    new(NotAuthorizedHost.NoTenantCase, nameof(WorkbenchStrings.NotAuthorizedCaseNoTenant)),
                    new(NotAuthorizedHost.InvitedCase, nameof(WorkbenchStrings.NotAuthorizedCaseInvited)),
                    new(NotAuthorizedHost.ManyTenantsCase, nameof(WorkbenchStrings.NotAuthorizedCaseManyTenants)),
                    new(NotAuthorizedHost.NoTenantsCase, nameof(WorkbenchStrings.NotAuthorizedCaseNoTenants)),
                    new(NotAuthorizedHost.DisabledCase, nameof(WorkbenchStrings.NotAuthorizedCaseDisabled)),
                    new(NotAuthorizedHost.OtherTenantCase, nameof(WorkbenchStrings.NotAuthorizedCaseOtherTenant)),
                    //#endif
                    new(NotAuthorizedHost.PrivilegeCase, nameof(WorkbenchStrings.NotAuthorizedCasePrivilege)),
                    new(NotAuthorizedHost.PrivilegeTwoCase, nameof(WorkbenchStrings.NotAuthorizedCasePrivilegeTwo)),
                    new(NotAuthorizedHost.VerifyCase, nameof(WorkbenchStrings.NotAuthorizedCaseVerify)),
                    new(NotAuthorizedHost.CodeCase, nameof(WorkbenchStrings.NotAuthorizedCaseCode)),
                    new(NotAuthorizedHost.EverythingCase, nameof(WorkbenchStrings.NotAuthorizedCaseEverything)),
                    new(NotAuthorizedHost.ForbiddenCase, nameof(WorkbenchStrings.NotAuthorizedCaseForbidden)),
                    new(NotAuthorizedHost.SignedOutCase, nameof(WorkbenchStrings.SignedOut))
                ])
            ]
        },
        new(SignInHost.PageKey,
            nameof(WorkbenchStrings.AppSignInTitle),
            nameof(WorkbenchStrings.AppSignInDescription),
            BitIconName.Signin,
            typeof(SignInHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitTextField", "BitOtpInput", "BitButton", "BitLink"])
        {
            AppPageType = typeof(SignInPage),
            Switches =
            [
                new(SignInHost.StepSwitch, nameof(WorkbenchStrings.SignInSwitchStep),
                [
                    new(SignInHost.FormStep, nameof(WorkbenchStrings.SignInStepForm)),
                    new(SignInHost.EmailCodeStep, nameof(WorkbenchStrings.SignInStepEmailCode)),
                    new(SignInHost.PhoneCodeStep, nameof(WorkbenchStrings.SignInStepPhoneCode))
                ]),
                new(SignInHost.AnswerSwitch, nameof(WorkbenchStrings.SignInSwitchAnswer),
                [
                    new("two-step", nameof(WorkbenchStrings.SignInAnswerTwoStep)),
                    new(SignInHost.WrongPassword, nameof(WorkbenchStrings.SignInAnswerWrongPassword)),
                    new(SignInHost.LockedOut, nameof(WorkbenchStrings.SignInAnswerLockedOut)),
                    new(SignInHost.NotConfirmed, nameof(WorkbenchStrings.SignInAnswerNotConfirmed))
                ]),
                new(SignInHost.OneTapSwitch, nameof(WorkbenchStrings.SignInSwitchOneTap),
                [
                    new(SignInHost.NoOneTap, nameof(WorkbenchStrings.SignInOneTapNone)),
                    new(SignInHost.GoogleWeb, nameof(WorkbenchStrings.SignInOneTapGoogleWeb)),
                    new(SignInHost.GoogleAndroid, nameof(WorkbenchStrings.SignInOneTapGoogleAndroid)),
                    new(SignInHost.AppleIos, nameof(WorkbenchStrings.SignInOneTapAppleIos))
                ]),
                new(SignInHost.ProvidersSwitch, nameof(WorkbenchStrings.SignInSwitchProviders),
                [
                    new(SignInHost.FourProviders, nameof(WorkbenchStrings.SignInProvidersFour)),
                    new(SignInHost.EveryProvider, nameof(WorkbenchStrings.SignInProvidersEvery)),
                    new(SignInHost.GoogleOnly, nameof(WorkbenchStrings.SignInProvidersGoogleOnly)),
                    new(SignInHost.NoProviders, nameof(WorkbenchStrings.SignInProvidersNone))
                ]),
                new(SignInHost.PasskeySwitch, nameof(WorkbenchStrings.SignInSwitchPasskey),
                [
                    new(SignInHost.PasskeyShown, nameof(WorkbenchStrings.SignInPasskeyYes)),
                    new(SignInHost.NoPasskey, nameof(WorkbenchStrings.SignInPasskeyNo))
                ]),
                new(SignInHost.SurfaceSwitch, nameof(WorkbenchStrings.SignInSwitchSurface),
                [
                    new(SignInHost.PageSurface, nameof(WorkbenchStrings.SignInSurfacePage)),
                    new(SignInHost.DialogSurface, nameof(WorkbenchStrings.SignInSurfaceDialog))
                ]),
                new(SignInHost.SignUpSwitch, nameof(WorkbenchStrings.SignInSwitchSignUp),
                [
                    new(SignInHost.SignUpOpen, nameof(WorkbenchStrings.SignInSignUpOpen)),
                    new(SignInHost.SignUpClosed, nameof(WorkbenchStrings.SignInSignUpClosed))
                ])
            ]
        },
        new("account-lock",
            nameof(WorkbenchStrings.AccountLockTitle),
            nameof(WorkbenchStrings.AccountLockDescription),
            BitIconName.Lock,
            // The app's own dialogs, which its account menu opens (See AccountSwitchService).
            typeof(AccountLockHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitModal", "BitOtpInput", "BitPersona"])
        {
            Switches =
            [
                new(AccountLockHost.DialogSwitch, nameof(WorkbenchStrings.AccountLockSwitchDialog),
                [
                    new("lock", nameof(WorkbenchStrings.AccountLockDialogLock)),
                    new(AccountLockHost.Unlock, nameof(WorkbenchStrings.AccountLockDialogUnlock)),
                    new(AccountLockHost.UnlockLast, nameof(WorkbenchStrings.AccountLockDialogUnlockLast))
                ])
            ]
        },
        new("sign-up",
            nameof(WorkbenchStrings.AppSignUpTitle),
            nameof(WorkbenchStrings.AppSignUpDescription),
            BitIconName.AddFriend,
            typeof(SignUpHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitTextField", "BitPivot", "BitButton", "BitLink"])
        {
            AppPageType = typeof(SignUpPage),
            Switches =
            [
                new(SignInHost.SignUpSwitch, nameof(WorkbenchStrings.SignInSwitchSignUp),
                [
                    new(SignInHost.SignUpOpen, nameof(WorkbenchStrings.SignInSignUpOpen)),
                    new(SignInHost.SignUpClosed, nameof(WorkbenchStrings.SignInSignUpClosed))
                ])
            ]
        },
        new("confirm",
            nameof(WorkbenchStrings.AppConfirmTitle),
            nameof(WorkbenchStrings.AppConfirmDescription),
            BitIconName.MailCheck,
            typeof(ConfirmPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitOtpInput", "BitPivot", "BitButton"]),
        new("forgot-password",
            nameof(WorkbenchStrings.AppForgotPasswordTitle),
            nameof(WorkbenchStrings.AppForgotPasswordDescription),
            BitIconName.Permissions,
            typeof(ForgotPasswordPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitTextField", "BitPivot", "BitButton"]),
        new("reset-password",
            nameof(WorkbenchStrings.AppResetPasswordTitle),
            nameof(WorkbenchStrings.AppResetPasswordDescription),
            BitIconName.PasswordField,
            typeof(ResetPasswordPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitOtpInput", "BitTextField", "BitPhoneInput", "BitButton"])
        {
            Switches =
            [
                new(WorkbenchIdentityController.ResetSwitch, nameof(WorkbenchStrings.SignInSwitchAnswer),
                [
                    new("changed", nameof(WorkbenchStrings.ResetPasswordChanged)),
                    new(WorkbenchIdentityController.ExpiredCode, nameof(WorkbenchStrings.ResetPasswordExpiredCode)),
                    new(WorkbenchIdentityController.TwoStepOn, nameof(WorkbenchStrings.SignInAnswerTwoStep))
                ])
            ]
        },
        new("home",
            nameof(WorkbenchStrings.AppHomeTitle),
            nameof(WorkbenchStrings.AppHomeDescription),
            BitIconName.Home,
            typeof(HomePage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitCard", "BitButton", "BitIcon"])
        {
            //#if (module == "Sales")
            Switches = StoreSwitches.Home
            //#endif
        },
        //#if (IsInsideProjectTemplate == true)
        // The Sales module's home page on its own: a project has one module, while the template's own home page shows them all.
        new("store-home",
            nameof(WorkbenchStrings.AppStoreHomeTitle),
            nameof(WorkbenchStrings.AppStoreHomeDescription),
            BitIconName.Shop,
            typeof(StoreHome),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitCard", "BitSearchBox", "BitRating", "BitInfiniteScrolling"])
        {
            Switches = StoreSwitches.Home
        },
        //#endif
        //#if (module == "Admin")
        new("categories",
            nameof(WorkbenchStrings.AppCategoriesTitle),
            nameof(WorkbenchStrings.AppCategoriesDescription),
            BitIconName.BuildQueue,
            typeof(CategoriesPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDataGrid", "BitDialog", "BitButton"])
        {
            Switches =
            [
                WorkbenchSampleRows.PageSwitch,
                new(WorkbenchCategoryController.AnswerSwitch, nameof(WorkbenchStrings.SignInSwitchAnswer),
                [
                    new("saved", nameof(WorkbenchStrings.AppCategoriesAnswerSaved)),
                    new(WorkbenchCategoryController.ChangedMeanwhile, nameof(WorkbenchStrings.AppCategoriesAnswerChanged))
                ])
            ]
        },
        new("add-product",
            nameof(WorkbenchStrings.AppAddProductTitle),
            nameof(WorkbenchStrings.AppAddProductDescription),
            BitIconName.Add,
            typeof(ProductFormHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitTextField", "BitRichTextEditor", "BitFileUpload", "BitSortable"])
        {
            AppPageType = typeof(AddOrEditProductPage),
            Switches =
            [
                new(ProductFormHost.ProductSwitch, nameof(WorkbenchStrings.AppProductTitle),
                [
                    new("edit", nameof(WorkbenchStrings.AppAddProductEdit)),
                    new(ProductFormHost.NewProduct, nameof(WorkbenchStrings.AppAddProductNew))
                ])
            ]
        },
        //#endif
        //#if (module == "Sales")
        new("product",
            nameof(WorkbenchStrings.AppProductTitle),
            nameof(WorkbenchStrings.AppProductDescription),
            BitIconName.Product,
            // The app's own page, on the first product of the sample catalog unless its switch picks another.
            typeof(ClientPages.ProductPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitCard", "BitRating", "BitShimmer"])
        {
            RouteValues = new Dictionary<string, object?> { ["Id"] = 1 },
            Switches = StoreSwitches.Product
        },
        new("coming-soon",
            nameof(WorkbenchStrings.AppComingSoonTitle),
            nameof(WorkbenchStrings.AppComingSoonDescription),
            BitIconName.Clock,
            typeof(ClientPages.ComingSoonPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitCard", "BitButton", "BitLink"]),
        //#endif
        //#if (sample == true && offlineDb != true)
        new("todo",
            nameof(WorkbenchStrings.AppTodoTitle),
            nameof(WorkbenchStrings.AppTodoDescription),
            BitIconName.ToDoLogoOutline,
            typeof(ClientPages.TodoPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitTextField", "BitPivot", "BitDropdown", "BitButton"])
        {
            Switches = [WorkbenchSampleRows.PageSwitch]
        },
        //#endif
        //#if (offlineDb == true)
        new(OfflineTodoHost.PageKey,
            nameof(WorkbenchStrings.AppOfflineTodoTitle),
            nameof(WorkbenchStrings.AppOfflineTodoDescription),
            BitIconName.ToDoLogoOutline,
            typeof(OfflineTodoHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitTextField", "BitPivot", "BitDropdown", "BitPullToRefresh"])
        {
            AppPageType = typeof(ClientPages.OfflineTodoPage),
            Switches =
            [
                new(OfflineTodoHost.SyncSwitch, nameof(WorkbenchStrings.OfflineTodoSwitchSync),
                [
                    new(OfflineTodoHost.Synced, nameof(WorkbenchStrings.OfflineTodoCaseSynced)),
                    new(OfflineTodoHost.Offline, nameof(WorkbenchStrings.OfflineTodoCaseOffline)),
                    new(OfflineTodoHost.NeedsDecision, nameof(WorkbenchStrings.OfflineTodoCaseDecision))
                ]),
                WorkbenchSampleRows.PageSwitch
            ]
        },
        //#endif
        new("terms",
            nameof(WorkbenchStrings.AppTermsTitle),
            nameof(WorkbenchStrings.AppTermsDescription),
            BitIconName.EntityExtraction,
            typeof(ClientPages.TermsPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitCard", "BitText", "BitLink"]),
        new("not-found",
            nameof(WorkbenchStrings.AppNotFoundTitle),
            nameof(WorkbenchStrings.AppNotFoundDescription),
            BitIconName.Unknown,
            typeof(ClientPages.NotFoundPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitText", "BitButton"]),
        new(ErrorCardHost.PageKey,
            nameof(WorkbenchStrings.ErrorCardTitle),
            nameof(WorkbenchStrings.ErrorCardDescription),
            BitIconName.StatusErrorFull,
            typeof(ErrorCardHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitErrorBoundary", "BitButton"])
        {
            HasAppShell = false,
            HasAppTheme = true,
            Switches =
            [
                new(ErrorCardHost.ErrorSwitch, nameof(WorkbenchStrings.ErrorCardSwitch),
                [
                    new(ErrorCardHost.UnknownError, nameof(WorkbenchStrings.ErrorCardUnknown)),
                    new(ErrorCardHost.KnownError, nameof(WorkbenchStrings.ErrorCardKnown))
                ])
            ]
        },
        new("app-settings",
            nameof(WorkbenchStrings.AppAppSettingsTitle),
            nameof(WorkbenchStrings.AppAppSettingsDescription),
            BitIconName.Settings,
            typeof(AppSettingsPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitNumberField", "BitDropdown", "BitPivot", "BitTextField"]),
        new("roles",
            nameof(WorkbenchStrings.AppRolesTitle),
            nameof(WorkbenchStrings.AppRolesDescription),
            BitIconName.WorkforceManagement,
            typeof(RolesPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDialog", "BitTextField", "BitShimmer", "BitButton"]),
        new("users",
            nameof(WorkbenchStrings.AppUsersTitle),
            nameof(WorkbenchStrings.AppUsersDescription),
            BitIconName.SecurityGroup,
            typeof(UsersPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitPersona", "BitPivot", "BitCard", "BitButton"]),
        new("oauth-clients",
            nameof(WorkbenchStrings.AppOAuthClientsTitle),
            nameof(WorkbenchStrings.AppOAuthClientsDescription),
            BitIconName.PlugConnected,
            typeof(OAuthClientsPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitTag", "BitButton", "BitRollingSquareLoading"]),
        new("oauth-consent",
            nameof(WorkbenchStrings.AppOAuthConsentTitle),
            nameof(WorkbenchStrings.AppOAuthConsentDescription),
            BitIconName.Shield,
            typeof(ConsentPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitMessage", "BitProgress", "BitButton"])
        {
            Switches =
            [
                new(WorkbenchOAuthController.CaseSwitch, nameof(WorkbenchStrings.OAuthSwitchCase),
                [
                    new("known", nameof(WorkbenchStrings.OAuthCaseKnown)),
                    new(WorkbenchOAuthController.DeniedScopeCase, nameof(WorkbenchStrings.OAuthCaseDeniedScope)),
                    new(WorkbenchOAuthController.SelfDescribedCase, nameof(WorkbenchStrings.OAuthCaseSelfDescribed)),
                    new(WorkbenchOAuthController.TwoFactorCase, nameof(WorkbenchStrings.OAuthCaseTwoFactor)),
                    new(WorkbenchOAuthController.DevMcpCase, nameof(WorkbenchStrings.OAuthCaseDevMcp))
                ]),
                ConfirmSwitch()
            ]
        },
        //#if (signalR == true)
        new("system-prompts",
            nameof(WorkbenchStrings.AppSystemPromptsTitle),
            nameof(WorkbenchStrings.AppSystemPromptsDescription),
            BitIconName.TextDocumentSettings,
            typeof(ClientPages.SystemPromptsPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitMarkdownEditor", "BitPivot", "BitSticky", "BitButton"]),
        new(SupportRequestsHost.PageKey,
            nameof(WorkbenchStrings.AppSupportRequestsTitle),
            nameof(WorkbenchStrings.AppSupportRequestsDescription),
            BitIconName.Contact,
            // The app's own page, on the sample requests (See SupportRequestsHost).
            typeof(SupportRequestsHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDataGrid", "BitPanel", "BitMarkdownEditor", "BitDialog"])
        {
            AppPageType = typeof(SupportRequestsPage),
            Switches =
            [
                new(SupportRequestsHost.OpenSwitch, nameof(WorkbenchStrings.SupportRequestsOpen),
                [
                    new("closed", nameof(WorkbenchStrings.AuditPanelClosed)),
                    new(SupportRequestsHost.Waiting, nameof(WorkbenchStrings.SupportRequestsOpenWaiting)),
                    new(SupportRequestsHost.PhoneOnly, nameof(WorkbenchStrings.SupportRequestsOpenPhone)),
                    new(SupportRequestsHost.Answered, nameof(WorkbenchStrings.SupportRequestsOpenAnswered))
                ])
            ]
        },
        //#endif
        //#if (multitenant == true)
        new("all-tenants",
            nameof(WorkbenchStrings.AppAllTenantsTitle),
            nameof(WorkbenchStrings.AppAllTenantsDescription),
            BitIconName.Org,
            typeof(ManageAllTenantsPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDataGrid", "BitToggle", "BitButton"])
        {
            Switches = [ConfirmSwitch()]
        },
        new("my-tenants",
            nameof(WorkbenchStrings.AppMyTenantsTitle),
            nameof(WorkbenchStrings.AppMyTenantsDescription),
            BitIconName.Org,
            typeof(ManageMyTenantsPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitAccordionList", "BitTextField", "BitButton"])
        {
            Switches =
            [
                new(TenantSamples.Switch, nameof(WorkbenchStrings.AppMyTenantsTitle),
                [
                    new(TenantSamples.EveryKindCase, nameof(WorkbenchStrings.MyTenantsEveryKind)),
                    new(TenantSamples.InvitedCase, nameof(WorkbenchStrings.NotAuthorizedCaseInvited)),
                    new(TenantSamples.NoneCase, nameof(WorkbenchStrings.NotAuthorizedCaseNoTenants)),
                    new(TenantSamples.ManyCase, nameof(WorkbenchStrings.NotAuthorizedCaseManyTenants))
                ]),
                ConfirmSwitch()
            ]
        },
        //#endif
        new("diagnostic",
            nameof(WorkbenchStrings.AppDiagnosticTitle),
            nameof(WorkbenchStrings.AppDiagnosticDescription),
            BitIconName.DiagnosticDataViewerApp,
            typeof(DiagnosticReport),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitButton", "BitSeparator", "BitText"]),
        new("landing",
            nameof(WorkbenchStrings.LandingTitle),
            nameof(WorkbenchStrings.LandingDescription),
            BitIconName.Globe,
            typeof(LandingSampleHost),
            nameof(WorkbenchStrings.CategoryLandingPages),
            ["BitTextField", "BitCheckbox", "BitPanel"],
            nameof(WorkbenchStrings.LandingCaption))
        {
            HasAppShell = false,
            Switches =
            [
                // The samples' own names, which are the same in every language
                new(LandingSampleHost.SampleSwitch, nameof(WorkbenchStrings.LandingSwitchSample), [.. LandingSampleHost.Samples.Select(site => new WorkbenchPageSwitchOption(site.Key, site.Name))]),
                new(LandingPageHost.PageSwitch, nameof(WorkbenchStrings.LandingSwitchPage),
                [
                    new("home", nameof(WorkbenchStrings.LandingPageHome)),
                    new(LandingSampleHost.PrivacyPage, nameof(WorkbenchStrings.LandingPagePrivacy)),
                    new(LandingSampleHost.ImprintPage, nameof(WorkbenchStrings.LandingPageImprint)),
                    new(LandingSampleHost.ConfirmPage, nameof(WorkbenchStrings.LandingPageConfirm)),
                    new(LandingSampleHost.UnsubscribePage, nameof(WorkbenchStrings.LandingPageUnsubscribe)),
                    new(LandingSampleHost.NotFoundPage, nameof(WorkbenchStrings.LandingPageNotFound)),
                    new(LandingSampleHost.ErrorPage, nameof(WorkbenchStrings.LandingPageError)),
                    new(LandingSampleHost.ConfirmationEmail, nameof(WorkbenchStrings.LandingPageConfirmationEmail)),
                    new(LandingSampleHost.AlreadyJoinedEmail, nameof(WorkbenchStrings.LandingPageAlreadyJoinedEmail)),
                    new(LandingSampleHost.LaunchEmail, nameof(WorkbenchStrings.LandingPageLaunchEmail))
                ]),
                new(WorkbenchLandingConsent.Switch, nameof(WorkbenchStrings.LandingSwitchConsent),
                [
                    new("decided", nameof(WorkbenchStrings.LandingConsentDecided)),
                    new(WorkbenchLandingConsent.FirstVisit, nameof(WorkbenchStrings.LandingConsentFirstVisit))
                ]),
                new(LandingPageHost.SuggestionSwitch, nameof(WorkbenchStrings.LandingSwitchSuggestion),
                [
                    new("hidden", nameof(WorkbenchStrings.LandingSuggestionHidden)),
                    new(LandingPageHost.SuggestionShown, nameof(WorkbenchStrings.LandingSuggestionShown))
                ])
            ]
        }
    ];

    /// <summary>The page with this key, ignoring case, or null.</summary>
    public static WorkbenchPageInfo? Find(string? key) => Pages.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
}
