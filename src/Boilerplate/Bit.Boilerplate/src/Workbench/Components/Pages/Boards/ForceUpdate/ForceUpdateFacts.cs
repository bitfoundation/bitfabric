//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.ForceUpdate;

/// <summary>A part of the force update's chain: what it is, the type that does it, and what it hands on.</summary>
public sealed record ForceUpdateLink(string IconName, string Title, string Type, string Note);

/// <summary>A moment of the timeline: when, what happens if every request is checked, and what happens if only startup is.</summary>
public sealed record ForceUpdateMoment(string Time, string Event, string EveryRequest, string StartupOnly, bool Refused = false);

/// <summary>How a platform updates: the platforms, the implementation of IAppUpdateService, what it does, and who finishes the update.</summary>
public sealed record ForceUpdatePlatform(string IconName, string Platforms, string Service, string[] Steps, string Finish);

/// <summary>
/// What the force update board shows, read from the code it points at. The excerpts are the project's code, trimmed to the
/// lines a block is about.
/// </summary>
public static class ForceUpdateFacts
{
    public const string RequestHeadersFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/HttpMessageHandlers/RequestHeadersDelegatingHandler.cs";
    public const string TelemetryContextFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/AppTelemetryContext.cs";
    public const string BuildPropsFile = "src/Directory.Build.props";
    public const string MiddlewareFile = "src/Server/Boilerplate.Server.Api/Infrastructure/RequestPipeline/ForceUpdateMiddleware.cs";
    public const string AppSettingsFile = "src/Server/Boilerplate.Server.Api/appsettings.json";
    public const string ServerApiSettingsFile = "src/Server/Boilerplate.Server.Api/ServerApiSettings.cs";
    public const string ExceptionFile = "src/Shared/Infrastructure/Exceptions/ClientNotSupportedException.cs";
    public const string ExceptionHandlerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/HttpMessageHandlers/ExceptionDelegatingHandler.cs";
    public const string SharedExceptionHandlerFile = "src/Shared/Infrastructure/Services/SharedExceptionHandler.cs";
    public const string AuthManagerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/AuthManager.cs";
    public const string SnackBarFile = "src/Client/Boilerplate.Client.Core/Components/Layout/ForceUpdateSnackBar.razor";
    public const string SnackBarCodeFile = "src/Client/Boilerplate.Client.Core/Components/Layout/ForceUpdateSnackBar.razor.cs";
    public const string MainLayoutFile = "src/Client/Boilerplate.Client.Core/Components/Layout/MainLayout.razor";
    //#if (module != "Sales")
    public const string NavPanelFile = "src/Client/Boilerplate.Client.Core/Components/Layout/NavMenu/AppNavPanel.razor";
    //#endif
    public const string UpdateServiceFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/Contracts/IAppUpdateService.cs";
    public const string WebUpdateServiceFile = "src/Client/Boilerplate.Client.Web/Infrastructure/Services/WebAppUpdateService.cs";
    public const string AppTsFile = "src/Client/Boilerplate.Client.Core/Scripts/App.ts";
    public const string BswupTsFile = "src/Client/Boilerplate.Client.Core/Scripts/bswup.ts";
    public const string WindowsUpdateServiceFile = "src/Client/Boilerplate.Client.Windows/Infrastructure/Services/WindowsAppUpdateService.cs";
    public const string WindowsSettingsFile = "src/Client/Boilerplate.Client.Windows/appsettings.json";
    public const string WindowsProgramFile = "src/Client/Boilerplate.Client.Windows/Program.cs";
    public const string LinuxUpdateServiceFile = "src/Client/Boilerplate.Client.Linux/Infrastructure/Services/LinuxAppUpdateService.cs";
    public const string LinuxSettingsFile = "src/Client/Boilerplate.Client.Linux/appsettings.json";
    public const string MauiUpdateServiceFile = "src/Client/Boilerplate.Client.Maui/Infrastructure/Services/MauiAppUpdateService.cs";
    public const string CiFile = ".github/workflows/ci.yml";
    public const string CdFile = ".github/workflows/cd-template.yml";
    //#if (signalR == true)
    public const string HubConnectionFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/AppHubConnection.cs";
    public const string CoordinatorFile = "src/Client/Boilerplate.Client.Core/Components/AppClientCoordinator.cs";
    //#endif

    // The pipeline that runs the middleware: Server.Web's when it serves the api too, Server.Api's when the api runs on its own.
    //#if (api == "Integrated")
    public const string PipelineFile = "src/Server/Boilerplate.Server.Web/Program.Middlewares.cs";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string PipelineFile = "src/Server/Boilerplate.Server.Api/Program.Middlewares.cs";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    /// <summary>The chain, in the order a refused request travels it.</summary>
    public static readonly ForceUpdateLink[] Chain =
    [
        new(BitIconName.Send, "The app says its version", "RequestHeadersDelegatingHandler", "X-App-Version and X-App-Platform on every request to your server"),
        new(BitIconName.Filter, "The server compares", "ForceUpdateMiddleware", "below the minimum: it throws ClientNotSupportedException"),
        new(BitIconName.Megaphone, "The app hears it", "ExceptionDelegatingHandler", "publishes FORCE_UPDATE, a message that waits for its listener"),
        new(BitIconName.Warning, "The user is told", "ForceUpdateSnackBar", "a message they can't close, with an Update button"),
        new(BitIconName.Download, "The app updates", "IAppUpdateService", "each platform its own way: reload, restart or the store")
    ];

    /// <summary>The guide's scenario: a user still on 1.0.0 when the minimum goes up.</summary>
    public static readonly ForceUpdateMoment[] Timeline =
    [
        new("9:00", "The user opens the web app, version 1.0.0", "works", "works"),
        new("10:00", "You deploy a breaking change and set MinimumSupportedWebAppVersion to 1.1.0", "the server now refuses 1.0.0", "nothing checks a running app"),
        new("10:05", "The user, still in the app, saves something", "refused: the update message shows at once", "the old app calls the new api: errors or wrong data", Refused: true),
        new("next day", "The user restarts the app", "already updated", "only now asked to update")
    ];

    /// <summary>The server version the minimum rule's visual compares against.</summary>
    public const string RuleServerVersion = "2.3.0";

    /// <summary>The minimums the reader can set for the platform; null is the appsettings.json default.</summary>
    public static readonly string?[] RuleMinimums = [null, "2.2.0"];

    /// <summary>The client versions the reader can send.</summary>
    public static readonly string[] RuleClients = ["1.9.0", "2.1.0", "2.4.0"];

    public static readonly ForceUpdatePlatform[] Platforms =
    [
        new(BitIconName.Globe, "Web", "WebAppUpdateService",
            ["asks the service worker (bit Bswup) for the new version", "activates it as soon as it's downloaded", "reloads the page"],
            "The app does it all."),
        new(BitIconName.WindowsLogo, "Windows", "WindowsAppUpdateService",
            ["asks Velopack for a release at WindowsUpdate:FilesUrl", "downloads it", "applies it and restarts the app"],
            "The app does it all, once FilesUrl is set."),
        new(BitIconName.TVMonitor, "Linux", "LinuxAppUpdateService",
            ["asks Velopack for a release at LinuxUpdate:FilesUrl", "downloads it", "applies it and restarts the app"],
            "The app does it all, once FilesUrl is set."),
        new(BitIconName.CellPhone, "Android, iOS and macOS", "MauiAppUpdateService",
            ["opens the app's page in Google Play, the App Store or the Mac App Store"],
            "The user installs the update.")
    ];

    public static readonly GuideExcerpt Headers = new(RequestHeadersFile, """
        var isInternalRequest = request.HasExternalApiAttribute() is false;
        if (isInternalRequest)
        {
            if (request.Headers.Contains("X-App-Version") is false)
                request.Headers.Add("X-App-Version", telemetryContext.AppVersion);
            if (request.Headers.Contains("X-App-Platform") is false)
                request.Headers.Add("X-App-Platform", AppPlatform.Type.ToString());
        }
        else
        {
            request.Headers.Remove("X-Origin"); // ... it might be rejected by some external APIs due to CORS limitations.
        }
        """, [1, 5, 7, 11]);

    public static readonly GuideExcerpt AppVersion = new(TelemetryContextFile, """
        public virtual string? AppVersion { get; set; } = typeof(AppTelemetryContext).Assembly.GetName().Version?.ToString(3);
        """, []);

    public static readonly GuideExcerpt ProjectVersion = new(BuildPropsFile, """
        <Version>0.0.1</Version>
        <ApplicationDisplayVersion>$(Version)</ApplicationDisplayVersion>
        """, [1]);

    //#if (signalR == true)
    public static readonly GuideExcerpt HubHandlers = new(HubConnectionFile, """
        .WithUrl(new Uri(httpClient.BaseAddress!, "app-hub?origin=" + Uri.EscapeDataString(xOrigin)), options =>
        {
            // ...
            options.HttpMessageHandlerFactory = httpClientHandler => sp.GetRequiredService<HttpMessageHandlersChainFactory>().Invoke(httpClientHandler);
        """, [4]);

    public static readonly GuideExcerpt HubError = new(CoordinatorFile, """
        if (hubConnection.IsHubException(exception))
        {
            // ...
            else if (exception.Message.EndsWith(nameof(AppStrings.ForceUpdateTitle)))
            {
                PubSubService.Publish(ClientAppMessages.FORCE_UPDATE);
            }
        }
        """, [4, 6]);
    //#endif

    public static readonly GuideExcerpt Middleware = new(MiddlewareFile, """
        public async Task InvokeAsync(HttpContext context)
        {
            if (Version.TryParse(context.Request.Headers["X-App-Version"].FirstOrDefault(), out var appVersion)
                && Enum.TryParse<AppPlatformType>(context.Request.Headers["X-App-Platform"].FirstOrDefault(), ignoreCase: true, out var appPlatformType)
                && Enum.IsDefined(appPlatformType)) // TryParse also accepts numeric strings, e.g. "999", which are not real platforms.
            {
                // A minimum set for the platform wins. Without one, a client is supported unless its major version is behind the server's.
                var minVersion = settings.GetMinimumSupportedAppVersion(appPlatformType);

                if (appVersion < minVersion)
                {
                    throw new ClientNotSupportedException().WithData("Reason", $"The client version '{appVersion}' is not supported. Minimum supported version is '{minVersion}'.");
                }
            }

            await next(context);
        }
        """, [3, 4, 8, 10, 12, 16]);

    public static readonly GuideExcerpt Pipeline = new(PipelineFile, """
        app.UseCors();

        app.UseMiddleware<ForceUpdateMiddleware>();

        app.UseAuthentication();
        """, [3]);

    public static readonly GuideExcerpt Settings = new(AppSettingsFile, """
        "SupportedAppVersions": {
            "MinimumSupportedAndroidAppVersion": null,
            "MinimumSupportedIosAppVersion": null,
            "MinimumSupportedMacOSAppVersion": null,
            "MinimumSupportedWindowsAppVersion": null,
            "MinimumSupportedLinuxAppVersion": null,
            "MinimumSupportedWebAppVersion": null,
            "MinimumSupportedAppVersion_Comment": "A value wins. Empty: a client is supported unless its major version is behind the server's."
        },
        """, [2, 3, 4, 5, 6, 7]);

    public static readonly GuideExcerpt SettingsClass = new(ServerApiSettingsFile, """
        public Version ServerVersion { get; set; } = typeof(ServerApiSettings).Assembly.GetName().Version!;

        public Version GetMinimumSupportedAppVersion(AppPlatformType platformType)
        {
            return SupportedAppVersions?.GetMinimumSupportedAppVersion(platformType) ?? new Version(ServerVersion.Major, 0);
        }

        // SupportedAppVersionsOptions
        public Version? GetMinimumSupportedAppVersion(AppPlatformType platformType)
        {
            return platformType switch
            {
                AppPlatformType.Android => MinimumSupportedAndroidAppVersion,
                AppPlatformType.Ios => MinimumSupportedIosAppVersion,
                AppPlatformType.MacOS => MinimumSupportedMacOSAppVersion,
                AppPlatformType.Windows => MinimumSupportedWindowsAppVersion,
                AppPlatformType.Web => MinimumSupportedWebAppVersion,
                AppPlatformType.Linux => MinimumSupportedLinuxAppVersion,
                _ => throw new ArgumentOutOfRangeException(nameof(platformType), platformType, null)
            };
        }
        """, [1, 5, 11]);

    public static readonly GuideExcerpt NotSupported = new(ExceptionFile, """
        public partial class ClientNotSupportedException : BadRequestException
        {
            public ClientNotSupportedException()
                : this(nameof(AppStrings.ForceUpdateTitle))
            {
            }
            // ... other constructors ...
        }
        """, [1, 4]);

    public static readonly GuideExcerpt Publish = new(ExceptionHandlerFile, """
        catch (ClientNotSupportedException)
        {
            pubSubService.Publish(ClientAppMessages.FORCE_UPDATE, persistent: true);
            throw;
        }
        """, [3, 4]);

    public static readonly GuideExcerpt Ignore = new(SharedExceptionHandlerFile, """
        public virtual bool IgnoreException(Exception exception)
        {
            // Ignoring exception here will prevent it from being logged in both client and server.

            if (exception is ClientNotSupportedException)
                return true;

            // ...
        }
        """, [5, 6]);

    public static readonly GuideExcerpt SignOut = new(AuthManagerFile, """
        catch (Exception exp) when (exp is TransientException or UnauthorizedException or ResourceNotFoundException or ClientNotSupportedException)
        {
            // If the client's access token is expired, the client would attempt to refresh it,
            // but if the client is offline or outdated, the refresh token request will fail.
            // These exceptions are intentionally ignored in these cases.
        }
        """, [1]);

    public static readonly GuideExcerpt SnackBar = new(SnackBarFile, """
        <BitSnackBar @ref="bitSnackBar" Persistent Class="force-update-snack-bar" Style="margin-block-end:var(--app-bottom-bar-lift,0rem)">
            <TitleTemplate>
                <BitText Typography="BitTypography.H5">@Localizer[nameof(AppStrings.ForceUpdateTitle)]</BitText>
            </TitleTemplate>
            <BodyTemplate>
                <BitText Typography="BitTypography.Body1">@Localizer[nameof(AppStrings.ForceUpdateBody)]</BitText>
                <BitButton OnClick="WrapHandled(Update)" IconName="@BitIconName.Download">
                    @Localizer[nameof(AppStrings.Update)]
                </BitButton>
            </BodyTemplate>
        </BitSnackBar>
        """, [1, 7]);

    public static readonly GuideExcerpt SnackBarCode = new(SnackBarCodeFile, """
        protected override async Task OnAfterFirstRenderAsync()
        {
            await base.OnAfterFirstRenderAsync();

            unsubscribe = PubSubService.Subscribe(ClientAppMessages.FORCE_UPDATE, async (_) =>
            {
                if (isShown) return;

                isShown = true;
                await bitSnackBar.Info(Localizer[nameof(AppStrings.ForceUpdateTitle)], Localizer[nameof(AppStrings.ForceUpdateBody)]);
            });
        }

        private async Task Update()
        {
            await appUpdateService.ForceUpdate();
        }
        """, [1, 5, 7, 10, 16]);

    public static readonly GuideExcerpt UpdateService = new(UpdateServiceFile, """
        public interface IAppUpdateService
        {
            Task ForceUpdate();
        }
        """, [3]);

    public static readonly GuideExcerpt WebUpdate = new(WebUpdateServiceFile, """
        public async Task ForceUpdate()
        {
            const bool autoReload = true;
            await jsRuntime.InvokeVoidAsync("App.tryUpdatePwa", autoReload);
        }
        """, [4]);

    public static readonly GuideExcerpt TryUpdatePwa = new(AppTsFile, """
        public static async tryUpdatePwa(autoReload: boolean) {
            const bswup = window.BitBswup; // https://bitplatform.dev/bswup
            if (!bswup) return;

            // Without a service worker, as in a private window, a reload brings the newest version.
            const registration = await navigator.serviceWorker?.getRegistration();
            if (autoReload && registration === undefined) return location.reload();

            if (autoReload) {
                if (await bswup.skipWaiting()) return; // Use new service worker if available and reload the page.
            }

            const bswupProgress = window.BitBswupProgress;
            if (!bswupProgress) return;

            bswupProgress.config({ autoReload });

            await bswup.checkForUpdate();

            // With nothing newer there, a version that comes later doesn't reload the page by itself.
            if (!registration?.installing && !registration?.waiting) bswupProgress.config({ autoReload: false });
        }
        """, [7, 10, 18]);

    public static readonly GuideExcerpt WindowsUpdate = new(WindowsUpdateServiceFile, """
        public async Task ForceUpdate()
        {
            var windowsUpdateSettings = settings.WindowsUpdate;
            if (string.IsNullOrWhiteSpace(windowsUpdateSettings?.FilesUrl))
                return;
            windowsUpdateSettings.AutoReload = true; // Force update to reload the app after update
            await Update();
        }

        public async Task Update()
        {
            // ... no FilesUrl: logs a warning and returns ...
            await updateLock.WaitAsync();
            try
            {
                var updateManager = new UpdateManager(windowsUpdateSettings.FilesUrl);
                var updateInfo = await updateManager.CheckForUpdatesAsync();
                if (updateInfo is null) return; // ... after logging that no newer release is there

                await updateManager.DownloadUpdatesAsync(updateInfo);
                if (windowsUpdateSettings.AutoReload)
                {
                    updateManager.ApplyUpdatesAndRestart(updateInfo);
                }
            }
            finally
            {
                updateLock.Release();
            }
        }
        """, [4, 6, 13, 16, 20, 23]);

    public static readonly GuideExcerpt WindowsSettings = new(WindowsSettingsFile, """
        "WindowsUpdate": {
            "FilesUrl": null,
            "AutoReload": false
        },
        """, [2]);

    public static readonly GuideExcerpt MauiUpdate = new(MauiUpdateServiceFile, """
        public async Task ForceUpdate()
        {
            await AppStoreInfo.Current.OpenApplicationInStoreAsync();
        }
        """, [3]);

    //#if (module != "Sales")
    public static readonly GuideExcerpt VersionButton = new(NavPanelFile, """
        <BitActionButton Class="app-version" OnClick="WrapHandled(UpdateApp)">
            <BitText Class="app-latin-digits" Typography="BitTypography.Caption2">@TelemetryContext.AppVersion</BitText>
        </BitActionButton>
        """, [1]);
    //#endif

    public static readonly GuideExcerpt CiCheck = new(CiFile, """
        - name: Check that the api still works for the app versions it supports
          run: bit api check
        """, [2]);

    public static readonly GuideExcerpt CdCheck = new(CdFile, """
        - name: Check the api against the released versions
          if: inputs.ENV_NAME == 'Production'
          run: bit api check --release
        """, [3]);

    public static readonly BoardSource[] Sources =
    [
        new(RequestHeadersFile),
        new(TelemetryContextFile),
        new(BuildPropsFile),
        //#if (signalR == true)
        new(HubConnectionFile),
        new(CoordinatorFile),
        //#endif
        new(MiddlewareFile),
        new(PipelineFile),
        new(AppSettingsFile),
        new(ServerApiSettingsFile),
        new(ExceptionFile),
        new(ExceptionHandlerFile),
        new(SharedExceptionHandlerFile),
        new(AuthManagerFile),
        new(SnackBarFile),
        new(SnackBarCodeFile),
        new(MainLayoutFile),
        //#if (module != "Sales")
        new(NavPanelFile),
        //#endif
        new(UpdateServiceFile),
        new(WebUpdateServiceFile),
        new(AppTsFile),
        new(BswupTsFile),
        new(WindowsUpdateServiceFile),
        new(WindowsSettingsFile),
        new(WindowsProgramFile),
        new(LinuxUpdateServiceFile),
        new(LinuxSettingsFile),
        new(MauiUpdateServiceFile),
        new(CiFile),
        new(CdFile),
        new("bit api check --help and bit api release --help"),
        new("Ask your own question", "https://bitplatform.dev/ask")
    ];
}
