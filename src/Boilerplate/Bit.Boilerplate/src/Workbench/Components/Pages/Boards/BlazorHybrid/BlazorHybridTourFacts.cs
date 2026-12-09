//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.BlazorHybrid;

/// <summary>
/// How the project's Blazor pages become Android, iOS, macOS and Windows apps, stop by stop, read from the code each stop
/// points at, in the template's conditions of what each part describes.
/// </summary>
public static class BlazorHybridTourFacts
{
    public static readonly GuideStop Hybrid = new("hybrid", "Blazor Hybrid", BitIconName.Devices3, "One set of pages, every device",
        "The native apps render the same Blazor components as the web app, in a web view, with all of .NET native beside them.",
        [
            new GuideText(".NET MAUI (Multi-platform App UI) is Microsoft's framework for native apps on Android, iOS, macOS and Windows. Blazor Hybrid puts a web view in such an app and renders Blazor components into it: the same pages, components and services `Boilerplate.Client.Core` gives the web app, so most of the code is written once."),
            new GuideVisual(BlazorHybridVisuals.Hosts),
            new GuideText("Unlike in the browser, the components don't run in WebAssembly: they run in the app's own .NET process, and only their HTML and CSS go to the web view. So the C# behind a page has the whole device at hand:"),
            new GuideList(
                "native features the browser holds back, like a TCP socket on the local network, native push notifications and fuller access to files;",
                "native libraries: Java, Kotlin, Swift and Objective-C code, and Maven packages (Android's NuGet), called from C#;",
                "and no limit on the platform's own APIs."),
            new GuideText("The code is compatible across them, but not every detail is: the web view's version, app links and each platform's services differ, and the stops ahead cover each. The oldest OS each native app installs on:"),
            new GuideTable(["App", "Oldest OS", "Set by"], BlazorHybridFacts.Minimums),
            new GuideText("For the browsers and OS versions the whole project supports, see [bitfabric.co](https://bitfabric.co).")
        ],
        new("native", "The Android app needs a Kotlin SDK that's only on Maven. What do you do?",
        [
            new("bind", "Reference it from the Android app and call it from C#", true, "The app is .NET on Android: Java and Kotlin libraries, Maven packages included, are called from C# directly."),
            new("js", "Find a JavaScript version to run in the web view", false, "The web view only draws the pages; the C# behind them can reach the native SDK itself."),
            new("server", "Call it from the server and pass the result to the app", false, "A device SDK has to run on the device, and the app's .NET can run it there.")
        ]));

    public static readonly GuideStop Run = new("run", "Running them", BitIconName.Play, "Run the native apps",
        "bit run starts each app from the project's folder, on a device, an emulator, a simulator or this machine.",
        [
            new GuideTable(["App", "Command", "Runs on"], BlazorHybridFacts.RunCommands),
            new GuideText("`bit run android` uses a connected device or a running emulator. Without one, it installs the Android emulator and a system image when they're missing, creates a virtual device when there's none, starts it, and turns off its autofill and stylus handwriting, whose sheets would cover the app and take Back presses. Then it builds, installs and starts the app. In VS Code, the Run the Android app task (Terminal > Run Task) does the same."),
            new GuideCallout(false, "This machine can't build that app yet?", "`bit run` says so, and `bit setup --platforms android` (or `ios`, `macos`) installs what it needs."),
            new GuideCallout(true, "Start the server too", "The apps call the project's server, so start it as well, with `bit run` in another terminal.")
        ],
        new("setup", "bit run android stops: this machine can't build the Android app yet. What next?",
        [
            new("setup", "bit setup --platforms android, then bit run android again", true, "It installs what building the Android app needs, which bit run checks for first.", IsCode: true),
            new("studio", "Install Android Studio and open the project in it", false, "The project is built with the .NET SDK and its MAUI workload; bit setup installs exactly what it needs."),
            new("web", "Run bit run first, so the server builds the app", false, "bit run starts the web app and its server; the Android app is built on its own.")
        ]));

    public static readonly GuideStop Start = new("start", "MauiProgram", BitIconName.Code, "Where the MAUI app starts",
        "MauiProgram builds the app like Program.cs builds a server: settings, services, lifecycle events, the web view.",
        [
            new GuideText($"The MAUI project is `{BlazorHybridFacts.MauiFolder}/`, one project for every platform:"),
            new GuideTable(["File or folder", "What it is for"], BlazorHybridFacts.Structure),
            new GuideCode(BlazorHybridFacts.CreateMauiApp),
            new GuideList(
            [
                "Errors nothing caught, from `AppDomain.UnhandledException` and `TaskScheduler.UnobservedTaskException`, go to the app's exception handler (`LogException`).",
                "`AppPlatform.IsBlazorHybrid = true` tells shared code it runs in a native app, not the browser.",
                "The culture comes from what the user picked, kept in `Preferences`, else from the OS.",
                "`AddClientConfigurations` reads the `appsettings.json` files embedded in the app.",
                //#if (sentry == true)
                "`UseSentry` reports the app's crashes to Sentry; the other errors reach it through the project's telemetry.",
                //#endif
                "`ConfigureServices` registers the services (next block); `ConfigureLifecycleEvents` hands the universal links iOS and macOS open the app with to the page they point at (the app links stop).",
                "`SetupBlazorWebView` sets up each platform's web view (the next stop), and once the app is built, the settings are validated, so a missing one stops it at startup."
            ]),
            new GuideText("`ConfigureServices` in `MauiProgram.Services.cs` reuses Client.Core's registrations, the ones the web app makes, then adds what is different in a native app:"),
            new GuideCode(BlazorHybridFacts.ConfigureServices),
            new GuideText("A service for one platform only goes into that platform's extension, under `Platforms/<Platform>/Extensions/`: `AddClientMauiProjectAndroidServices`, `AddClientMauiProjectIosServices`, `AddClientMauiProjectMacCatalystServices` or `AddClientMauiProjectWindowsServices`. `ConfigureServices` calls the one for the platform being built, last."),
            new GuideCode(BlazorHybridFacts.AndroidServices),
            //#if (notification == true)
            new GuideText("Each platform's extension also registers its `IPushNotificationService`, the native push notifications of Android, iOS, macOS or Windows."),
            //#endif
            new GuideCallout(true, "Two apps, one set of registrations", "`Boilerplate.Client.Windows` registers the same services in its own `Program.Services.cs`, marked `[mirror]`: a change to one goes to the other.")
        ],
        new("where", "You add a service only the Android app uses. Where do you register it?",
        [
            new("android", "In AddClientMauiProjectAndroidServices", true, "Only the Android build calls it, so the service exists only there.", IsCode: true),
            new("services", "In MauiProgram.Services.cs, ConfigureServices", false, "That runs on iOS, macOS and Windows too, where the Android types it uses don't exist."),
            new("core", "In Client.Core, beside the shared services", false, "Client.Core is the web app's too; an Android service has no place in the browser.")
        ]));

    public static readonly GuideStop WebView = new("webview", "BlazorWebView", BitIconName.Website, "BlazorWebView: the bridge",
        "A native page hosts the web view, which loads index.html and renders Routes into it, just as the browser does.",
        [
            new GuideCode(BlazorHybridFacts.MainPage),
            new GuideList(
                "`BlazorWebView` creates each platform's native web view and loads `wwwroot/index.html` into it.",
                "It renders Client.Core's `Routes` in `#app-container`, and `HeadOutlet`, the page's title and meta tags, at the end of `head`.",
                "Every component renders inside it as it would in the browser, with HTML and CSS, while their C# runs in the app."),
            new GuideText("`SetupBlazorWebView` in `MauiProgram.cs` adds to the handler that makes the web view, so each platform's own control can be set up. `handler.PlatformView` is that control:"),
            new GuideCode(BlazorHybridFacts.WebViewMapper),
            new GuideTable(["Platform", "Web view", "What the project sets"], BlazorHybridFacts.WebViewSettings),
            new GuideText("Permissions are allowed one kind at a time on purpose: whatever is granted here, the page gets without the user ever being asked, and any script in it, an ad's included, runs in the app's own origin. To open the camera to the page, add it to that list deliberately."),
            new GuideCallout(false, "Released apps stay debuggable", "`AddBlazorWebViewDeveloperTools()` is on in every build, so a store-signed app on a real device can still be inspected from `chrome://inspect` (Android) or Safari's Web Inspector (iOS), which is how these apps are diagnosed. The project chose this; anyone with an authorized connection to the device gets a console inside the signed-in page.")
        ],
        new("camera", "A page calls getUserMedia for the camera. It works on Windows' prompt, but on Android it's refused at once. Why?",
        [
            new("allow", "AppWebChromeClient grants the microphone only, and denies the rest", true, "Android doesn't prompt for the page; the app answers, and the project allows one resource at a time."),
            new("manifest", "The camera's permission is missing from Android's manifest only", false, "Even with it, the page's request is denied by the app's chrome client before Android sees it."),
            new("https", "The web view isn't served over HTTPS", false, "The microphone works through the same web view, so it's the app's answer, not the origin.")
        ]));

    public static readonly GuideStop WebViewVersion = new("webview-version", "WebView version", BitIconName.Globe, "The web view's version matters",
        "Beside the OS's version, the web view's decides which web features the app's pages can use.",
        [
            new GuideText("The pages are HTML and CSS running in the platform's web view, so a web feature works only as far as that web view supports it. On iOS and macOS, WKWebView comes with the OS. On Windows, WebView2 updates itself with Microsoft Edge, and the installer the CD builds for `Boilerplate.Client.Windows` brings it along where it's missing. On Android, the WebView is an app of its own, updated through Google Play, and an old phone may have an old one."),
            new GuideText("So the Android app checks it when it starts, in `App.OnStart`, and in the Android build only:"),
            new GuideCode(BlazorHybridFacts.WebViewCheck),
            new GuideList(
                "Below version 85, the app logs a warning, asks the user to update the WebView through Google Play, and opens its page there. The app goes on: the user isn't blocked.",
                "A comment beside the constant, cut here, links to version 85 of Chrome and of Android System WebView, to install on an emulator and try it.",
                "Raise `minimumSupportedWebViewVersion` when the pages start to rely on a newer web feature."),
            new GuideCallout(false, "Users keep it up to date", "A current web view matters for security as much as for features: tell users to keep Android System WebView, or Microsoft Edge's WebView2, updated.")
        ],
        new("css", "A new CSS feature works in Chrome and on iOS, but looks broken on some Android phones. What do you check first?",
        [
            new("webview", "The version of those phones' Android System WebView", true, "The pages render in it, and an old one lacks newer features."),
            new("android", "The phones' Android version, against the app's minimum", false, "An app installed on them is already above the minimum; the web view's version is what differs."),
            new("maui", "The version of .NET MAUI the app was built with", false, "MAUI hosts the web view; it doesn't render the CSS.")
        ]));

    public static readonly GuideStop Services = new("services", "Platform services", BitIconName.Puzzle, "Services written per app",
        "Client.Core asks for an interface, and each app gives its own implementation: storage, external links and the rest.",
        [
            new GuideText("`MauiStorageService` implements `IStorageService` with MAUI's `Preferences`, a key-value store kept on the device, and with `SecureStorage`, encrypted by the OS, for the access and refresh tokens. A third store, in memory, holds what must not outlive the app. The code's two stores are the persistent one (`Preferences`, or `SecureStorage` for a token) and the temporary one, in memory."),
            new GuideCode(BlazorHybridFacts.Storage),
            new GuideList(
                "`persistent: false` is how signing in without remember me is honoured: the tokens stay in memory and are gone when the app closes.",
                "So a key lives in one store only, and each write takes it out of the other: `Preferences` would otherwise win in `GetItem`, and an old token would come back.",
                "`IsPersistent` answers from the persistent store, since `AuthManager` works out remember me from it on every token refresh.",
                "Tokens are never written to `Preferences`. If `SecureStorage` fails, the token is kept in memory until the app closes.",
                "`SecureStorage` can outlive the app's uninstall, so the first start after an install clears it."),
            new GuideText("`Boilerplate.Client.Windows` keeps its storage in a file encrypted with DPAPI for the current Windows user (`WindowsStorageService`). Every implementation shares these rules."),
            new GuideText("`MauiExternalNavigationService` implements `IExternalNavigationService`, which opens a link outside the app, like the terms or privacy policy:"),
            new GuideCode(BlazorHybridFacts.Navigation),
            new GuideList(
                "On Android and iOS, the link opens in the in-app browser, with the theme's background as its toolbar; on Windows and macOS, in the user's browser.",
                "A link of another app's scheme, like `vscode://`, goes to the OS, and when no app handles it, the user is told so."),
            new GuideText("`ConfigureServices` adds the rest the same way: WebAuthn, the exception handler, app updates through the store (`MauiAppUpdateService`), runtime permissions, the device's theme and status bar (`MauiDeviceCoordinator`), saving files (not on Windows), and the `HttpClient` that calls the server.")
        ],
        new("remember", "A user signs in on their phone without remember me, then closes the app. What's left of their tokens?",
        [
            new("nothing", "Nothing: they were kept in memory only", true, "persistent: false keeps them in the in-memory store, which dies with the app."),
            new("secure", "They stay in SecureStorage, unused", false, "A non-persistent write removes the key from SecureStorage and keeps it only in memory."),
            new("prefs", "They stay in Preferences until the next sign-in", false, "Tokens never go to Preferences; persistent ones go to SecureStorage.")
        ]));

    public static readonly GuideStop Links = new("links", "App links", BitIconName.OpenInNewWindow, "Links that open the app",
        "A link to your web app opens the installed app on that page, once the app is in the stores and your site vouches for it.",
        [
            new GuideText("Someone who installed the app would rather use it than the web app, so a link to the web app (in an email, a chat, a search result) opens the app on the same page. Android calls them App Links, deep links that the site verifies; iOS calls them Universal Links."),
            new GuideVisual(BlazorHybridVisuals.Links),
            new GuideText("On Android, `MainActivity` lists the paths the app claims:"),
            new GuideCode(BlazorHybridFacts.IntentFilter),
            new GuideCallout(true, "Every new page goes into DataPathPrefixes", "A page whose route isn't listed opens in the browser on Android, even with the app installed. The culture prefixes (`/en-US`, `/fa-IR` and the rest, in both cases) cover a link that starts with one."),
            new GuideCode(BlazorHybridFacts.OpenDeepLink),
            new GuideText("On iOS, nothing is listed per page: the app claims every path but the server's own, in the web app's `apple-app-site-association.json`. Server.Web serves it at `/.well-known/apple-app-site-association`, the path without an extension iOS asks for, as JSON, and `staticwebapp.config.json` does the same where the web app is hosted on Azure Static Web Apps."),
            new GuideCode(BlazorHybridFacts.AppleAssociation),
            new GuideCode(BlazorHybridFacts.Entitlements),
            new GuideText("Before the links work:"),
            new GuideList(
                "The two files name your apps, not the template's: they ship with bitplatform's own sample apps (`com.bitplatform.AdminPanel.Template` and `com.bitplatform.Todo.Template`, team `76WD644YU8`), which you replace.",
                "iOS: the `appID` in `apple-app-site-association.json` is your `<team id>.<bundle id>`. `bit pipeline` adds it when it creates the App Store signing.",
                "Android: `assetlinks.json` names your package and the SHA-256 fingerprint of the key that signs it. `bit keys android`, and `bit pipeline` when it creates that key, add it.",
                "The domain in `DataHosts` and in the `applinks:` and `webcredentials:` entitlements is your web app's.",
                "The same files let the apps use the domain's passkeys: `get_login_creds` in `assetlinks.json`, `webcredentials` in `apple-app-site-association.json` (the WebAuthn board, `/boards/webauthn`).",
                "The apps are published on Google Play and the App Store: until then, the links don't open them.")
        ],
        new("android", "You add an Invoices page. On iPhone its link opens the app; on Android it opens the browser. Why?",
        [
            new("prefix", "Its route isn't in MainActivity's DataPathPrefixes", true, "Android opens only the paths the intent filter lists; iOS takes every path but the server's."),
            new("aasa", "assetlinks.json doesn't list the new page", false, "assetlinks.json vouches for the app, not for paths; the paths are in MainActivity."),
            new("store", "The app has to be published again for the link to verify", false, "The site's files were verified already; it's the path the app doesn't claim.")
        ]));

    public static readonly GuideStop Versions = new("versions", "Store version", BitIconName.NumberSymbol, "The version number the stores see",
        "Google Play and the App Store compare a whole number, which the build works out from Version.",
        [
            new GuideText("The stores need each new build to carry a higher whole number: `versionCode` on Android, the build number on iOS. In MAUI that's `ApplicationVersion`, which `Boilerplate.Client.Maui.csproj` works out from `Version`, set once for the whole solution in `src/Directory.Build.props`, which also shows it to users as `ApplicationDisplayVersion`:"),
            new GuideCode(BlazorHybridFacts.VersionProps),
            new GuideCode(BlazorHybridFacts.ApplicationVersion),
            new GuideText("`MajorVersion`, `MinorVersion` and `PatchVersion` are read from `Version` just above it, the patch 0 when there is none. Major times a million, plus minor times a thousand, plus patch: `1.7.3` is `1007003`. Text doesn't sort as a version does (`\"1.10.0\"` comes before `\"1.9.0\"`), the number does. Try one:"),
            new GuideVisual(BlazorHybridVisuals.Versions),
            new GuideList(
                "The build stops with an error, rather than ship a number that would collide or not be accepted: minor and patch have three digits each, a fourth part or a suffix like `-rc1` would be dropped, and Google Play takes 1 to 2,100,000,000.",
                "`AppVersionCodes` in `src/Shared` uses the same formula, to store and compare the app versions it records: change one, change the other.",
                "On Windows, MAUI's package is `Version` with a fourth part of 0, `1.7.3.0`: a part of a Windows package version holds up to 65,535 and the Microsoft Store wants the fourth to be 0, so the csproj sets `ApplicationVersion` to 0 there."),
            new GuideText("The CD builds Test's apps with its run number as `ApplicationVersion`, so each Test build is newer than the last, and Production's from `Version`:"),
            new GuideCode(BlazorHybridFacts.TestBuildNumber)
        ],
        new("hotfix", "Production is 1.4.0. For a hotfix, you set Version to 1.4.0.1. What happens?",
        [
            new("error", "The build stops: a fourth part can't be told apart in versionCode", true, "1.4.0.1 would ship as 1004000, the same number as 1.4.0, so the store would refuse it. Use 1.4.1."),
            new("works", "It ships as 1004001", false, "Only major, minor and patch count; the fourth part would be dropped."),
            new("display", "It ships, showing 1.4.0.1 to users", false, "The csproj refuses to build it before the store ever sees it.")
        ]));

    public static readonly GuideStop Windows = new("windows", "Client.Windows", BitIconName.WindowsLogo, "Windows: Client.Windows or MAUI",
        "The project ships its Windows app from Boilerplate.Client.Windows, a Windows Forms app hosting WebView2.",
        [
            new GuideText("`Boilerplate.Client.Maui` also builds for Windows, but the project's Windows app is `Boilerplate.Client.Windows`: the same pages in WebView2, hosted in a Windows Forms window by `Program.cs`."),
            new GuideCode(BlazorHybridFacts.WindowsHost),
            new GuideTable(["", "Client.Windows", "Client.Maui on Windows"],
            [
                ["Windows versions", "Windows 7 SP1 and later, LTSC editions included", "Windows 10 version 1809 and later, and 11"],
                ["Speed", "Faster", "Slower"],
                ["Updates", "Updates itself with Velopack, from `WindowsUpdate:FilesUrl`", "Only through the store it came from"],
                ["Built by the CD", "Yes: a Velopack installer, which installs WebView2 where it's missing", "No"]
            ]),
            new GuideCode(BlazorHybridFacts.WindowsUpdate),
            new GuideText("It checks for a newer release at `WindowsUpdate:FilesUrl` each time it starts and downloads it; with `AutoReload`, it restarts into it at once, otherwise the update is applied the next time the app starts. The CD sets `FilesUrl` from the `WINDOWS_UPDATE_FILES_URL` variable. The Force update board, `/boards/force-update`, has how an app too old for the server is made to update."),
            new GuideList(
                "Use Client.Windows for the Windows app: it reaches the most machines and runs best.",
                "Use Client.Maui's Windows output only if you want one codebase to build every platform, Windows included.")
        ],
        new("old-windows", "A customer's shop PCs still run Windows 7 SP1. Which Windows app do you give them?",
        [
            new("windows", "Client.Windows's installer", true, "It runs from Windows 7 SP1 on."),
            new("maui", "Client.Maui's Windows build", false, "It needs Windows 10 version 1809."),
            new("web", "Neither: only the web app runs there", false, "Client.Windows runs there too.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Hybrid, Run, Start, WebView, WebViewVersion, Services, Links, Versions, Windows];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Devices3, "The native apps render Client.Core's components in a web view, with all of .NET native beside them."),
        new(BitIconName.Play, "bit run android, ios, macos or windows starts each app; bit setup --platforms gets a machine ready."),
        new(BitIconName.Code, "MauiProgram reuses Client.Core's services; a service for one platform goes into its Platforms extension."),
        new(BitIconName.Website, "BlazorWebView loads index.html and renders Routes; each platform's web view is set up in SetupBlazorWebView."),
        new(BitIconName.Globe, "The web view's version decides the web features; the Android app asks for WebView 85 or later."),
        new(BitIconName.Puzzle, "Each app implements Client.Core's interfaces: tokens in SecureStorage, links in the in-app browser."),
        new(BitIconName.OpenInNewWindow, "App links: each new page into DataPathPrefixes for Android; your apps in the .well-known files; published apps."),
        new(BitIconName.NumberSymbol, "ApplicationVersion = major x 1,000,000 + minor x 1,000 + patch, from Version."),
        new(BitIconName.WindowsLogo, "Windows ships from Client.Windows: every Windows from 7 SP1 on, faster, updates itself.")
    ];
}
