//+:cnd:noEmit
// [mirror] the WebView2 permission allow-list - keep in sync with:
// - src/Client/Boilerplate.Client.Maui/MauiProgram.cs (HandlePermissionRequested inside the Windows target, and HandlePermissionRequest inside the Linux one)
// Only that handler mirrors: the culture bootstrap, LogException and the PAGE_DATA_CHANGED subscription below
// deliberately differ from their MAUI counterparts, because the APIs available to each host differ.
using Velopack;

using System.Diagnostics.CodeAnalysis;

using Boilerplate.Client.Core.Components;
using Boilerplate.Client.Windows.Infrastructure.Services;
using Boilerplate.Client.Windows.Infrastructure.WebView;

using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Components.Web;

using WebView2;
using WebView2.Utilities;

namespace Boilerplate.Client.Windows;

public partial class Program
{
    [STAThread]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(HeadOutlet))]
    public static void Main(string[] args)
    {
        VelopackApp.Build().Run();

        // Two copies would each renew the one saved sign-in, and the server ends a sign-in whose replaced token comes back.
        using var openedAgain = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{Application.ExecutablePath.Replace('\\', '/')}", out var isFirstCopy);
        if (isFirstCopy is false)
        {
            openedAgain.Set();
            return;
        }

        Application.ThreadException += (_, e) => LogException(e.Exception, reportedBy: nameof(Application.ThreadException));
        AppDomain.CurrentDomain.UnhandledException += (_, e) => LogException(e.ExceptionObject, reportedBy: nameof(AppDomain.UnhandledException));
        TaskScheduler.UnobservedTaskException += (_, e) => { LogException(e.Exception, reportedBy: nameof(TaskScheduler.UnobservedTaskException)); e.SetObserved(); };

        ApplicationConfiguration.Initialize();

        AppPlatform.IsBlazorHybrid = true;
        if (AppPlatform.IsAot)
        {
            BlazorWebViewJsonContext.Include();
        }
        WebView2Utilities.Initialize();
        ITelemetryContext.Current = new WindowsTelemetryContext();

        var configurationBuilder = new ConfigurationBuilder()
            .AddClientConfigurations(clientEntryAssemblyName: typeof(Program).Assembly.GetName().Name!)
            .AddEnvironmentVariables();
        var savedAppSettings = configurationBuilder.AddSavedAppSettings<ClientWindowsSettings>();
        var configuration = configurationBuilder.Build();

        var services = new ServiceCollection();
        services.AddClientWindowsProjectServices(configuration);
        Services = services.BuildServiceProvider();

        SavedAppSettingsService.Load(savedAppSettings, () => Services.GetRequiredService<IStorageService>().GetItem(SavedAppSettingsService.StorageKey).GetAwaiter().GetResult());

        //#if (framework == 'net11.0')
        foreach (var startupValidator in Services.GetServices<IAsyncStartupValidator>())
        {
            startupValidator.ValidateAsync().GetAwaiter().GetResult();
        }
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        Services.GetService<IStartupValidator>()?.Validate();
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif

        if (CultureInfoManager.InvariantGlobalization is false)
        {
            var culture = Services.GetRequiredService<IStorageService>()
                .GetItem("Culture")
                .GetAwaiter()
                .GetResult();
            CultureInfoManager.SetCurrentCulture(
                culture ?? // 1- User settings
                CultureInfo.CurrentUICulture.Name); // 2- OS Settings
        }

        // SetColorMode has to run before the first window is created.
        var isDarkTheme = IsDarkTheme();
        Application.SetColorMode(isDarkTheme ? SystemColorMode.Dark : SystemColorMode.Classic);

        // The caption, the window behind the WebView and what WebView2 shows before the page has painted are all the
        // theme's own background, so the app does not open on one color and turn another once the page arrives.
        var backgroundColor = WindowsDeviceCoordinator.GetBackgroundColor(isDarkTheme);

        var form = new Form()
        {
            Text = "Boilerplate",
            Height = 768,
            Width = 1024,
            MinimumSize = new Size(375, 667),
            WindowState = FormWindowState.Maximized,
            BackColor = backgroundColor,
            FormCaptionBackColor = backgroundColor,
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath),
            //#if (framework == 'net11.0')
            FormRevealMode = FormRevealMode.Deferred
            //#endif
        };

        //#if (framework == 'net11.0')
        var kioskOptions = Services.GetRequiredService<ClientWindowsSettings>().Kiosk;
        var isKiosk = kioskOptions?.Enabled is true;
        // A kiosk is full screen and topmost from here on, before its window exists.
        kioskModeManagerReferenceToKeepAlive = new KioskModeManager
        {
            ContainerControl = form,
            TopMostInFullScreen = true,
            AlwaysOn = kioskOptions?.PreventSleep is true,
            ToggleFullScreenKeys = isKiosk ? Keys.None : Keys.F11,
            EscapeExitsFullScreen = isKiosk is false,
            FullScreen = isKiosk
        };

        if (isKiosk)
        {
            // Before the window is shown, and before the WebView and the app load: a key pressed while they do is as
            // much a way out as one pressed later.
            WindowsKioskGuard.Apply(form, kioskModeManagerReferenceToKeepAlive);
        }
        //#endif
        var pubSubService = Services.GetRequiredService<PubSubService>();
        pubSubHandlerReferenceToKeepAlive = pubSubService.Subscribe(ClientAppMessages.PAGE_DATA_CHANGED, async args =>
        {
            var (title, _, __) = ((string? title, string?, bool))args!;
            await form.InvokeAsync(() =>
            {
                form.Text = title ?? "Boilerplate";
            });
        });
        //#if (framework == 'net11.0')

        if (isKiosk)
        {
            // The first page the app renders is the moment it is up: whatever of the lockdown slipped while it started
            // is put back now.
            kioskAppUpHandlerReferenceToKeepAlive = pubSubService.Subscribe(ClientAppMessages.ROUTE_DATA_UPDATED, async _ =>
            {
                if (Interlocked.Exchange(ref kioskAppUpHandlerReferenceToKeepAlive, null) is not { } unsubscribe)
                    return;

                unsubscribe();
                await form.InvokeAsync(WindowsKioskGuard.Reassert);
            });
        }
        //#endif

        _ = Task.Run(async () =>
        {
            try
            {
                await ((WindowsAppUpdateService)Services.GetRequiredService<IAppUpdateService>()).Update();
            }
            catch (Exception exp)
            {
                Services.GetRequiredService<ClientExceptionHandlerBase>().Handle(exp);
            }
        });

        Environment.SetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS", $"{Environment.GetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS")} --unsafely-treat-insecure-origin-as-secure=https://0.0.0.1 --enable-notifications".Trim());

        var blazorWebView = new WindowsBlazorWebView
        {
            Dock = DockStyle.Fill,
            Services = Services,
            HostPage = @"wwwroot\index.html",
            BackColor = backgroundColor,
            DefaultBackgroundColor = backgroundColor
        };

        blazorWebView.AddRootComponent("head::after", typeof(HeadOutlet));
        blazorWebView.AddRootComponent("#app-container", typeof(Routes));

        blazorWebView.PermissionRequested += (sender, args) =>
        {
            if (args.PermissionKind is not (COREWEBVIEW2_PERMISSION_KIND.COREWEBVIEW2_PERMISSION_KIND_MICROPHONE
                         or COREWEBVIEW2_PERMISSION_KIND.COREWEBVIEW2_PERMISSION_KIND_CLIPBOARD_READ
                         or COREWEBVIEW2_PERMISSION_KIND.COREWEBVIEW2_PERMISSION_KIND_NOTIFICATIONS)) return;

            args.Handled = true;
            args.State = COREWEBVIEW2_PERMISSION_STATE.COREWEBVIEW2_PERMISSION_STATE_ALLOW;
        };
        //#if (framework == 'net11.0')

        if (isKiosk)
        {
            // A second window would be one the lockdown does not own, and its chrome is the way back to the desktop.
            blazorWebView.NewWindowRequested += (_, args) => args.Handled = true;
        }
        //#endif

        blazorWebView.WebViewInitialized += delegate
        {
            //#if (framework == 'net11.0')
            if (isKiosk)
            {
                using var webViewSettings = blazorWebView.CoreWebView2!.Settings!;
                webViewSettings.AreDefaultContextMenusEnabled = false;
                webViewSettings.AreBrowserAcceleratorKeysEnabled = false;
                webViewSettings.IsZoomControlEnabled = false;
                webViewSettings.IsSwipeNavigationEnabled = false;
                webViewSettings.IsStatusBarEnabled = false;
                blazorWebView.Controller!.AllowExternalDrop = false;
            }

            //#endif
            _ = StartBlazor(blazorWebView);
        };

        form.Controls.Add(blazorWebView);

        form.Shown += (_, _) => ThreadPool.RegisterWaitForSingleObject(openedAgain, (_, _) => form.BeginInvoke(() => WindowsForeground.BringToFront(form.Handle)), null, Timeout.Infinite, executeOnlyOnce: false);

        Application.Run(form);
    }

    /// <summary>The theme to launch with: the user's own pick, which ThemeService mirrors into IStorageService.</summary>
    private static bool IsDarkTheme()
    {
        var theme = Services!.GetRequiredService<IStorageService>()
            .GetItem(ThemeService.THEME_STORAGE_KEY)
            .GetAwaiter()
            .GetResult();

        return theme is not null
            ? theme == nameof(AppThemeType.Dark) // 1- User settings
            : Application.SystemColorMode is SystemColorMode.Dark; // 2- OS Settings
    }

    static async Task StartBlazor(WindowsBlazorWebView blazorWebView)
    {
        while (await blazorWebView.ExecuteScriptAsync("Blazor.start()") is "null")
        {
            await Task.Yield();
        }
    }

    private static void LogException(object? error, string reportedBy)
    {
        if (Services is not null && error is Exception exp)
        {
            Services.GetRequiredService<ClientExceptionHandlerBase>().Handle(exp, parameters: new()
            {
                { nameof(reportedBy), reportedBy }
            }, displayKind: AppEnvironment.IsDevelopment() ? ExceptionDisplayKind.NonInterrupting : ExceptionDisplayKind.None);
        }
        else
        {
            var errorMessage = error?.ToString() ?? "Unknown error";
            // The dialog first: this branch runs before the DI container exists, so it is the only report a WinForms
            // process launched from Explorer can make. Clipboard.SetText throws when another process is holding the
            // clipboard (and off an STA thread), which would otherwise swallow the dialog with it.
            System.Windows.Forms.MessageBox.Show(errorMessage, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            try
            {
                Clipboard.SetText(errorMessage); // so the user can paste it into a bug report
            }
            catch { }
        }
    }

    public static IServiceProvider? Services { get; private set; }

    /// <summary>
    /// Strong root for the PAGE_DATA_CHANGED subscription, which PubSubService itself only holds weakly.
    /// </summary>
    private static Action? pubSubHandlerReferenceToKeepAlive;
    //#if (framework == 'net11.0')

    /// <summary>
    /// Strong root for the kiosk manager, which only the form it hooks would otherwise keep alive.
    /// </summary>
    private static KioskModeManager? kioskModeManagerReferenceToKeepAlive;

    /// <summary>
    /// Strong root for the subscription that checks kiosk mode once the app is up, until it has run.
    /// </summary>
    private static Action? kioskAppUpHandlerReferenceToKeepAlive;
    //#endif
}
