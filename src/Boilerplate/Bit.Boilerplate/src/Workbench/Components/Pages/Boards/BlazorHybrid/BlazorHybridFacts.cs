//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.BlazorHybrid;

/// <summary>An app that hosts the project's Blazor components: its project, where it runs, the web view it renders in and how it starts.</summary>
public sealed record BlazorHybridHost(string IconName, string Project, string RunsOn, string WebView, string Note);

/// <summary>A step of an app link, as Android and iOS each take it.</summary>
public sealed record BlazorHybridLinkStep(string Title, string Android, string Ios);

/// <summary>A Version the reader can try on the store version visual.</summary>
public sealed record BlazorHybridVersionSample(string Version, string Note);

/// <summary>
/// What the .NET MAUI and Blazor Hybrid board shows, read from the code it points at. The excerpts are the project's code,
/// trimmed to the lines a block is about.
/// </summary>
public static class BlazorHybridFacts
{
    public const string MauiFolder = "src/Client/Boilerplate.Client.Maui";
    public const string MauiProgramFile = "src/Client/Boilerplate.Client.Maui/MauiProgram.cs";
    public const string MauiServicesFile = "src/Client/Boilerplate.Client.Maui/MauiProgram.Services.cs";
    public const string AndroidServicesFile = "src/Client/Boilerplate.Client.Maui/Platforms/Android/Extensions/IAndroidServiceCollectionExtensions.cs";
    public const string AppFile = "src/Client/Boilerplate.Client.Maui/App.xaml.cs";
    public const string MainPageFile = "src/Client/Boilerplate.Client.Maui/MainPage.xaml";
    public const string MainActivityFile = "src/Client/Boilerplate.Client.Maui/Platforms/Android/MainActivity.cs";
    public const string ChromeClientFile = "src/Client/Boilerplate.Client.Maui/Platforms/Android/AppWebChromeClient.cs";
    public const string EntitlementsFile = "src/Client/Boilerplate.Client.Maui/Platforms/iOS/Entitlements.Production.plist";
    public const string MauiCsprojFile = "src/Client/Boilerplate.Client.Maui/Boilerplate.Client.Maui.csproj";
    public const string StorageFile = "src/Client/Boilerplate.Client.Maui/Infrastructure/Services/MauiStorageService.cs";
    public const string NavigationFile = "src/Client/Boilerplate.Client.Maui/Infrastructure/Services/MauiExternalNavigationService.cs";
    public const string WindowsProgramFile = "src/Client/Boilerplate.Client.Windows/Program.cs";
    public const string WindowsStorageFile = "src/Client/Boilerplate.Client.Windows/Infrastructure/Services/WindowsStorageService.cs";
    public const string WindowsUpdateFile = "src/Client/Boilerplate.Client.Windows/Infrastructure/Services/WindowsAppUpdateService.cs";
    public const string LinuxCsprojFile = "src/Client/Boilerplate.Client.Linux/Boilerplate.Client.Linux.csproj";
    public const string LinuxProgramFile = "src/Client/Boilerplate.Client.Linux/Program.cs";
    public const string LinuxServicesFile = "src/Client/Boilerplate.Client.Linux/Infrastructure/Extensions/ILinuxServiceCollectionExtensions.cs";
    public const string LinuxUpdateFile = "src/Client/Boilerplate.Client.Linux/Infrastructure/Services/LinuxAppUpdateService.cs";
    public const string LinuxSettingsFile = "src/Client/Boilerplate.Client.Linux/appsettings.json";
    public const string TelemetryContextFile = "src/Client/Boilerplate.Client.Maui/Infrastructure/Services/MauiTelemetryContext.cs";
    public const string AppleAssociationFile = "src/Client/Boilerplate.Client.Web/wwwroot/.well-known/apple-app-site-association.json";
    public const string AssetLinksFile = "src/Client/Boilerplate.Client.Web/wwwroot/.well-known/assetlinks.json";
    public const string WellKnownMiddlewareFile = "src/Server/Boilerplate.Server.Web/Program.Middlewares.cs";
    public const string RoutesFile = "src/Client/Boilerplate.Client.Core/Components/Routes.razor.cs";
    public const string BuildPropsFile = "src/Directory.Build.props";
    public const string VersionCodesFile = "src/Shared/Infrastructure/Services/AppVersionCodes.cs";
    public const string CdFile = ".github/workflows/cd-template.yml";

    /// <summary>The apps that host Client.Core's pages and components, the browser's first.</summary>
    public static readonly BlazorHybridHost[] Hosts =
    [
        new(BitIconName.Globe, "Boilerplate.Client.Web", "Any browser", "the browser itself", "WebAssembly, or the server when it pre-renders"),
        new(BitIconName.CellPhone, "Boilerplate.Client.Maui", "Android, iOS, macOS (and Windows)", "BlazorWebView: Android's WebView, WKWebView, WebView2", "native .NET, MainPage.xaml hosts the web view"),
        new(BitIconName.WindowsLogo, "Boilerplate.Client.Windows", "Windows", "WebView2 in a Windows Forms window", "native .NET, Program.cs hosts the web view"),
        new(BitIconName.TVMonitor, "Boilerplate.Client.Linux", "Linux", "WebKitGTK in a GTK 4 window", "native .NET, Client.Maui's own files built for GTK 4")
    ];

    /// <summary>The minimum OS each native app installs on, from Directory.Build.props, and for Linux from the libraries maui-labs' GTK 4 backend needs.</summary>
    public static readonly string[][] Minimums =
    [
        ["Android", "API 26, Android 8.0", "`SupportedOSPlatformVersion` 26.0"],
        ["iOS", "iOS 15", "`SupportedOSPlatformVersion` 15.0"],
        ["macOS (Mac Catalyst)", "Mac Catalyst 17", "`SupportedOSPlatformVersion` 17.0"],
        ["Windows, from Client.Maui", "Windows 10 version 1809", "`TargetPlatformMinVersion` 10.0.17763.0"],
        ["Windows, from Client.Windows", "Windows 10, or Windows 7 SP1 from its Windows 7 build", "`net11.0-windows`, with WebView2: Native AOT, or `-p:PublishAot=false` for Windows 7"],
        ["Linux, from Client.Linux", "A distribution with GTK 4.12 or newer and WebKitGTK 6.0", "`net11.0`, with maui-labs' GTK 4 packages"]
    ];

    public static readonly string[][] RunCommands =
    [
        ["Android", "`bit run android`", "Windows, macOS and Linux"],
        ["iOS, in the iOS simulator", "`bit run ios`", "macOS"],
        ["iOS, from Windows", "Visual Studio, paired to a Mac", "Windows, with a Mac on the network"],
        ["macOS", "`bit run macos`", "macOS"],
        ["Windows (`Boilerplate.Client.Windows`)", "`bit run windows`", "Windows"],
        ["Linux (`Boilerplate.Client.Linux`)", "`bit run linux`", "Linux with a desktop; on Windows, WSL with WSLg"]
    ];

    public static readonly string[][] Structure =
    [
        ["`MauiProgram.cs`", "The entry point: builds the app, like `Program.cs` in ASP.NET Core"],
        ["`MauiProgram.Services.cs`", "The services only the MAUI app registers"],
        ["`App.xaml` / `App.xaml.cs`", "The application: its window, `OnStart` and the other lifecycle events"],
        ["`MainPage.xaml` / `MainPage.xaml.cs`", "The page that hosts the `BlazorWebView`"],
        ["`wwwroot/index.html`", "The host page the web view loads, the native apps' counterpart of the web app's `index.html`"],
        ["`Platforms/`", "Code for one platform: `Android`, `iOS`, `MacCatalyst` (the macOS app), `Apple` (what those two share) and `Windows`; the Linux app leaves it out"],
        ["`Infrastructure/Services/`", "The MAUI implementations of Client.Core's interfaces, `MauiStorageService` and the rest"],
        ["`Resources/`", "The app icon, splash screen, images, fonts and raw assets"],
        ["`appsettings*.json`", "Settings, embedded in the app, read by `AddClientConfigurations`"]
    ];

    public static readonly GuideExcerpt CreateMauiApp = new(MauiProgramFile, """
        public static MauiApp CreateMauiApp()
        {
            AppDomain.CurrentDomain.UnhandledException += (_, e) => LogException(e.ExceptionObject, reportedBy: nameof(AppDomain.UnhandledException));
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                LogException(e.Exception, nameof(TaskScheduler.UnobservedTaskException));
                e.SetObserved();
            };

            AppPlatform.IsBlazorHybrid = true;
            // ...

            var builder = MauiApp.CreateBuilder();
            // Client.Linux builds this project's code into an assembly of its own name.
            builder.Configuration.AddClientConfigurations(clientEntryAssemblyName: typeof(MauiProgram).Assembly.GetName().Name!);

            builder
                .UseMauiApp<App>()
                .UseAppStoreInfo();
            // ...

            builder.ConfigureServices();

            builder.ConfigureLifecycleEvents(lifecycle =>
            {
                // ...
            });

            SetupBlazorWebView();

            var mauiApp = builder.Build();
            // ...
            return mauiApp;
        }
        """, [3, 4, 10, 15, 22, 24, 29]);

    public static readonly GuideExcerpt ConfigureServices = new(MauiServicesFile, """
        public void ConfigureServices()
        {
            var services = builder.Services;
            var configuration = builder.Configuration;
            services.AddClientCoreProjectServices(builder.Configuration);
            // ...
            services.AddScoped<IWebAuthnService, MauiWebAuthnService>();
            services.AddScoped<ClientExceptionHandlerBase, MauiExceptionHandler>();
            // ...
            services.AddScoped<IAppUpdateService, MauiAppUpdateService>();
            services.AddScoped<IPermissionService, MauiPermissionService>();
            services.AddScoped<IBitDeviceCoordinator, MauiDeviceCoordinator>();
            services.AddScoped<IExternalNavigationService, MauiExternalNavigationService>();
            if (AppPlatform.IsWindows is false)
            {
                services.AddScoped<FileSaveService, MauiFileSaveService>();
            }

            services.AddScoped<HttpClient>(sp =>
            {
                // ...
            });

            services.AddSingleton<IStorageService, MauiStorageService>();
            // ...
            services.AddMauiBlazorWebView();
            services.AddBlazorWebViewDeveloperTools();
            // ...
        }
        """, [5, 7, 8, 10, 11, 12, 13, 24]);

    public static readonly GuideExcerpt AndroidServices = new(AndroidServicesFile, """
        public IServiceCollection AddClientMauiProjectAndroidServices(IConfiguration configuration)
        {
            // Services being registered here can get injected in Maui/Android.

            services.AddSingleton<IAndroidAppWebOtpService, AndroidAppWebOtpService>();
            // ...
            return services;
        }
        """, [1, 5]);

    public static readonly GuideExcerpt MainPage = new(MainPageFile, """
        <b:BlazorWebView
            x:Name="AppWebView"
            HostPage="wwwroot/index.html">
            <b:BlazorWebView.RootComponents>
                <b:RootComponent ComponentType="{x:Type asp:HeadOutlet}" Selector="head::after" />
                <b:RootComponent ComponentType="{x:Type core:Routes}" Selector="#app-container" />
            </b:BlazorWebView.RootComponents>
        </b:BlazorWebView>
        """, [3, 5, 6]);

    public static readonly GuideExcerpt WebViewMapper = new(MauiProgramFile, """
        private static void SetupBlazorWebView()
        {
            BlazorWebViewHandler.BlazorWebViewMapper.AppendToMapping("CustomBlazorWebViewMapper", static (handler, view) =>
            {
                var webView = handler.PlatformView;
                // ...
            });

            AppContext.SetSwitch("BlazorWebView.AndroidFireAndForgetAsync", isEnabled: true);
        }
        """, [3, 5]);

    /// <summary>What SetupBlazorWebView sets on each platform's own web view.</summary>
    public static readonly string[][] WebViewSettings =
    [
        ["Windows", "WebView2", "Paints the theme's background before the page does (`DefaultBackgroundColor`), and once `CoreWebView2` is ready, answers its `PermissionRequested`: the microphone, reading the clipboard and notifications are allowed, every other kind is left to WebView2's own prompt"],
        ["iOS, macOS", "WKWebView", "Goes back and forward with a swipe from the edge, opens links and other sites outside the app (`CustomWKNavigationDelegate`) and keeps what a frame loads, such as reCAPTCHA, inside, makes it transparent, and lets the page reach the edges of the screen and use the microphone"],
        ["Android", "Android.Webkit.WebView", "No overscroll or haptic feedback; DOM storage, databases and zooming with two fingers on; mixed content allowed only in Development; and `AppWebChromeClient`, which grants the page the microphone and nothing else"],
        ["Linux", "WebKitGTK's `WebKit.WebView`", "Its developer tools on, the page's console written to the terminal in Development, new windows from JavaScript and media without a tap allowed, the theme's background painted before the page is; and its `OnPermissionRequest`: the microphone (sound only), the clipboard and notifications are allowed, every other kind is refused"]
    ];

    public static readonly GuideExcerpt WebViewCheck = new(AppFile, """
        const int minimumSupportedWebViewVersion = 111; // The first with every rule the styles use, color-mix the newest of them.
        // ...
        if (Version.TryParse(Android.Webkit.WebView.CurrentWebViewPackage?.VersionName, out var webViewVersion) &&
            webViewVersion.Major < minimumSupportedWebViewVersion)
        {
            var webViewName = Android.Webkit.WebView.CurrentWebViewPackage.PackageName;
            logger.LogWarning("{webViewName} version {version} is not supported.", webViewName, webViewVersion);
            if (await App.Current!.Windows[0].Page!.DisplayAlertAsync("Boilerplate", localizer[nameof(AppStrings.UpdateWebViewThroughGooglePlay)], localizer[nameof(AppStrings.Update)], localizer[nameof(AppStrings.Cancel)]))
            {
                await Launcher.OpenAsync($"https://play.google.com/store/apps/details?id={webViewName}");
            }
        }
        """, [1, 3, 4, 8, 10]);

    public static readonly GuideExcerpt Storage = new(StorageFile, """
        public async ValueTask<string?> GetItem(string key)
        {
            if (IAuthTokenProvider.IsTokenStorageKey(key))
            {
                return await GetToken(key) ?? tempStorage.GetValueOrDefault(key);
            }

            tempStorage.TryGetValue(key, out string? value);
            return Preferences.Get(key, value);
        }

        public async ValueTask SetItem(string key, string? value, bool persistent = true)
        {
            // ...
            // A key lives in exactly one of the two stores. Writing to one without removing it from the other would leave
            // the previous value where GetItem still reads it - and since Preferences wins there (it is the value, the temp
            // entry is only the default), a temporary write would be shadowed by the persistent value it supersedes.
            if (persistent)
            {
                tempStorage.TryRemove(key, out _);

                if (isToken)
                {
                    await SetToken(key, value);
                }
                else
                {
                    Preferences.Set(key, value);
                }
            }
            else
            {
                // ...
                tempStorage[key] = value;
            }
        }
        """, [3, 5, 9, 20, 24, 28, 34]);

    public static readonly GuideExcerpt Navigation = new(NavigationFile, """
        public async Task NavigateTo(string url)
        {
            // A private-use scheme (vscode://) belongs to another app on this device and a browser cannot open it; Launcher
            // asks the OS, and says when nothing handles it - or the caller reports a hand-off that never happened.
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is not ("http" or "https"))
            {
                if (await Launcher.OpenAsync(uri) is false)
                    throw new DomainLogicException(localizer[nameof(AppStrings.NoAppCanOpenLinksOfScheme), uri.Scheme]);

                return;
            }

            var isDark = Application.Current!.RequestedTheme is AppTheme.Dark;

            await Browser.OpenAsync(url, options: new()
            {
                TitleMode = BrowserTitleMode.Hide,
                PreferredToolbarColor = Color.Parse(AppThemePresets.Background(isDark)),
                LaunchMode = AppPlatform.IsWindows || AppPlatform.IsMacOS || AppPlatform.IsLinux ? BrowserLaunchMode.External : BrowserLaunchMode.SystemPreferred /* in app browser */
            });
        }
        """, [5, 7, 15, 19]);

    public static readonly GuideExcerpt IntentFilter = new(MainActivityFile, """
        [IntentFilter([Intent.ActionView],
            DataSchemes = ["https", "http"],
            DataHosts = ["use-your-web-app-url-here.com"],
            // the following app links will be opened in app instead of browser if the app is installed on Android device.
            DataPaths = [PageUrls.Home],
            DataPathPrefixes = [
                "/en-US", "/en-GB", "/nl-NL", "/fa-IR", // ...
                "/en-us", "/en-gb", "/nl-nl", "/fa-ir", // ...
                PageUrls.Confirm, PageUrls.ForgotPassword, PageUrls.Settings, PageUrls.ResetPassword, PageUrls.SignIn,
                PageUrls.SignUp, PageUrls.NotAuthorized, PageUrls.NotFound, PageUrls.Terms, PageUrls.PrivacyPolicy, PageUrls.About,
                PageUrls.Roles, PageUrls.Users, PageUrls.OAuthClients, PageUrls.OAuthConsent,
                // ...
                ],
            AutoVerify = true,
            Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable])]
        """, [3, 5, 6, 9, 10, 11, 14]);

    public static readonly GuideExcerpt OpenDeepLink = new(MainActivityFile, """
        private static void OpenDeepLink(Intent? intent)
        {
            var url = intent?.DataString;
            // ...
            var parsedUrl = new URL(url);
            path = parsedUrl.Ref is { } fragment ? $"{parsedUrl.File}#{fragment}" : parsedUrl.File;
            // ...
            _ = Routes.OpenUniversalLink(string.IsNullOrWhiteSpace(path) ? PageUrls.Home : path);
        }
        """, [8]);

    public static readonly GuideExcerpt AppleAssociation = new(AppleAssociationFile, """
        "applinks": {
            "apps": [],
            "details": [
                {
                    "appID": "76WD644YU8.com.bitplatform.AdminPanel.Template",
                    "paths": [
                        "NOT /api/*",
                        "NOT /odata/*",
                        "NOT /.well-known/*",
                        "...",
                        "*"
                    ]
                },
        """, [5, 7, 11]);

    public static readonly GuideExcerpt Entitlements = new(EntitlementsFile, """
        <key>com.apple.developer.associated-domains</key>
        <array>
            <string>applinks:use-your-web-app-url-here.com</string>
            <string>webcredentials:use-your-web-app-url-here.com</string>
        </array>
        """, [3, 4]);

    public static readonly GuideExcerpt VersionProps = new(BuildPropsFile, """
        <Version>0.0.1</Version>
        <ApplicationDisplayVersion>$(Version)</ApplicationDisplayVersion>
        """, [1]);

    public static readonly GuideExcerpt ApplicationVersion = new(MauiCsprojFile, """
        <ApplicationVersion>
            $([MSBuild]::Add(
                $([MSBuild]::Add(
                    $([MSBuild]::Multiply($(MajorVersion), 1000000)),
                    $([MSBuild]::Multiply($(MinorVersion), 1000))
                )),
                $(PatchVersion)
            ))
        </ApplicationVersion>
        """, [4, 5, 7]);

    public static readonly GuideExcerpt TestBuildNumber = new(CdFile, """
        BUILD_NUMBER: ${{ inputs.ENV_NAME != 'Production' && github.run_number || '' }}
        run: dotnet publish src/Client/Boilerplate.Client.Maui/Boilerplate.Client.Maui.csproj -c Release ... ${BUILD_NUMBER:+-p:ApplicationVersion=$BUILD_NUMBER} ...
        """, [1, 2]);

    public static readonly GuideExcerpt WindowsHost = new(WindowsProgramFile, """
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
        """, [1, 5, 11]);

    public static readonly GuideExcerpt WindowsUpdate = new(WindowsUpdateFile, """
        var updateManager = new UpdateManager(windowsUpdateSettings.FilesUrl);
        var updateInfo = await updateManager.CheckForUpdatesAsync();
        // ...
        await updateManager.DownloadUpdatesAsync(updateInfo);
        if (windowsUpdateSettings.AutoReload)
        {
            updateManager.ApplyUpdatesAndRestart(updateInfo);
        }
        """, [1, 4, 7]);

    public static readonly GuideExcerpt LinuxCsproj = new(LinuxCsprojFile, """
        <TargetFramework>net11.0</TargetFramework>
        <OutputType>Exe</OutputType>
        <RootNamespace>Boilerplate.Client.Maui</RootNamespace>
        <DefineConstants>$(DefineConstants);Linux</DefineConstants>
        <!-- ... -->
        <Compile Include="..\Boilerplate.Client.Maui\**\*.cs"
                 Exclude="..\Boilerplate.Client.Maui\Platforms\**;..\Boilerplate.Client.Maui\bin\**;..\Boilerplate.Client.Maui\obj\**;..\Boilerplate.Client.Maui\Infrastructure\Services\MauiAppUpdateService.cs"
                 Link="%(RecursiveDir)%(Filename)%(Extension)" />
        <MauiXaml Include="..\Boilerplate.Client.Maui\*.xaml" Link="%(Filename)%(Extension)" />
        <RazorComponent Include="..\Boilerplate.Client.Maui\Components\**\*.razor" Link="Components\%(RecursiveDir)%(Filename)%(Extension)" />
        <!-- ... -->
        <PackageReference Include="Microsoft.Maui.Platforms.Linux.Gtk4" />
        <PackageReference Include="Microsoft.Maui.Platforms.Linux.Gtk4.Essentials" />
        <PackageReference Include="Microsoft.Maui.Platforms.Linux.Gtk4.BlazorWebView" />
        <PackageReference Include="Velopack" />
        """, [1, 4, 6, 7, 12, 13, 14]);

    public static readonly GuideExcerpt LinuxProgram = new(LinuxProgramFile, """
        public class Program : GtkMauiApplication
        {
            public static void Main(string[] args)
            {
                VelopackApp.Build().Run();

                // Up front, so MauiTelemetryContext can read WebKitGTK's version.
                GtkBlazorWebView.InitializeWebKit();

                new Program().Run(args);
            }

            protected override MauiApp CreateMauiApp()
            {
                var mauiApp = MauiProgram.CreateMauiApp();

                _ = Task.Run(async () =>
                {
                    // ...
                    await ((LinuxAppUpdateService)mauiApp.Services.GetRequiredService<IAppUpdateService>()).Update();
                    // ...
                });

                return mauiApp;
            }
        }
        """, [1, 5, 8, 15, 20]);

    public static readonly GuideExcerpt LinuxServices = new(LinuxServicesFile, """
        public IServiceCollection AddClientLinuxProjectServices(IConfiguration configuration)
        {
            // Services being registered here can get injected in Client.Linux.

            services.AddLinuxGtk4BlazorWebView();
            services.AddScoped<IAppUpdateService, LinuxAppUpdateService>();
            // ...

            return services;
        }
        """, [1, 5, 6]);

    public static readonly GuideExcerpt LinuxSettings = new(LinuxSettingsFile, """
        "LinuxUpdate": {
            "FilesUrl": null,
            "AutoReload": false
        },
        """, [2, 3]);

    /// <summary>Where Client.Maui's own code takes another way for Linux, in a conditional compilation block on the `Linux` constant.</summary>
    public static readonly string[][] LinuxBranches =
    [
        ["`MauiProgram.cs`, the builder", "`UseMauiApp<App>().UseAppStoreInfo()`", "`UseMauiAppLinuxGtk4<App>().AddLinuxGtk4Essentials()`"],
        ["`MauiProgram.cs`, `SetupBlazorWebView`", "MAUI's `BlazorWebViewHandler`", "maui-labs' handler, with WebKitGTK's settings and permissions"],
        ["`MauiProgram.cs`, the culture", "Set before the app is built", "Set once it is built: only then does `Preferences` answer on Linux"],
        ["`MauiProgram.Services.cs`", "`MauiAppUpdateService`, `AddMauiBlazorWebView()`, then the platform's extension", "`AddClientLinuxProjectServices` instead"],
        ["`MauiTelemetryContext`", "The platform and app version from MAUI's `DeviceInfo` and `VersionTracking`", "`Linux` and the distribution's name from `/etc/os-release`, the assembly's version, and `WebKitGTK x.y.z`"],
        ["`App.xaml.cs`", "Asks for a store review", "No store, so no review"],
        ["`MauiPermissionService`", "Asks the OS for the microphone", "Says yes: Linux gives a desktop app the microphone without asking"]
    ];

    /// <summary>What happens when a link to the web app is tapped on a phone with the app installed, step by step.</summary>
    public static readonly BlazorHybridLinkStep[] LinkSteps =
    [
        new("The app is installed and claims your domain",
            "`MainActivity`'s `[IntentFilter]`: `DataHosts` is your web app's domain, with `AutoVerify = true`",
            "The entitlement `applinks:` with your web app's domain, in `Entitlements.*.plist`"),
        new("The OS asks your site whether it trusts the app",
            "`/.well-known/assetlinks.json` names the app's package and the fingerprint of the key that signed it",
            "`/.well-known/apple-app-site-association` names the app as `<team id>.<bundle id>`"),
        new("The path has to be one the app claims",
            "`DataPaths` and `DataPathPrefixes`: the home page, the culture prefixes and each page's route, listed by hand",
            "The file's `paths`: every path (`*`) except the server's own (`NOT /api/*` and the rest), so a new page needs nothing"),
        new("The app opens on that page",
            "`MainActivity.OpenDeepLink`, from `OnCreate` or `OnNewIntent`, calls `Routes.OpenUniversalLink`",
            "`MauiProgram`'s lifecycle events hand the link to `Routes.OpenUniversalLink`"),
    ];

    public const string LinkFallback = "Any step that fails, and the link opens in the browser instead, as it does on a phone without the app.";

    /// <summary>Versions to try on the store version visual, each with what it shows.</summary>
    public static readonly BlazorHybridVersionSample[] VersionSamples =
    [
        new("0.0.1", "the project's starting Version"),
        new("1.0", "no patch: it counts as 0"),
        new("1.7.3", "the usual major.minor.patch"),
        new("1.9.0", "before 1.10.0"),
        new("1.10.0", "after 1.9.0: the number says so too"),
        new("1.0.0.4", "a fourth part"),
        new("1.0.0-rc1", "a pre-release suffix"),
        new("1.1000.0", "a minor of four digits"),
        new("0.0.0", "nothing at all")
    ];

    public static readonly BoardSource[] Sources =
    [
        new(MauiProgramFile),
        new(MauiServicesFile),
        new(AndroidServicesFile),
        new(AppFile),
        new(MainPageFile),
        new(MauiCsprojFile),
        new(BuildPropsFile),
        new(VersionCodesFile),
        new(MainActivityFile),
        new(ChromeClientFile),
        new(EntitlementsFile),
        new(AppleAssociationFile),
        new(AssetLinksFile),
        new(WellKnownMiddlewareFile),
        new(RoutesFile),
        new(StorageFile),
        new(NavigationFile),
        new(WindowsProgramFile),
        new(WindowsStorageFile),
        new(WindowsUpdateFile),
        new(LinuxCsprojFile),
        new(LinuxProgramFile),
        new(LinuxServicesFile),
        new(LinuxUpdateFile),
        new(LinuxSettingsFile),
        new(TelemetryContextFile),
        new(CdFile),
        new("Supported versions, Install .NET on Windows", "https://learn.microsoft.com/dotnet/core/install/windows#supported-versions", "2026-12-05"),
        new("Supported Windows versions, Introduction to Microsoft Edge WebView2", "https://learn.microsoft.com/microsoft-edge/webview2/#supported-windows-versions", "2026-12-05"),
        new("Prerequisites, .NET MAUI for Linux (GTK 4) in dotnet/maui-labs", "https://github.com/dotnet/maui-labs/tree/main/platforms/Linux.Gtk4", "2026-12-08"),
        new("Pair to Mac for iOS development", "https://learn.microsoft.com/dotnet/maui/ios/pair-to-mac", "2026-12-13"),
        new("Remote iOS Simulator for Windows", "https://learn.microsoft.com/dotnet/maui/ios/remote-simulator", "2026-12-13")
    ];
}
