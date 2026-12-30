using Bit.Fabric.Client.Core.Components.Layout.Diagnostic;
using Bit.Fabric.Client.Core.Components.Pages.Identity;
using Bit.Fabric.Client.Core.Components.Pages.Identity.SignIn;
using Bit.Fabric.Client.Core.Components.Pages.Identity.SignUp;
using Bit.Fabric.Client.Core.Components.Pages.Licensing;
using Bit.Fabric.Client.Core.Components.Pages.Management;
using Bit.Fabric.Client.Core.Components.Pages.Management.BackgroundJobs;
using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Client.Core.Components.Pages.OAuth;
using Bit.Fabric.Client.Core.Components.Pages.Settings;
using Bit.Fabric.Client.Core.Components.Pages.Status;
using Bit.Fabric.Client.Core.Components.Pages.Tenants;
using Bit.Fabric.Workbench.Components.Pages.AppPages.AiChat;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Audit;
using Bit.Fabric.Workbench.Components.Pages.AppPages.BackgroundJobs;
using Bit.Fabric.Workbench.Components.Pages.AppPages.BackgroundJobs.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Chatbot;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Licensing;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Licensing.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.OAuth.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Settings.Data;
using ClientPages = Bit.Fabric.Client.Core.Components.Pages;

[assembly: System.Reflection.Metadata.MetadataUpdateHandler(typeof(Bit.Fabric.Workbench.Infrastructure.Services.WorkbenchPageCatalog))]

namespace Bit.Fabric.Workbench.Infrastructure.Services;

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

    /// <summary>What VS Code and the sample project have, for the two pages of bit's VS Code extension.</summary>
    private static WorkbenchPageSwitch[] ExtensionSwitches =>
    [
        new(Components.Pages.VsCodeExtension.VsCodeStandIn.WorkbenchSwitch, "Workbench",
        [
            new(Components.Pages.VsCodeExtension.VsCodeStandIn.WorkbenchRunning, "Running, and a worktree's stopped"),
            new(Components.Pages.VsCodeExtension.VsCodeStandIn.WorkbenchBusy, "Months in: 20 boards, 50 pages, 5 tasks"),
            new(Components.Pages.VsCodeExtension.VsCodeStandIn.WorkbenchStopped, "Stopped, both seen running before"),
            new(Components.Pages.VsCodeExtension.VsCodeStandIn.WorkbenchNone, "Never ran")
        ]),
        new(Components.Pages.VsCodeExtension.VsCodeStandIn.AisSwitch, "AI extensions",
        [
            new(Components.Pages.VsCodeExtension.VsCodeStandIn.AisInstalled, "Claude Code and Codex, as bit new installs them"),
            new(Components.Pages.VsCodeExtension.VsCodeStandIn.AisNone, "Only VS Code's own Copilot")
        ]),
        new(Components.Pages.VsCodeExtension.VsCodeStandIn.LicenseSwitch, "License",
        [
            new(Components.Pages.VsCodeExtension.VsCodeStandIn.LicenseSilent, "Nothing to say about it"),
            new(Components.Pages.VsCodeExtension.VsCodeStandIn.LicenseMissing, "None yet")
        ])
    ];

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
                    new("theming", nameof(WorkbenchStrings.ThemeTheming))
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
        new("assistant",
            nameof(WorkbenchStrings.AssistantTitle),
            nameof(WorkbenchStrings.AssistantDescription),
            BitIconName.ChatBot,
            typeof(AssistantPage),
            nameof(WorkbenchStrings.CategoryAi),
            ["BitAiChat", "BitAiConversationList", "BitAiToolCallView", "BitAiGenerativeUiView", "BitAiArtifactView"],
            nameof(WorkbenchStrings.AssistantCaption)),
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
            nameof(WorkbenchStrings.AiChatButtonCaption))
        {
            HasAppShell = false,
            HasDeviceStatusBar = false,
            DefaultViews = "device=custom&size=640x480&frame=false"
        },
        // The app's own settings page, rendered from Client.Core on the view's sample account (Pages/AppPages/Settings/Data).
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
                    new(PageUrls.SettingsSections.Activity, "Your activity"),
                    new(PageUrls.SettingsSections.Privacy, nameof(WorkbenchStrings.SettingsSectionPrivacy)),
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
        new(ActivityLogHost.PageKey,
            "Activity log",
            "Management > Activity log: who in the team did what to its projects, alerts, status pages, incidents, settings and members, and when, with filters and each row's details",
            BitIconName.FullHistory,
            // The app's own page, on the activity log's sample rows (See ActivityLogHost).
            typeof(ActivityLogHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDataGrid", "BitDropdown", "BitPanel", "BitTag"],
            "Who did what, and when")
        {
            AppPageType = typeof(ActivityLogPage),
            Switches =
            [
                new(ActivityLogHost.RowSwitch, "Row details",
                [
                    new("closed", "Closed"),
                    new(ActivityLogHost.Open, "Open")
                ])
            ]
        },
        new(BackgroundJobsHost.PageKey,
            "Background jobs",
            "Management > Background jobs: the app's jobs counted and charted by state, each state's list with a job's details, Retry and Delete, the recurring jobs with Run now, and the servers that run them",
            BitIconName.TaskManager,
            // The app's own page, on the sample jobs (See BackgroundJobsHost).
            typeof(BackgroundJobsHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDataGrid", "BitChart", "BitPanel", "BitTimeline"],
            "What waits, runs, succeeded and failed")
        {
            AppPageType = typeof(BackgroundJobsPage),
            Switches =
            [
                new(BackgroundJobsSamples.FailuresSwitch, "Failures",
                [
                    new(BackgroundJobsSamples.SomeFailures, "A few"),
                    new(BackgroundJobsSamples.NoFailures, "None"),
                    new(BackgroundJobsSamples.ManyFailures, "A bad hour")
                ]),
                new(BackgroundJobsSamples.ServersSwitch, "Servers",
                [
                    new(BackgroundJobsSamples.ServersRunning, "Two running"),
                    new(BackgroundJobsSamples.ServersStopped, "None running")
                ]),
                new(BackgroundJobsHost.JobSwitch, "Job details",
                [
                    new("closed", "Closed"),
                    new(BackgroundJobsHost.Open, "A failed job")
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
            AppPageType = typeof(ClientPages.NotAuthorizedPage),
            Switches =
            [
                // One per case of the app's page, each ending on the page it kept back; the check before it is the Loading data state.
                new(NotAuthorizedHost.CaseSwitch, nameof(WorkbenchStrings.NotAuthorizedSwitchCase),
                [
                    new(NotAuthorizedHost.NoTenantCase, nameof(WorkbenchStrings.NotAuthorizedCaseNoTenant)),
                    new(NotAuthorizedHost.InvitedCase, nameof(WorkbenchStrings.NotAuthorizedCaseInvited)),
                    new(NotAuthorizedHost.ManyTenantsCase, nameof(WorkbenchStrings.NotAuthorizedCaseManyTenants)),
                    new(NotAuthorizedHost.NoTenantsCase, nameof(WorkbenchStrings.NotAuthorizedCaseNoTenants)),
                    new(NotAuthorizedHost.DisabledCase, nameof(WorkbenchStrings.NotAuthorizedCaseDisabled)),
                    new(NotAuthorizedHost.OtherTenantCase, nameof(WorkbenchStrings.NotAuthorizedCaseOtherTenant)),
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
        // The app's own pages, named directly and shown on the stand-ins of their controllers (Components/Pages/AppPages/*/Data).
        new(SignInHost.PageKey,
            "Sign in",
            "The app's own sign-in page: password, emailed code, passkey and the two-step code, each step on demo answers",
            BitIconName.Signin,
            typeof(SignInHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitTextField", "BitOtpInput", "BitPivot", "BitButton"],
            "Sign in your way")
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
            "Sign up",
            "The app's own sign-up page, by email or phone, with its external sign-in buttons",
            BitIconName.AddFriend,
            typeof(SignUpHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitTextField", "BitPivot", "BitButton"],
            "Start in a minute")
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
            "Confirm",
            "The app's own page that confirms a new account's email or phone with the code sent to it",
            BitIconName.MailCheck,
            typeof(ConfirmPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitOtpInput", "BitPivot", "BitButton"],
            "One code, and you are in"),
        new("forgot-password",
            "Forgot password",
            "The app's own page that sends a reset code to an email or a phone",
            BitIconName.Permissions,
            typeof(ForgotPasswordPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitTextField", "BitPivot", "BitButton"],
            "Back in without a password"),
        new("reset-password",
            "Reset password",
            "The app's own page that sets a new password with the reset code",
            BitIconName.PasswordField,
            typeof(ResetPasswordPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitOtpInput", "BitTextField", "BitButton"],
            "A new password, safely")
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
        new("licenses",
            "Licenses",
            "The app's Licenses page: every license of the user's teams, one in each state, with the prompt that puts it in a project",
            BitIconName.Certificate,
            typeof(LicensesPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitShimmer", "BitTag", "BitButton"],
            "Every license, in one place"),
        new("license",
            "License",
            "The app's page a link of bit CLI opens to license a project: for the user's team, one of several or a new one, licensed, refused, and at a link that can't work",
            BitIconName.Ribbon,
            typeof(LicenseHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDropdown", "BitTextField", "BitButton", "BitMessage"],
            "A license in a click")
        {
            AppPageType = typeof(LicensePage),
            Switches =
            [
                new(WorkbenchLicenseController.TeamsSwitch, "Teams",
                [
                    new("one", "In one team"),
                    new(WorkbenchLicenseController.SeveralTeams, "In several teams"),
                    new(WorkbenchLicenseController.NoTeam, "In no team yet")
                ]),
                new(WorkbenchLicenseController.FreeLicenseSwitch, "Free license",
                [
                    new("left", "Not used yet"),
                    new(WorkbenchLicenseController.FreeLicenseUsed, "Used for another project")
                ]),
                new(LicenseHost.PressSwitch, "Pressed",
                [
                    new("nothing", "Nothing"),
                    new(LicenseHost.Pressed, "Get the free license")
                ]),
                new(LicenseHost.LinkSwitch, "Link",
                [
                    new("whole", "From a bit that waits"),
                    new(LicenseHost.LinkWithoutCode, "Nothing waits for the license"),
                    new(LicenseHost.LinkWithoutCommit, "Without a first commit"),
                    new(LicenseHost.LinkWithAnotherName, "With a name bit never gives"),
                    new(LicenseHost.NoLink, "Opened without the link")
                ])
            ]
        },
        new("not-found",
            "Not found",
            "The app's own page for an address it doesn't have",
            BitIconName.Unknown,
            typeof(ClientPages.NotFoundPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitText", "BitButton"],
            "Nothing here"),
        new(ErrorCardHost.PageKey,
            nameof(WorkbenchStrings.ErrorCardTitle),
            nameof(WorkbenchStrings.ErrorCardDescription),
            BitIconName.StatusErrorFull,
            typeof(ErrorCardHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitErrorBoundary", "BitButton"])
        {
            HasAppShell = false,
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
            "App settings",
            "The app's own App settings page, with one setting already changed",
            BitIconName.Settings,
            typeof(AppSettingsPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitToggle", "BitNumberField", "BitPivot"],
            "Change the app without a deployment"),
        new("roles",
            "User groups",
            "The app's own User groups page, with the members, features and quotas of each group",
            BitIconName.WorkforceManagement,
            typeof(RolesPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitNav", "BitPivot", "BitCheckbox", "BitPersona"],
            "Who may do what"),
        new("users",
            "Users",
            "The app's own Users page, with each user's devices, features and quotas",
            BitIconName.SecurityGroup,
            typeof(UsersPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitNav", "BitPivot", "BitPersona"],
            "Everyone, and every device"),
        new("oauth-clients",
            "Applications",
            "The app's own page of the apps users let act for them, with how many grants each holds",
            BitIconName.PlugConnected,
            typeof(OAuthClientsPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitCard", "BitTag", "BitButton"],
            "The apps your users trust"),
        new("oauth-consent",
            "Consent",
            "The app's own page that asks the user whether an app may act for them",
            BitIconName.Shield,
            typeof(ConsentPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitCard", "BitButton", "BitPersona"],
            "Your users decide")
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
        new("system-prompts",
            "System prompts",
            "The app's own System prompts page, with the prompts its AI chat uses",
            BitIconName.TextDocumentSettings,
            typeof(ClientPages.SystemPromptsPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitNav", "BitTextField", "BitButton"],
            "What your AI is told"),
        new(SupportRequestsHost.PageKey,
            "Support requests",
            "Management > Support requests: what people asked a person for in the AI chat, the unanswered first, each opened to be answered, answered again or deleted",
            BitIconName.Contact,
            // The app's own page, on the sample requests (See SupportRequestsHost).
            typeof(SupportRequestsHost),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDataGrid", "BitPanel", "BitMarkdownEditor", "BitDialog"],
            "What people asked a person for")
        {
            AppPageType = typeof(SupportRequestsPage),
            Switches =
            [
                new(SupportRequestsHost.OpenSwitch, "Open request",
                [
                    new("closed", "Closed"),
                    new(SupportRequestsHost.Waiting, "Not answered"),
                    new(SupportRequestsHost.PhoneOnly, "Phone only"),
                    new(SupportRequestsHost.Answered, "Answered")
                ])
            ]
        },
        new("all-tenants",
            "All tenants",
            "The app's own page of every team, for global admins",
            BitIconName.Org,
            typeof(ManageAllTenantsPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitDataGrid", "BitButton"],
            "Every team")
        {
            Switches = [ConfirmSwitch()]
        },
        new("my-tenants",
            "My tenants",
            "The app's own page of the teams the user belongs to or was invited to",
            BitIconName.Org,
            typeof(ManageMyTenantsPage),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitCard", "BitButton", "BitTag"],
            "Your teams")
        {
            Switches = [ConfirmSwitch()]
        },
        new("diagnostic",
            "Diagnostic",
            "The app's own Diagnostic page, with what the server says about a request",
            BitIconName.DiagnosticDataViewerApp,
            typeof(DiagnosticReport),
            nameof(WorkbenchStrings.CategoryAppPages),
            ["BitAccordion", "BitButton"],
            "What the server sees"),
        // bitfabric.co's own pages, every page of the landing page but llms-full, which is plain text, each drawn from the
        // landing page's own component (See SitePageHost).
        new(SitePageHost.HomeKey,
            "Home page",
            "The app's home page, bitfabric.co's: the hero, then seven bands that lead a visitor to start",
            BitIconName.Home,
            typeof(HomeHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitModal", "BitAccordion", "BitToggle", "BitLink"],
            "Build with AI. Own everything."),
        // Everything every project comes with, each with its film, moved off the home page (bitfabric-internal/specs/home-page.md,
        // 2026-11-18).
        new(SitePageHost.FeaturesKey,
            "Features",
            "The app's /features page, bitfabric.co's: everything every project comes with, band by band, each feature with its film",
            BitIconName.Puzzle,
            typeof(FeaturesHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitModal", "BitProgress", "BitCarousel", "BitAccordion", "BitLink"],
            "What every project comes with"),
        // Why a real app costs less (bitfabric-internal/specs/home-page.md, "The cost page", 2026-11-21), the app's own page
        new(SitePageHost.CostKey,
            "Why it costs less",
            "The app's /cost page, bitfabric.co's: judge the cost of your project, not the price of a token, in three steps. Tokens per task, with Anthropic's own figures as the example, tokens per project, where much is already built and rework is cut, so the project costs less",
            BitIconName.Lightbulb,
            typeof(CostHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitAccordion", "BitIcon", "BitLink"],
            "Judge the cost of your project"),
        // bit CLI, the tool every project is made and kept with, the app's own page; bitplatform.dev's bit CLI page leads to it
        new(SitePageHost.CliKey,
            "bit CLI",
            "The app's /cli page, bitfabric.co's: what bit CLI does for you, stage by stage, that your AI runs it for you, every command in one line, how to install it and how to check the build you run",
            BitIconName.CommandPrompt,
            typeof(CliHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitAccordion", "BitIcon", "BitLink"],
            "Your AI runs it for you"),
        // Feature Audit, the free skill that has a project's own AI check it for the features today's apps are expected to have, the app's own page
        new(SitePageHost.FeatureAuditKey,
            "Feature Audit",
            "The app's /feature-audit page, bitfabric.co's: the free skill your own AI agent runs to find what your app is missing, why it matters now, what it checks, that your code stays yours, how to install and run it, and a QR code of the page",
            BitIconName.CheckList,
            typeof(FeatureAuditHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitPivot", "BitAccordion", "BitIcon", "BitImage"],
            "Apps have a new standard"),
        // Competing directions for bitfabric.co's home page, to compare with the app's own (app-home) and with each other (2026-11-19)
        new(Bit.Fabric.Workbench.Components.Pages.HomeDirections.HomeDirectionsPage.Key,
            "Home page directions",
            "Four complete home pages for bitfabric.co, side by side with the app's own: trust first for a careful European buyer, answer first for AI answer engines and search, production-ready to the euro, and nothing to promise. Placeholders mark what isn't known yet",
            BitIconName.Home,
            typeof(Bit.Fabric.Workbench.Components.Pages.HomeDirections.HomeDirectionsPage),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitAccordion", "BitTag", "BitModal", "BitToggle"],
            "Your app, your server, your AI")
        {
            Variants =
            [
                new(Bit.Fabric.Workbench.Components.Pages.HomeDirections.HomeDirectionsPage.TrustKey, "1. Trust first: who we are, what we see"),
                new(Bit.Fabric.Workbench.Components.Pages.HomeDirections.HomeDirectionsPage.AnswersKey, "2. Answer first: quoted by AI and search"),
                new(Bit.Fabric.Workbench.Components.Pages.HomeDirections.HomeDirectionsPage.EuroKey, "3. Day one, to the euro"),
                new(Bit.Fabric.Workbench.Components.Pages.HomeDirections.HomeDirectionsPage.PromiseKey, "4. Nothing to promise")
            ]
        },
        new(SitePageHost.NewProjectKey,
            nameof(WorkbenchStrings.NewProjectTitle),
            nameof(WorkbenchStrings.NewProjectDescription),
            BitIconName.Rocket,
            typeof(NewProjectHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitChoiceGroup", "BitToggle", "BitPanel", "BitAccordionList"],
            nameof(WorkbenchStrings.NewProjectCaption)),
        // The page for a project that already exists (bitfabric-internal/specs/getting-started.md, 2026-11-18): a teammate's, or
        // one on another computer
        new(SitePageHost.SetupProjectKey,
            "Set up an existing project",
            "The app's page that sets up a project that already exists: its repository's address, the computer and its apps, then the one line that clones it and gets it ready",
            BitIconName.CloudDownload,
            typeof(SetupProjectHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitTextField", "BitChoiceGroup", "BitToggle", "BitMessage"],
            "Your project, on any computer"),
        new(SitePageHost.PricingKey,
            nameof(WorkbenchStrings.SitePricingTitle),
            nameof(WorkbenchStrings.SitePricingDescription),
            BitIconName.Savings,
            typeof(PricingHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitAccordion", "BitTag", "BitIcon", "BitLink"],
            nameof(WorkbenchStrings.SitePricingCaption)),
        // The comparisons and the AI agents' pages: an entry for each hub and the pages under it, as one component draws them all,
        // the Page switch picking the address.
        new(SitePageHost.CompareKey,
            nameof(WorkbenchStrings.SiteCompareTitle),
            nameof(WorkbenchStrings.SiteCompareDescription),
            BitIconName.BranchCompare,
            typeof(CompareHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitAccordion", "BitIcon", "BitLink"],
            nameof(WorkbenchStrings.SiteCompareCaption))
        {
            Switches = [new(SitePageHost.PageSwitch, nameof(WorkbenchStrings.SiteSwitchPage), [.. SitePageHost.ComparePages.Select(page => new WorkbenchPageSwitchOption(page.Value, page.TextKey))])]
        },
        new(SitePageHost.ForKey,
            nameof(WorkbenchStrings.SiteForTitle),
            nameof(WorkbenchStrings.SiteForDescription),
            BitIconName.Robot,
            typeof(ForHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitAccordion", "BitIcon", "BitLink"],
            nameof(WorkbenchStrings.SiteForCaption))
        {
            Switches = [new(SitePageHost.PageSwitch, nameof(WorkbenchStrings.SiteSwitchPage), [.. SitePageHost.ForPages.Select(page => new WorkbenchPageSwitchOption(page.Value, page.TextKey))])]
        },
        new(SitePageHost.TrustKey,
            nameof(WorkbenchStrings.SiteTrustTitle),
            nameof(WorkbenchStrings.SiteTrustDescription),
            BitIconName.Shield,
            typeof(TrustHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitIcon", "BitLink"],
            nameof(WorkbenchStrings.SiteTrustCaption)),
        new(SitePageHost.AboutKey,
            nameof(WorkbenchStrings.SiteAboutTitle),
            nameof(WorkbenchStrings.SiteAboutDescription),
            BitIconName.Info,
            typeof(AboutHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitText"],
            nameof(WorkbenchStrings.SiteAboutCaption)),
        new(SitePageHost.ReleasesKey,
            nameof(WorkbenchStrings.SiteReleasesTitle),
            nameof(WorkbenchStrings.SiteReleasesDescription),
            BitIconName.ProductRelease,
            typeof(ReleasesHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitTag", "BitLink", "BitButton"],
            nameof(WorkbenchStrings.SiteReleasesCaption))
        {
            Switches =
            [
                new(SitePageHost.PageSwitch, nameof(WorkbenchStrings.SiteSwitchPage),
                [
                    new(SitePageHost.EveryVersionPage, nameof(WorkbenchStrings.SiteReleasesEvery)),
                    new(SitePageHost.ReleasePage, nameof(WorkbenchStrings.SiteReleasesRelease)),
                    new(SitePageHost.PrereleasePage, nameof(WorkbenchStrings.SiteReleasesPrerelease))
                ])
            ]
        },
        new(SitePageHost.TermsKey,
            nameof(WorkbenchStrings.SiteTermsTitle),
            nameof(WorkbenchStrings.SiteTermsDescription),
            BitIconName.EntityExtraction,
            typeof(TermsHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitCard", "BitText", "BitLink"],
            nameof(WorkbenchStrings.SiteTermsCaption)),
        new(SitePageHost.OpenSourceLicensesKey,
            nameof(WorkbenchStrings.SiteLicensesTitle),
            nameof(WorkbenchStrings.SiteLicensesDescription),
            BitIconName.OpenSource,
            typeof(OpenSourceLicensesHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitCard", "BitTag", "BitLink"],
            nameof(WorkbenchStrings.SiteLicensesCaption)),
        new(SitePageHost.NotFoundKey,
            nameof(WorkbenchStrings.SiteNotFoundTitle),
            nameof(WorkbenchStrings.SiteNotFoundDescription),
            BitIconName.Unknown,
            typeof(SiteNotFoundHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton"],
            nameof(WorkbenchStrings.SiteNotFoundCaption)),
        // The old home page whole, in no menu: for search engines and a link the team hands out.
        new(SitePageHost.ContentsKey,
            nameof(WorkbenchStrings.SiteContentsTitle),
            nameof(WorkbenchStrings.SiteContentsDescription),
            BitIconName.PageList,
            typeof(ContentsHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitButton", "BitModal", "BitAccordion", "BitLink"],
            nameof(WorkbenchStrings.SiteContentsCaption)),
        // The app's growth page (bitfabric-internal/specs/growth.md), rendered from Client.Core on made-up sample worlds,
        // counted the way the server counts (Components/Pages/Growth/Data).
        new("growth",
            "Growth",
            "The app's growth page for global admins: projects made each day, Trials that became Licenses and how fast, licensed projects in production and the teams behind them, and a Projects tab of the projects made in the period, on made-up sample data",
            BitIconName.AreaChart,
            typeof(Bit.Fabric.Workbench.Components.Pages.Growth.GrowthHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitChart", "BitButtonGroup", "BitShimmer", "BitEmptyState", "BitPivot", "BitInfiniteScrolling", "BitTag"],
            "Projects and licenses, over time")
        {
            AppPageType = typeof(Bit.Fabric.Client.Core.Components.Pages.Management.Growth.GrowthPage),
            Switches =
            [
                new(Bit.Fabric.Workbench.Components.Pages.Growth.Data.GrowthSamples.HistorySwitch, "History",
                [
                    new(Bit.Fabric.Workbench.Components.Pages.Growth.Data.GrowthSamples.Months, "Months of growth"),
                    new(Bit.Fabric.Workbench.Components.Pages.Growth.Data.GrowthSamples.FirstDay, "A first day"),
                    new(Bit.Fabric.Workbench.Components.Pages.Growth.Data.GrowthSamples.SlowWeek, "A slow week")
                ])
            ]
        },
        // Monitoring (bitfabric-internal/specs/monitoring.md): the app's own pages, rendered from Client.Core on the sample world of
        // Components/Pages/Monitoring/Data, so QA sees every state of what ships. Texts are literals, as the Workbench's own.
        new("projects",
            "Projects",
            "The app's projects page: each app with its health, its last 30 days and its scans, filtered and searched; no team yet, none yet, or signed out",
            BitIconName.Health,
            typeof(ProjectsHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitTag", "BitShimmer", "BitImage", "BitSearchBox"],
            "Every part of your app, watched")
        {
            AppPageType = typeof(ProjectsPage),
            Switches =
            [
                new(ProjectsHost.AmountSwitch, "Projects",
                [
                    new("some", "Eight, in every state, and one not watched yet"),
                    new("many", "Fourteen, as an agency has, and one not watched yet")
                ]),
                new(ProjectsHost.TabSwitch, "Tab",
                [
                    new("projects", "Projects"),
                    new(ProjectsHost.LicensesTab, "Licenses")
                ]),
                new(ProjectsHost.TeamSwitch, "Team",
                [
                    new("yes", "In a team"),
                    new(ProjectsHost.NoTeam, "No team yet")
                ])
            ]
        },
        new("project-connect",
            "Add a project",
            "The app's add page: the app's address, what bit Fabric finds there, the approval in the customer's own app and the first checks",
            BitIconName.Add,
            typeof(ProjectConnectHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitTextField", "BitMessage", "BitRingLoading", "BitTag"],
            "Connected in a minute, without touching your code")
        {
            AppPageType = typeof(AddProjectPage),
            Switches =
            [
                new(ProjectConnectHost.CaseSwitch, "Case",
                [
                    new("start", "Typing the address"),
                    new(ProjectConnectHost.FoundCase, "Found at the address"),
                    new("static", "Found, its report on its server"),
                    new("unknown-version", "Found, version unknown"),
                    new(ProjectConnectHost.JoiningCase, "Adding an environment to a project"),
                    new(ProjectConnectHost.TakenCase, "Adding an environment, its name taken"),
                    new("not-bit", "No bit app there"),
                    new("unreachable", "The address doesn't answer"),
                    new(WorkbenchApprovalNavigation.ApprovingCase, "Approving in the app"),
                    new(WorkbenchApprovalNavigation.DeclinedCase, "The approval was declined"),
                    new("callback", "Back from the approval, approved"),
                    new(ProjectConnectHost.DeclinedCallbackCase, "Back from the approval, declined"),
                    new(ProjectConnectHost.ReconnectCase, "Reconnecting an app"),
                    new(ProjectConnectHost.ConnectedCase, "Connected, readings arriving"),
                    new(ProjectConnectHost.AllInCase, "Connected, every location in"),
                    new(ProjectConnectHost.BlockedCase, "Connected, notifications blocked"),
                    new(ProjectConnectHost.ProblemsCase, "Connected, a part and locations failing"),
                    new(ProjectConnectHost.NoReportCase, "Connected, no report read yet")
                ])
            ]
        },
        new("project-ops",
            "A project",
            "The app's project page: health, history, incidents, performance, scans, SLA, locations, status page, alerts, deployments and settings",
            BitIconName.ServerProcesses,
            typeof(ProjectOpsHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitPivot", "BitResourceTimeline", "BitChart", "BitTimeline", "BitAccordion"],
            "What happened, part by part, minute by minute")
        {
            AppPageType = typeof(ProjectPage),
            Switches =
            [
                new(ProjectOpsHost.ProjectSwitch, "Project",
                [
                    new("yourapp", "Healthy, everything set up"),
                    new("fieldnote", "Email failing, someone's on it"),
                    new("brightcart", "Down, nobody on it yet"),
                    new("ledgerline", "In maintenance"),
                    new("crewboard", "Needs reconnecting"),
                    new("brightcart-test", "Its Test needs reconnecting, its health still read"),
                    new("parcelpoint", "Just connected"),
                    new("parcelpoint-test", "Its Test just connected, no report read yet"),
                    new("inkpad", "Cache warning, parts not configured"),
                    new("stockroom", "Disconnected"),
                    new(ProjectOpsHost.UnwatchedProject, "Licensed, not watched yet")
                ]),
                new(ProjectOpsHost.TabSwitch, "Tab",
                [
                    new("overview", "Overview"),
                    new("map", "Checks map"),
                    new("history", "History"),
                    new("incidents", "Incidents"),
                    new("performance", "Performance"),
                    new("scans", "Scans"),
                    new("sla", "SLA"),
                    new("locations", "Locations"),
                    new("status", "Status page"),
                    new("alerts", "Alerts"),
                    new("deployments", "Deployments"),
                    new("settings", "Settings")
                ]),
                // What a tab shows once one of its buttons is pressed; each opens its own tab.
                new(ProjectOpsHost.PressSwitch, "Pressed",
                [
                    new("none", "Nothing yet"),
                    new("test-alert", "Alerts: a test alert sent"),
                    new("credits", "SLA: changing the credits"),
                    new("deployment-settings", "Deployments: the newest one's settings"),
                    new("disconnect", "Settings: disconnecting"),
                    new("remove", "Settings: removing it")
                ])
            ]
        },
        // A project's telemetry (bitfabric-internal/specs/monitoring.md, 2026-11-27), designed here on sample numbers before the
        // app builds it: the ready cards, the cards and alerts the customer's AI added through MCP, each deleted here.
        new(Components.Pages.ProjectTelemetry.ProjectTelemetryPage.Key,
            "Telemetry",
            "A project's telemetry: the ready cards every project gets, the cards and alerts its own AI added through MCP and the way to ask for more, arranged by dragging, sized and hidden by each person, and deleted here",
            BitIconName.Diagnostic,
            typeof(Components.Pages.ProjectTelemetry.ProjectTelemetryPage),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitSortable", "BitPopConfirm", "BitCopyButton", "BitMenuButton", "BitToggle", "BitEmptyState"],
            "Ask your AI for a card or an alert")
        {
            Variants =
            [
                new(Components.Pages.ProjectTelemetry.ProjectTelemetryPage.ByAreaKey, "1. By area, in groups that fold away"),
                new(Components.Pages.ProjectTelemetry.ProjectTelemetryPage.OneBoardKey, "2. One board, filtered by area")
            ],
            Switches =
            [
                new(Components.Pages.ProjectTelemetry.Data.TelemetryDashboardData.AiSwitch, "Your AI's",
                [
                    new("some", "Two cards and three alerts"),
                    new(Components.Pages.ProjectTelemetry.Data.TelemetryDashboardData.AiNone, "Nothing yet")
                ]),
                new(Components.Pages.ProjectTelemetry.Data.TelemetryDashboardData.AlertSwitch, "Alerts",
                [
                    new("firing", "A job alert firing"),
                    new(Components.Pages.ProjectTelemetry.Data.TelemetryDashboardData.AlertQuiet, "All quiet")
                ])
            ]
        },
        // bit's VS Code extension as it is (bitfabric-internal/specs/vscode-extension.md): its own pages, served by this
        // repository's bit CLI behind a stand-in of VS Code (See VsCodeStandIn), so a change to them shows here once bit builds
        // again. Webviews, so no app shell around them. The view in VS Code's side bar opens at the side bar's width.
        new(Components.Pages.VsCodeExtension.VsCodeExtensionPage.Key,
            "VS Code extension: the side bar",
            "bit's view in VS Code's side bar, as the extension shows it: the AI the user works with, the project's Workbench, examples to ask the AI and a link to the bit tab",
            BitIconName.Code,
            typeof(Components.Pages.VsCodeExtension.VsCodeExtensionPage),
            nameof(WorkbenchStrings.CategoryBitFabric),
            [],
            "Your AI, your Workbench, one side bar")
        {
            HasAppShell = false,
            HasDeviceStatusBar = false,
            DefaultViews = "device=custom&size=300x900&frame=false",
            Switches = ExtensionSwitches
        },
        // The bit tab, in VS Code's editor area where README.md opens; it opens at a laptop's editor width.
        new(Components.Pages.VsCodeExtension.VsCodeHomePage.Key,
            "VS Code extension: the bit tab",
            "bit's tab in VS Code's editor area, as the extension shows it: what VS Code is, picking the AI, the project's Workbench, examples to ask the AI and the settings",
            BitIconName.Code,
            typeof(Components.Pages.VsCodeExtension.VsCodeHomePage),
            nameof(WorkbenchStrings.CategoryBitFabric),
            [],
            "Everything bit does for you, in one tab")
        {
            HasAppShell = false,
            HasDeviceStatusBar = false,
            DefaultViews = "device=custom&size=1100x820&frame=false",
            Switches = ExtensionSwitches
        },
        new("status-page",
            "Status page",
            "The app's public status page on the customer's own domain: no sign-in, the visitor's language, a link to the app and following without an account",
            BitIconName.Globe,
            typeof(StatusPageHost),
            nameof(WorkbenchStrings.CategoryBitFabric),
            ["BitImage", "BitIcon", "BitText"],
            "Your customers know before they ask")
        {
            AppPageType = typeof(StatusPublicPage),
            // Served on the customer's status subdomain, so the app's bars are never around it (See StatusPageHost).
            HasAppShell = false,
            Switches =
            [
                new(StatusPageHost.ProjectSwitch, "State",
                [
                    new("yourapp", "Everything works, two languages"),
                    new("fieldnote", "Email failing"),
                    new("brightcart", "The app is down"),
                    new("ledgerline", "In maintenance"),
                    new("crewboard", "bit Fabric can't check it"),
                    new("inkpad", "Not published")
                ]),
                new(StatusPageHost.BrandSwitch, "Team's brand",
                [
                    new("none", "None set"),
                    new("teal", "Teal"),
                    new("orange", "Orange"),
                    new("yellow", "Yellow")
                ]),
                new(StatusPageHost.FollowSwitch, "Following",
                [
                    new("none", "Not yet"),
                    new("following", "Following"),
                    new("unfollowed", "Stopped following"),
                    new("denied", "The browser blocks it")
                ])
            ]
        }
    ];

    /// <summary>The page with this key, ignoring case, or null.</summary>
    public static WorkbenchPageInfo? Find(string? key) => Pages.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
}
