//+:cnd:noEmit
using Bit.BlazorUI;
using Microsoft.Maui.Platform;
using Microsoft.Extensions.Options;
using Microsoft.Maui.LifecycleEvents;
using Boilerplate.Client.Maui.Infrastructure.Services;
//-:cnd:noEmit
#if Linux
using Microsoft.Maui.Platforms.Linux.Gtk4.Hosting;
using Microsoft.Maui.Platforms.Linux.Gtk4.Essentials.Hosting;
using GtkBlazorWebViewHandler = Microsoft.Maui.Platforms.Linux.Gtk4.BlazorWebView.BlazorWebViewHandler;
#else
using Maui.AppStores;
#endif
#if iOS || Mac
using UIKit;
using WebKit;
using Foundation;
#endif

namespace Boilerplate.Client.Maui;

public static partial class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => LogException(e.ExceptionObject, reportedBy: nameof(AppDomain.UnhandledException));
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            LogException(e.Exception, nameof(TaskScheduler.UnobservedTaskException));
            e.SetObserved();
        };

        AppPlatform.IsBlazorHybrid = true;
#if iOS
        AppPlatform.IsIosOnMacOS = NSProcessInfo.ProcessInfo.IsiOSApplicationOnMac;
#endif
        ITelemetryContext.Current = new MauiTelemetryContext();
#if !Linux
        SetCurrentCulture();
#endif

        BitExtraThemeRegistration.Register();

        var builder = MauiApp.CreateBuilder();
        // Client.Linux builds this project's code into an assembly of its own name.
        builder.Configuration.AddClientConfigurations(clientEntryAssemblyName: typeof(MauiProgram).Assembly.GetName().Name!);

#if Linux
        builder
            .UseMauiAppLinuxGtk4<App>()
            .AddLinuxGtk4Essentials();
#else
        builder
            .UseMauiApp<App>()
            .UseAppStoreInfo();
#endif

        //+:cnd:noEmit
        //#if (sentry == true)
        builder.UseSentry(options =>
        {
            // Crashes only: Belemetry's Sentry exporter sends the other errors
            options.Environment = AppEnvironment.Current;
            options.MinimumEventLevel = Microsoft.Extensions.Logging.LogLevel.None;
            options.DisableUnobservedTaskExceptionCapture();
        });
        //#endif

        //#if (notification == true)
        if (AppPlatform.IsWindows is false && AppPlatform.IsLinux is false)
        {
            builder.UseLocalNotification();
        }
        //#endif
        //-:cnd:noEmit

        var savedAppSettings = builder.Configuration.AddSavedAppSettings<ClientMauiSettings>();
#if !Linux
        SavedAppSettingsService.Load(savedAppSettings, () => Preferences.Get(SavedAppSettingsService.StorageKey, null));
#endif

        builder.ConfigureServices();

        builder.ConfigureLifecycleEvents(lifecycle =>
        {
#if iOS || Mac
            lifecycle.AddiOS(ios =>
            {
                bool HandleAppLink(NSUserActivity? userActivity)
                {
                    if (userActivity is not null && userActivity.ActivityType == NSUserActivityType.BrowsingWeb && userActivity.WebPageUrl is not null)
                    {
                        var url = $"{userActivity.WebPageUrl.Path}?{userActivity.WebPageUrl.Query}";

                        _ = Core.Components.Routes.OpenUniversalLink(url);

                        return true;
                    }

                    return false;
                }

                ios.FinishedLaunching((app, data)
                    => HandleAppLink(app.UserActivity));

                ios.ContinueUserActivity((app, userActivity, handler)
                    => HandleAppLink(userActivity));

                if (OperatingSystem.IsIOSVersionAtLeast(13) || OperatingSystem.IsMacCatalystVersionAtLeast(13))
                {
                    ios.SceneWillConnect((scene, sceneSession, sceneConnectionOptions)
                        => HandleAppLink(sceneConnectionOptions.UserActivities.ToArray()
                            .FirstOrDefault(a => a.ActivityType == NSUserActivityType.BrowsingWeb)));

                    ios.SceneContinueUserActivity((scene, userActivity)
                        => HandleAppLink(userActivity));
                }
            });
#endif
        });

        SetupBlazorWebView();

        var mauiApp = builder.Build();
#if Linux
        // Essentials, Preferences included, answers on Linux only once the app is built.
        SavedAppSettingsService.Load(savedAppSettings, () => Preferences.Get(SavedAppSettingsService.StorageKey, null));
        SetCurrentCulture();
#endif

        //+:cnd:noEmit
        //#if (framework == 'net11.0')
        foreach (var startupValidator in mauiApp.Services.GetServices<IAsyncStartupValidator>())
        {
            startupValidator.ValidateAsync().GetAwaiter().GetResult();
        }
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        mauiApp.Services.GetService<IStartupValidator>()?.Validate();
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        //#if (offlineDb == true)
        //-:cnd:noEmit
#if Android || iOS || Mac
        mauiApp.Services.GetRequiredService<OfflineBackgroundSync>().Start();
#endif
        //+:cnd:noEmit
        //#endif
        //-:cnd:noEmit

        mauiApp.Services.GetRequiredService<PubSubService>()
            .Subscribe(ClientAppMessages.PAGE_DATA_CHANGED, async (args) =>
            {
                var (title, _, __) = ((string?, string?, bool))args!;
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    Application.Current!.Windows.First().Title = title ?? "Boilerplate";
                });
            });

        return mauiApp;
    }

    private static void SetCurrentCulture()
    {
        if (CultureInfoManager.InvariantGlobalization is false)
        {
            CultureInfoManager.SetCurrentCulture(
                Preferences.Get("Culture", null) ?? // 1- User settings (the key MauiStorageService persists)
                CultureInfo.CurrentUICulture.Name); // 2- OS settings
        }
    }

    /// <summary>The theme to launch with: the user's own pick, which ThemeService mirrors into Preferences.</summary>
    internal static bool IsDarkTheme()
    {
        return Preferences.Get(ThemeService.THEME_STORAGE_KEY, null) is { } theme
            ? theme == nameof(AppThemeType.Dark) // 1- User settings
            : AppInfo.Current.RequestedTheme is AppTheme.Dark; // 2- OS settings
    }

    private static void SetupBlazorWebView()
    {
        if (AppPlatform.IsAot)
        {
            Infrastructure.BlazorWebViewJsonContext.Include();
        }

#if Linux
        GtkBlazorWebViewHandler.BlazorWebViewMapper.AppendToMapping("CustomBlazorWebViewMapper", static (handler, view) =>
        {
            if (handler.PlatformView.GetFirstChild() is not WebKit.WebView webView)
                return;

            var settings = webView.GetSettings();
            settings.EnableDeveloperExtras = true;
            settings.EnableWriteConsoleMessagesToStdout = AppEnvironment.IsDevelopment();
            settings.JavascriptCanOpenWindowsAutomatically = true;
            settings.MediaPlaybackRequiresUserGesture = false;
            webView.SetSettings(settings);

            webView.OnPermissionRequest += HandlePermissionRequest;

            // What WebKitGTK shows before the page has painted.
            var background = Color.FromArgb(AppThemePresets.Background(IsDarkTheme()));
            webView.SetBackgroundColor(new Gdk.RGBA { Red = background.Red, Green = background.Green, Blue = background.Blue, Alpha = 1 });
        });
#else
        BlazorWebViewHandler.BlazorWebViewMapper.AppendToMapping("CustomBlazorWebViewMapper", static (handler, view) =>
        {
            var webView = handler.PlatformView;
#if Windows
            // MAUI's Background mapping only reaches the WinUI control WebView2 paints over, so this is the only way
            // to set what WebView2 shows before the page has painted.
            webView.DefaultBackgroundColor = Color.FromArgb(AppThemePresets.Background(IsDarkTheme())).ToWindowsColor();

            webView.EnsureCoreWebView2Async()
                .AsTask()
                .ContinueWith(initialization =>
                {
                    if (initialization.IsFaulted)
                    {
                        // Otherwise the failure is only ever seen as an unobserved task exception minutes later,
                        // and the continuation below would go on to dereference a null CoreWebView2.
                        LogException(initialization.Exception, reportedBy: nameof(webView.EnsureCoreWebView2Async));
                        return;
                    }

                    _ = Application.Current!.Dispatcher.DispatchAsync(() =>
                    {
                        webView.CoreWebView2.PermissionRequested += HandlePermissionRequested;
                    });
                }, TaskScheduler.Default);

#elif iOS || Mac
            webView.NavigationDelegate = new CustomWKNavigationDelegate();
            webView.Configuration.AllowsInlineMediaPlayback = true;

            webView.BackgroundColor = UIColor.Clear;
            webView.ScrollView.Bounces = false;
            webView.Opaque = false;

            if (DeviceInfo.Current.Version >= new Version(16, 4))
            {
                webView.Inspectable = true;
            }
            //+:cnd:noEmit
            //#if (theme == "Glass")

            UIApplication.Notifications.ObserveReduceTransparencyStatusDidChange((_, _) => ApplyReduceTransparency(webView));
            //#endif
//-:cnd:noEmit
#elif Android
            webView.OverScrollMode = Android.Views.OverScrollMode.Never;

            webView.HapticFeedbackEnabled = false;

            AndroidX.Core.View.ViewCompat.SetOnApplyWindowInsetsListener(webView, new Platforms.Android.WebViewInsetsListener());

            Android.Webkit.WebSettings settings = webView.Settings;

            settings.AllowFileAccessFromFileURLs =
                settings.AllowUniversalAccessFromFileURLs =
                settings.AllowContentAccess =
                settings.AllowFileAccess =
                settings.DatabaseEnabled =
                settings.JavaScriptCanOpenWindowsAutomatically =
                settings.DomStorageEnabled = true;

            Android.Webkit.WebView.SetWebContentsDebuggingEnabled(true);

            if (AppEnvironment.IsDevelopment())
            {
                settings.MixedContentMode = Android.Webkit.MixedContentHandling.AlwaysAllow;
            }

            if (webView.WebChromeClient is not Platforms.Android.AppWebChromeClient)
            {
                webView.SetWebChromeClient(new Platforms.Android.AppWebChromeClient(webView.WebChromeClient));
            }

            settings.BlockNetworkLoads = settings.BlockNetworkImage = false;
#endif
        });

        AppContext.SetSwitch("BlazorWebView.AndroidFireAndForgetAsync", isEnabled: true);
#endif
    }

#if iOS || Mac
    public partial class CustomWKNavigationDelegate : WKNavigationDelegate
    {
        public override void DecidePolicy(WKWebView webView, WKNavigationAction navigationAction, WKWebpagePreferences preferences, Action<WKNavigationActionPolicy, WKWebpagePreferences> decisionHandler)
        {
            if (navigationAction.NavigationType is WKNavigationType.LinkActivated)
            {
                // https://developer.apple.com/documentation/webkit/wknavigationtype/linkactivated#discussion
                _ = Browser.OpenAsync(navigationAction.Request.Url!);
                decisionHandler.Invoke(WKNavigationActionPolicy.Cancel, preferences);
            }
            else
            {
                // To open Google reCAPTCHA and similar elements directly within the webview.
                decisionHandler.Invoke(WKNavigationActionPolicy.Allow, preferences);
            }
        }
        //+:cnd:noEmit
        //#if (theme == "Glass")

        public override void DidFinishNavigation(WKWebView webView, WKNavigation navigation)
        {
            ApplyReduceTransparency(webView);
        }
        //#endif
    }
    //#if (theme == "Glass")

    // WebKit has no media feature for Reduce Transparency, so Glass's styles (_glass-materials.scss) read it from this attribute.
    private static void ApplyReduceTransparency(WKWebView webView)
    {
        var enabled = UIAccessibility.IsReduceTransparencyEnabled ? "true" : "false";
        webView.EvaluateJavaScript($"document.documentElement.toggleAttribute('data-reduce-transparency', {enabled})", static (_, _) => { });
    }
    //#endif
//-:cnd:noEmit
#endif

#if Linux
    /// <summary>
    /// Grants what the Windows target's HandlePermissionRequested grants - the microphone, reading the clipboard and
    /// notifications - and leaves the rest to WebKitGTK, which refuses what no handler answers.
    /// </summary>
    private static bool HandlePermissionRequest(WebKit.WebView sender, WebKit.WebView.PermissionRequestSignalArgs args)
    {
        var allowed = args.Request switch
        {
            WebKit.UserMediaPermissionRequest userMedia => userMedia.IsForAudioDevice && userMedia.IsForVideoDevice is false,
            WebKit.ClipboardPermissionRequest or WebKit.NotificationPermissionRequest => true,
            _ => false
        };

        if (allowed is false)
            return false;

        args.Request.Allow();
        return true;
    }
#endif

#if Windows
    /// <summary>
    /// Answers one permission kind and leaves the rest to WebView2's own prompt.
    /// <para>
    /// The android head takes the same position deliberately (see AppWebChromeClient.OnPermissionRequest): an allow
    /// list of one, widened a resource at a time. Answering every kind with Allow and setting Handled suppresses
    /// that prompt, so camera, geolocation and clipboard-read would be granted silently to any script running in
    /// the page - including third party scripts such as the ad SDK, which runs in the app's own origin.
    /// </para>
    /// </summary>
    private static void HandlePermissionRequested(object? sender, Microsoft.Web.WebView2.Core.CoreWebView2PermissionRequestedEventArgs args)
    {
        if (args.PermissionKind is not (Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind.Microphone
                             or Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind.ClipboardRead
                             or Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind.Notifications)) return;

        args.Handled = true;
        args.State = Microsoft.Web.WebView2.Core.CoreWebView2PermissionState.Allow;
    }
#endif

    internal static void LogException(object? error, string reportedBy)
    {
        if (IPlatformApplication.Current?.Services is IServiceProvider services && error is Exception exp)
        {
            services.GetRequiredService<ClientExceptionHandlerBase>().Handle(exp, parameters: new()
            {
                { nameof(reportedBy), reportedBy }
            }, displayKind: AppEnvironment.IsDevelopment() ? ExceptionDisplayKind.NonInterrupting : ExceptionDisplayKind.None);
        }
        else
        {
            _ = Console.Error.WriteLineAsync(error?.ToString() ?? "Unknown error");
        }
    }
}
