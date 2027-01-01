using Bit.BlazorUI;
using Bit.Fabric.Client.Maui.Infrastructure.Services;
using Maui.AppStores;
using Microsoft.Extensions.Options;
using Microsoft.Maui.LifecycleEvents;
using Microsoft.Maui.Platform;
#if iOS || Mac
using UIKit;
using WebKit;
using Foundation;
#endif

namespace Bit.Fabric.Client.Maui;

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

        if (CultureInfoManager.InvariantGlobalization is false)
        {
            CultureInfoManager.SetCurrentCulture(
                Preferences.Get("Culture", null) ?? // 1- User settings (the key MauiStorageService persists)
                CultureInfo.CurrentUICulture.Name); // 2- OS settings
        }

        BitExtraThemeRegistration.Register();

        var builder = MauiApp.CreateBuilder();
        builder.Configuration.AddClientConfigurations(clientEntryAssemblyName: "Bit.Fabric.Client.Maui");

        builder
    .UseMauiApp<App>()
    .UseAppStoreInfo()
    ;

        if (AppPlatform.IsWindows is false)
        {
            builder.UseLocalNotification();
        }

        SavedAppSettingsService.Load(builder.Configuration.AddSavedAppSettings<ClientMauiSettings>(), () => Preferences.Get(SavedAppSettingsService.StorageKey, null));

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
                        var url = new Uri(userActivity.WebPageUrl.AbsoluteString!);

                        _ = Core.Components.Routes.OpenUniversalLink(url.PathAndQuery + url.Fragment);

                        return true;
                    }

                    return false;
                }

                ios.FinishedLaunching((app, data)
                    => HandleAppLink(app.UserActivity));

                ios.ContinueUserActivity((app, userActivity, handler)
                    => HandleAppLink(userActivity));

                ios.SceneWillConnect((scene, sceneSession, sceneConnectionOptions)
                    => HandleAppLink(sceneConnectionOptions.UserActivities.ToArray()
                        .FirstOrDefault(a => a.ActivityType == NSUserActivityType.BrowsingWeb)));

                ios.SceneContinueUserActivity((scene, userActivity)
                    => HandleAppLink(userActivity));
            });
#endif
        });

        SetupBlazorWebView();

        var mauiApp = builder.Build();

        foreach (var startupValidator in mauiApp.Services.GetServices<IAsyncStartupValidator>())
        {
            startupValidator.ValidateAsync().GetAwaiter().GetResult();
        }

        MauiFileSaveService.DeleteEarlierExports();

        mauiApp.Services.GetRequiredService<PubSubService>()
            .Subscribe(ClientAppMessages.PAGE_DATA_CHANGED, async (args) =>
            {
                var (title, _, __) = ((string?, string?, bool))args!;
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    Application.Current!.Windows.First().Title = title ?? "Bit.Fabric";
                });
            });

        return mauiApp;
    }

    /// <summary>The user's own pick, which ThemeService stores in Preferences, or Unspecified while the app follows the device.</summary>
    internal static AppTheme GetPickedTheme()
    {
        return Enum.TryParse<AppTheme>(Preferences.Get(ThemeService.THEME_STORAGE_KEY, null), out var theme) ? theme : AppTheme.Unspecified;
    }

    internal static bool IsDarkTheme()
    {
        var theme = GetPickedTheme(); // 1- User settings
        return (theme is AppTheme.Unspecified ? AppInfo.Current.RequestedTheme /* 2- OS settings */ : theme) is AppTheme.Dark;
    }

    private static void SetupBlazorWebView()
    {
        if (AppPlatform.IsAot)
        {
            Infrastructure.BlazorWebViewJsonContext.Include();
        }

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
            webView.UIDelegate = new CustomWKUIDelegate((NSObject)webView.UIDelegate!);
            webView.AllowsBackForwardNavigationGestures = true; // Swiping from the edge is these devices' way back.
            webView.AllowsLinkPreview = false; // Holding a link to another site would show Safari's preview of it.
            webView.ScrollView.ContentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentBehavior.Never; // The page keeps clear of the safe areas itself.
            webView.Opaque = false;
#elif Android
            webView.OverScrollMode = Android.Views.OverScrollMode.Never;

            webView.HapticFeedbackEnabled = false;

            AndroidX.Core.View.ViewCompat.SetOnApplyWindowInsetsListener(webView, new Platforms.Android.WebViewInsetsListener());

            Android.Webkit.WebSettings settings = webView.Settings;

            settings.DatabaseEnabled =
                settings.DomStorageEnabled = true;

            // Zooming with two fingers, without the buttons Android shows for it.
            settings.BuiltInZoomControls = true;
            settings.DisplayZoomControls = false;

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
    }

#if iOS || Mac
    /// <summary>
    /// Lets the app's own page use the microphone once the device allows the app to. Otherwise WebKit asks a question of
    /// its own on top of the device's, again after every start. The page's dialogs stay MAUI's.
    /// </summary>
    private partial class CustomWKUIDelegate(NSObject mauiDelegate) : WKUIDelegate
    {
        public override void RequestMediaCapturePermission(WKWebView webView, WKSecurityOrigin origin, WKFrameInfo frame, WKMediaCaptureType type, Action<WKPermissionDecision> decisionHandler)
            => decisionHandler(type is WKMediaCaptureType.Microphone && frame.MainFrame ? WKPermissionDecision.Grant : WKPermissionDecision.Prompt);

        public override bool RespondsToSelector(ObjCRuntime.Selector? selector) => base.RespondsToSelector(selector) || mauiDelegate.RespondsToSelector(selector);

        [Export("forwardingTargetForSelector:")]
        private NSObject ForwardingTarget(ObjCRuntime.Selector selector) => mauiDelegate;
    }

    public partial class CustomWKNavigationDelegate : WKNavigationDelegate
    {
        /// <summary>
        /// Only the app's own pages and what a frame loads by itself, such as Google reCAPTCHA, stay in the web view:
        /// another site in the app's place would leave no way back to the app.
        /// </summary>
        public override void DecidePolicy(WKWebView webView, WKNavigationAction navigationAction, WKWebpagePreferences preferences, Action<WKNavigationActionPolicy, WKWebpagePreferences> decisionHandler)
        {
            var url = navigationAction.Request.Url.AbsoluteString!;

            var staysInApp = navigationAction.TargetFrame is { } frame &&
                (frame.MainFrame ? url.StartsWith("app://", StringComparison.Ordinal) : navigationAction.NavigationType is not WKNavigationType.LinkActivated);

            if (staysInApp is false)
            {
                _ = OpenOutsideTheApp(url);
            }

            decisionHandler.Invoke(staysInApp ? WKNavigationActionPolicy.Allow : WKNavigationActionPolicy.Cancel, preferences);
        }

        private static async Task OpenOutsideTheApp(string url)
        {
            var services = IPlatformApplication.Current!.Services;

            try
            {
                await services.GetRequiredService<IExternalNavigationService>().NavigateTo(url);
            }
            catch (Exception exp)
            {
                services.GetRequiredService<ClientExceptionHandlerBase>().Handle(exp);
            }
        }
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
