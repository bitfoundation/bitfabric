//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Messaging;

/// <summary>A way a message reaches PubSubService: where it starts, what carries it, and when to use it.</summary>
public sealed record MessagingChannel(string IconName, string From, string Via, string Use);

/// <summary>A step of a push notification, from the server's request to the page the tap opens.</summary>
public sealed record MessagingPushStep(string IconName, string Title, string Text);

/// <summary>
/// What the Messaging board shows, read from the code it points at. SignalR's parts exist only with signalR, push
/// notifications only with notification; the excerpts are the project's code, trimmed to the lines a block is about.
/// </summary>
public static class MessagingFacts
{
    //#if (notification == true)
    public const string Title = "Messaging and push notifications";
    public const string Lead = "How any part of the app tells the others what happened, and how a push notification opens the right page.";
    public const string Summary = "How the app's parts tell each other what happened: PubSubService and the channels into it, AppClientCoordinator, notifications and push notifications, stop by stop.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string Title = "Messaging";
    public const string Lead = "How any part of the app tells the others what happened, and how the app shows a notification.";
    public const string Summary = "How the app's parts tell each other what happened: PubSubService and the channels into it, AppClientCoordinator and notifications, stop by stop.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public const string ClientAppMessagesFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/ClientAppMessages.cs";
    public const string PubSubServiceFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/PubSubService.cs";
    public const string SnackBarServiceFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/SnackBarService.cs";
    public const string AppSnackBarFile = "src/Client/Boilerplate.Client.Core/Components/Layout/AppSnackBar.razor.cs";
    public const string ThemeServiceFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/ThemeService.cs";
    public const string MainLayoutFile = "src/Client/Boilerplate.Client.Core/Components/Layout/MainLayout.razor.cs";
    public const string MauiProgramFile = "src/Client/Boilerplate.Client.Maui/MauiProgram.cs";
    public const string AppJsBridgeFile = "src/Client/Boilerplate.Client.Core/Components/Layout/AppJsBridge.razor.cs";
    public const string AppTsFile = "src/Client/Boilerplate.Client.Core/Scripts/App.ts";
    public const string EventsTsFile = "src/Client/Boilerplate.Client.Core/Scripts/events.ts";
    public const string ServiceWorkerFile = "src/Client/Boilerplate.Client.Web/wwwroot/service-worker.js";
    public const string CoordinatorFile = "src/Client/Boilerplate.Client.Core/Components/AppClientCoordinator.cs";
    public const string NotificationExtensionsFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Extensions/NotificationExtensions.cs";
    public const string AppMenuFile = "src/Client/Boilerplate.Client.Core/Components/Layout/Header/AppMenu.razor.cs";
    public const string NotificationPreferenceFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/NotificationPreferenceService.cs";

    public static readonly GuideExcerpt Publish = new(SnackBarServiceFile, """
        public partial class SnackBarService
        {
            [AutoInject] private readonly PubSubService pubSubService = default!;

            public void Show(string title, string body = "", BitColor color = BitColor.Info)
            {
                pubSubService.Publish(ClientAppMessages.SHOW_SNACK, (title, body, color), persistent: true);
            }
        }
        """, [7]);

    public static readonly GuideExcerpt Subscribe = new(AppSnackBarFile, """
        public partial class AppSnackBar
        {
            private Action? unsubscribe;
            private BitSnackBar snackBarRef = default!;

            protected override async Task OnAfterFirstRenderAsync()
            {
                await base.OnAfterFirstRenderAsync();

                unsubscribe = PubSubService.Subscribe(ClientAppMessages.SHOW_SNACK, async args =>
                {
                    var (title, body, color) = ((string, string, BitColor))args!;

                    await snackBarRef.Show(title, body, color);
                });
            }

            protected override async ValueTask DisposeAsync(bool disposing)
            {
                unsubscribe?.Invoke();

                await base.DisposeAsync(disposing);
            }
        }
        """, [3, 10, 12, 20]);

    public static readonly GuideExcerpt PersistentStore = new(PubSubServiceFile, """
        public void Publish(string message, object? payload = null, bool persistent = false, bool keepLatest = false)
        {
            if (TryDeliver(message, payload, keepLatest) || keepLatest || persistent is false) return;

            lock (handlersLock)
            {
                // ...
                persistentMessages.Add((message, payload));
            }
        }

        public Action Subscribe(string message, Func<object?, Task> handler)
        {
            // ...
                // If persistent messages exist for this message, publish them immediately.
                var pendingMessages = persistentMessages.Where(p => p.message == message).ToArray();
                persistentMessages.RemoveAll(p => p.message == message);
            // ...
        }
        """, [3, 8, 16, 17]);

    public static readonly GuideExcerpt MauiSubscriber = new(MauiProgramFile, """
        mauiApp.Services.GetRequiredService<PubSubService>()
            .Subscribe(ClientAppMessages.PAGE_DATA_CHANGED, async (args) =>
            {
                var (title, _, __) = ((string?, string?, bool))args!;
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    Application.Current!.Windows.First().Title = title ?? "Boilerplate";
                });
            });
        """, [1, 2, 7]);

    //#if (signalR == true)
    public static readonly GuideExcerpt ClientAppMessages = new(ClientAppMessagesFile, """
        public partial class ClientAppMessages
            : SharedAppMessages
        {
            public const string SHOW_SNACK = nameof(SHOW_SNACK);
            public const string SHOW_DEV_TOOLS = nameof(SHOW_DEV_TOOLS);
            public const string THEME_CHANGED = nameof(THEME_CHANGED);
            public const string IS_ONLINE_CHANGED = nameof(IS_ONLINE_CHANGED);
            public const string PAGE_DATA_CHANGED = nameof(PAGE_DATA_CHANGED);
            // ...
        }
        """, [2, 4, 6]);
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly GuideExcerpt ClientAppMessages = new(ClientAppMessagesFile, """
        public partial class ClientAppMessages
        {
            public const string SHOW_SNACK = nameof(SHOW_SNACK);
            public const string SHOW_DEV_TOOLS = nameof(SHOW_DEV_TOOLS);
            public const string THEME_CHANGED = nameof(THEME_CHANGED);
            public const string IS_ONLINE_CHANGED = nameof(IS_ONLINE_CHANGED);
            public const string PAGE_DATA_CHANGED = nameof(PAGE_DATA_CHANGED);
            // ...
            public const string PROFILE_UPDATED = nameof(PROFILE_UPDATED);
            public const string BACKGROUND_JOB_PROGRESS = nameof(BACKGROUND_JOB_PROGRESS);
            public const string NAVIGATE_TO = nameof(NAVIGATE_TO);
            // ...
        }
        """, [3, 5, 9, 10, 11]);
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideExcerpt JsBridge = new(AppJsBridgeFile, """
        [JSInvokable(nameof(ShowDevTools))]
        public async Task ShowDevTools(string? panel)
        {
            PubSubService.Publish(ClientAppMessages.SHOW_DEV_TOOLS, panel);
        }

        [JSInvokable(nameof(PublishMessage))]
        public async Task PublishMessage(string message, string? payload)
        {
            PubSubService.Publish(message, payload);
        }
        """, [7, 8, 10]);

    public static readonly GuideExcerpt JsCalls = new("From any JavaScript in the app", """
        App.publishMessage('CUSTOM_EVENT', JSON.stringify({ data: 'some data' }));

        App.showDevTools();
        App.showDevTools('logs level:error');
        """, [1, 3, 4]);

    public static readonly GuideExcerpt WindowMessage = new("From a same-origin frame, popup or opener", """
        window.postMessage({
            key: 'PUBLISH_MESSAGE',
            message: 'CUSTOM_EVENT',
            payload: 'value'
        }, window.location.origin);
        """, [2, 5]);

    public static readonly GuideExcerpt Events = new(EventsTsFile, """
        window.addEventListener('message', handleMessage);
        if ('serviceWorker' in navigator) {
            navigator.serviceWorker.addEventListener('message', handleMessage);
        }

        window.addEventListener('storage', handleStorage);

        function handleStorage(e: StorageEvent) {
            if (e.storageArea !== window.localStorage) return;

            App.publishMessage('LOCAL_STORAGE_CHANGED', e.key);
        }

        function handleMessage(e: MessageEvent) {
            const isFromWindow = e.currentTarget === window;
            const isCrossOrigin = e.origin !== window.location.origin;
            if (isFromWindow && (isCrossOrigin || !e.origin)) return;

            if (e.data?.key === 'PUBLISH_MESSAGE') {
                App.publishMessage(e.data?.message, e.data?.payload);
            }
        }
        """, [1, 3, 6, 11, 17, 19, 20]);

    public static readonly GuideExcerpt NavigateTo = new(CoordinatorFile, """
        unsubscribes.Add(PubSubService.Subscribe(ClientAppMessages.NAVIGATE_TO, async (uri) =>
        {
            var (url, replace, forceLoad) = ParseNavigateToOptions(uri?.ToString()!);

            if (Uri.IsAppRelativeUrl(url, requireLeadingSlash: false) is false)
                return;

            NavigationManager.NavigateTo(url, forceLoad, replace);
        }));
        """, [3, 5, 8]);

    public static readonly GuideExcerpt NotificationAvailable = new(NotificationExtensionsFile, """
        public static class NotificationExtensions
        {
            extension(Notification notification)
            {
                public async Task<bool> IsNotificationAvailable()
                {
                    var isPresent = await notification.IsSupported();
                    if (isPresent)
                    {
                        if (await notification.GetPermission() is NotificationPermission.Granted)
                            return true;
                    }
                    return false;
                }
            }
        }
        """, [5, 7, 10]);

    public static readonly GuideExcerpt NotificationUse = new("Showing one from a component", """
        [AutoInject] private Notification notification = default!;

        private async Task ShowNotification()
        {
            var permission = await notification.RequestPermission();

            if (permission is NotificationPermission.Granted)
            {
                await notification.Show("My App", new NotificationOptions
                {
                    Body = "This is a notification message",
                    Icon = "/images/icons/bit-icon-512.png",
                    Data = new Dictionary<string, string> { { "pageUrl", "/dashboard" } }
                });
            }
        }
        """, [1, 5, 9, 13]);

    public static readonly GuideExcerpt NotificationSwitch = new(AppMenuFile, """
        private async Task ToggleNotifications()
        {
            var enable = notificationsEnabled is false;

            if (enable)
            {
                // Asked first, so the prompt is still tied to the click that got us here.
                // ... the platform's permission prompt
            }

            await notificationPreferenceService.SetEnabled(enable);

            // ... push subscribe or unsubscribe

            await RefreshNotificationsState();

            await ConfirmNotifications(enable);
        }
        """, [7, 11, 17]);

    //#if (signalR == true)
    public const string HubFile = "src/Server/Boilerplate.Server.Api/Infrastructure/SignalR/AppHub.cs";
    public const string SharedAppMessagesFile = "src/Shared/Infrastructure/Services/SharedAppMessages.cs";
    public const string ClientProxyExtensionsFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Extensions/IClientProxyExtensions.cs";
    public const string UserControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/UserController.cs";
    public const string DiagnosticControllerFile = "src/Server/Boilerplate.Server.Api/Features/Diagnostic/DiagnosticController.cs";
    public const string UserSessionFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Models/UserSession.cs";
    public const string ChatbotToolsFile = "src/Server/Boilerplate.Server.Api/Infrastructure/SignalR/AppChatbot.Tools.cs";

    public static readonly GuideExcerpt SharedAppMessages = new(SharedAppMessagesFile, """
        public partial class SharedAppMessages
        {
            #region Server commands to client
            public const string SHOW_MESSAGE = nameof(SHOW_MESSAGE);
            public const string NAVIGATE_TO = nameof(NAVIGATE_TO);
            public const string CHANGE_CULTURE = nameof(CHANGE_CULTURE);
            public const string CHANGE_THEME = nameof(CHANGE_THEME);
            // ...
            #endregion

            #region Server announcements to client
            public const string SESSION_REVOKED = nameof(SESSION_REVOKED);
            public const string PROFILE_UPDATED = nameof(PROFILE_UPDATED);
            public const string BACKGROUND_JOB_PROGRESS = nameof(BACKGROUND_JOB_PROGRESS);
            // ...
            #endregion

            #region Client commands to server
            public const string ChangeAuthenticationState = nameof(ChangeAuthenticationState);
            // ...
            #endregion

            public const string PUBLISH_MESSAGE = nameof(PUBLISH_MESSAGE);
        }
        """, [3, 11, 18, 23]);

    public static readonly GuideExcerpt PublishExtension = new(ClientProxyExtensionsFile, """
        extension(IClientProxy clientProxy)
        {
            public async Task Publish(string sharedAppMessage, object? args, CancellationToken cancellationToken)
            {
                await clientProxy.SendAsync(SharedAppMessages.PUBLISH_MESSAGE, sharedAppMessage, args, cancellationToken);
            }
        }
        """, [3, 5]);

    public static readonly GuideExcerpt ProfilePublish = new(UserControllerFile, """
        // Notify other sessions of the user that user's info has been updated, so they'll update their UI.
        var currentUserSessionId = User.GetSessionId();
        var userSessionIdsExceptCurrentUserSessionId = await DbContext.UserSessions
            .Where(us => us.UserId == user.Id && us.Id != currentUserSessionId && us.SignalRConnectionId != null)
            .Select(us => us.SignalRConnectionId!)
            .ToArrayAsync(cancellationToken);
        await appHubContext.Clients.Clients(userSessionIdsExceptCurrentUserSessionId).Publish(SharedAppMessages.PROFILE_UPDATED, updatedUser, cancellationToken);
        """, [4, 5, 7]);

    public static readonly GuideExcerpt PublishBridge = new(CoordinatorFile, """
        hubConnection.Remove(SharedAppMessages.PUBLISH_MESSAGE);
        signalROnDisposables.Add(hubConnection.On(SharedAppMessages.PUBLISH_MESSAGE, async (string message, object? payload) =>
        {
            logger.LogInformation("SignalR Message {Message} received from server to publish.", message);
            PubSubService.Publish(message, payload);
            return true;
        }));
        """, [2, 5]);

    public static readonly GuideExcerpt ProfileSubscriber = new(MainLayoutFile, """
        unsubscribers.Add(pubSubService.Subscribe(ClientAppMessages.PROFILE_UPDATED, async payload =>
        {
            if (payload is null) return;

            var updatedUser = payload is JsonElement jsonDocument
                ? jsonDocument.Deserialize(jsonSerializerOptions.GetTypeInfo<UserDto>())!
                : (UserDto)payload;

            if (updatedUser.Id != currentUser?.Id) return;

            currentUser = updatedUser;
            // ...
        }));
        """, [5, 6, 7]);

    public static readonly GuideExcerpt InvokeOnServer = new(DiagnosticControllerFile, """
        var withAction = await appHubContext.Clients.Client(signalRConnectionId).InvokeAsync<bool>(SharedAppMessages.SHOW_MESSAGE, $"Open terms page. {TimeProvider.GetUtcNow():HH:mm:ss} UTC", new Dictionary<string, string?> { { "pageUrl", PageUrls.Terms }, { "action", "testAction" } }, cancellationToken);

        // Which of the two got through, not just whether anything did: a client that shows a plain message but
        // no custom action is a different diagnosis from one the message never reached.
        var delivered = withAction
            ? "with custom action"
            : await appHubContext.Clients.Client(signalRConnectionId).InvokeAsync<bool>(SharedAppMessages.SHOW_MESSAGE, $"Simple message. {TimeProvider.GetUtcNow():HH:mm:ss} UTC", null, cancellationToken)
                ? "as a simple message, the custom action was refused"
                : "no";
        """, [1, 7]);

    public static readonly GuideExcerpt ShowMessageHandler = new(CoordinatorFile, """
        hubConnection.Remove(SharedAppMessages.SHOW_MESSAGE);
        signalROnDisposables.Add(hubConnection.On(SharedAppMessages.SHOW_MESSAGE, async (string message, Dictionary<string, string?>? data) =>
        {
            logger.LogInformation("SignalR Message {Message} received from server to show.", message);
            if (await notification.IsNotificationAvailable())
            {
                // Show local notification
                // Note that this code has nothing to do with push notification.
                // The browser hands a click on a notification the page showed back to the page, not to the service worker's
                // notificationclick, so its pageUrl is opened here, through the same NAVIGATE_TO.
                var pageUrl = data?.GetValueOrDefault("pageUrl");
                await notification.ShowTracked("Boilerplate SignalR", new()
                {
                    Icon = "/images/icons/bit-icon-512.png",
                    Body = message,
                    Data = data
                }, onClick: string.IsNullOrWhiteSpace(pageUrl) ? null : () => PubSubService.Publish(ClientAppMessages.NAVIGATE_TO, pageUrl));
            }
            else
            {
                SnackBarService.Show("Boilerplate", message);

                return data is null;  // Snack bar service does not support payload data. It would be a good idea to return false to the server so server knows that the message was not shown properly.
            }

            return true;
        }));
        """, [2, 5, 12, 17, 21, 23, 26]);

    //#if (module == "Admin")
    public const string DashboardControllerFile = "src/Server/Boilerplate.Server.Api/Features/Products/ProductController.cs";
    public const string DashboardWidgetFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Dashboard/DashboardWidgetBase.cs";

    //#if (multitenant == true)
    public static readonly GuideExcerpt DashboardPublish = new(DashboardControllerFile, """
        // Only this tenant: "AuthenticatedClients" spans every tenant.
        await appHubContext.Clients.Group(AppHub.TenantGroupName(TenantProvider.GetCurrentTenantId())).Publish(SharedAppMessages.DASHBOARD_DATA_CHANGED, null, cancellationToken);
        """, [2]);
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly GuideExcerpt DashboardPublish = new(DashboardControllerFile, """
        await appHubContext.Clients.Group("AuthenticatedClients").Publish(SharedAppMessages.DASHBOARD_DATA_CHANGED, null, cancellationToken);
        """, [1]);
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideExcerpt DashboardSubscribe = new(DashboardWidgetFile, """
        // Instead of reloading the whole app, refresh only this widget's data when the dashboard changes.
        unsubscribe = PubSubService.Subscribe(SharedAppMessages.DASHBOARD_DATA_CHANGED, async _ => await InvokeAsync(GetData));
        """, [2]);
    //#endif
    //#endif

    public static readonly GuideExcerpt PropagateAuthState = new(CoordinatorFile, """
        public async Task PropagateAuthState(bool firstRun, Task<AuthenticationState> task)
        {
            // ...
                if (user.IsTheSame(propagatingUser ?? lastPropagatedUser))
                    return;

                propagatingUser = user;
                lastPropagatedUser = null;

                await Abort(); // Cancels ongoing user id propagation, because the new authentication state is available.

                TelemetryContext.UserId = userId;
                TelemetryContext.UserSessionId = isAuthenticated ? user.GetSessionId() : null;

                _ = ApplyAuthenticatedUserContext(user);

                List<Task> propagations = [];

                // ...

                if (isAuthenticated)
                {
                    propagations.Add(UpdateUserSession());
                }

                await Task.WhenAll(propagations);

                // ...

                lastPropagatedUser = user;
            // ...
        }
        """, [4, 10, 12, 15, 23, 30]);

    //#if (signalR == true)
    public static readonly GuideExcerpt PropagateSignalR = new(CoordinatorFile, """
        _ = WrapHandled(EnsureSignalRStarted)();
        """, [1]);
    //#endif

    //#if (notification == true)
    public const string ClientPushContractFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/Contracts/IPushNotificationService.cs";
    public const string ClientPushBaseFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/PushNotificationServiceBase.cs";
    public const string ServerPushFile = "src/Server/Boilerplate.Server.Api/Features/PushNotification/PushNotificationService.cs";
    public const string PushJobRunnerFile = "src/Server/Boilerplate.Server.Api/Features/PushNotification/PushNotificationJobRunner.cs";
    public const string PushControllerFile = "src/Server/Boilerplate.Server.Api/Features/PushNotification/PushNotificationController.cs";
    public const string RoleManagementControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/RoleManagementController.cs";
    public const string AndroidActivityFile = "src/Client/Boilerplate.Client.Maui/Platforms/Android/MainActivity.cs";
    public const string AndroidFirebaseFile = "src/Client/Boilerplate.Client.Maui/Platforms/Android/Services/PushNotificationFirebaseMessagingService.cs";
    public const string IosDelegateFile = "src/Client/Boilerplate.Client.Maui/Platforms/Apple/Services/AppUNUserNotificationCenterDelegate.cs";
    public const string IosAppDelegateFile = "src/Client/Boilerplate.Client.Maui/Platforms/Apple/AppDelegate.cs";
    public const string RoutesFile = "src/Client/Boilerplate.Client.Core/Components/Routes.razor.cs";
    public const string AppSettingsFile = "src/Server/Boilerplate.Server.Api/appsettings.json";

    public static readonly GuideExcerpt ClientSubscribe = new(ClientPushBaseFile, """
        public async Task Subscribe(CancellationToken cancellationToken)
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                if (await notificationPreferenceService.IsEnabled() is false)
                    return;

                await SubscribeCore(cancellationToken);
            }
            finally
            {
                gate.Release();
            }
        }

        protected virtual async Task SubscribeCore(CancellationToken cancellationToken)
        {
            if (await IsAvailable(cancellationToken) is false)
            {
                Logger.LogWarning("Notifications are not supported/allowed on this platform/device.");
                return;
            }

            var subscription = await GetSubscription(cancellationToken);

            if (subscription is null)
                return;

            subscription.UserSessionIds = await authManager.GetDeviceSessionIds();

            await pushNotificationController.Subscribe(subscription, cancellationToken);
        }
        """, [6, 19, 25, 30, 32]);

    public static readonly GuideExcerpt RequestPush = new(RoleManagementControllerFile, """
        await pushNotificationService.RequestPush(new()
        {
            Message = dto.Message,
            PageUrl = dto.PageUrl,
            UserRelatedPush = true,
            // ...
        }, customSubscriptionFilter: s => s.UserSession!.User!.Roles.Any(r => r.RoleId == dto.RoleId), cancellationToken: cancellationToken);
        """, [4, 5, 7]);

    public static readonly GuideExcerpt PropagatePush = new(CoordinatorFile, """
        var pushSubscription = SubscribeToPushNotifications();
        propagations.Add(pushSubscription);
        // ...
        if (await pushSubscription is false)
            return;
        """, [1, 4]);

    public static readonly GuideExcerpt RequestPushQuery = new(ServerPushFile, """
        var query = dbContext.PushNotificationSubscriptions
            .Where(sub => sub.ExpirationTime > now)
            .Where(sub => sub.UserSessionId == null || sub.UserSession!.NotificationStatus == UserSessionNotificationStatus.Allowed)
            .WhereIf(customSubscriptionFilter is not null, customSubscriptionFilter!)
            .WhereIf(request.UserRelatedPush is true, sub => (now - sub.RenewedOn) < serverApiSettings.Identity.RefreshTokenExpiration.TotalSeconds);

        var idsQuery = query.GroupBy(sub => sub.DeviceId).Select(device => device.Max(sub => sub.Id));

        if (customSubscriptionFilter is null)
        {
            idsQuery = idsQuery.OrderBy(_ => EF.Functions.Random()).Take(100);
        }

        // ...
        backgroundJobClient.Enqueue<PushNotificationJobRunner>(runner => runner.RequestPush(pushNotificationSubscriptionIds, request));
        """, [3, 5, 7, 11, 15]);

    public static readonly GuideExcerpt NotificationClick = new(ServiceWorkerFile, """
        self.addEventListener('notificationclick', function (event) {
            event.notification.close();
            const pageUrl = event.notification.data?.pageUrl;
            if (pageUrl != null && isAppRelativeUrl(pageUrl)) {
                event.waitUntil(
                    clients
                        .matchAll({
                            type: 'window',
                            includeUncontrolled: true,
                        })
                        .then((clientList) => {
                            for (const client of clientList) {
                                if (!client.focus || !client.postMessage) continue;
                                client.postMessage({ key: 'PUBLISH_MESSAGE', message: 'NAVIGATE_TO', payload: pageUrl });
                                return client.focus();
                            }
                            return clients.openWindow(pageUrl);
                        })
                );
            }
        });
        """, [4, 7, 14, 15, 17]);

    public static readonly GuideExcerpt AndroidTap = new(AndroidActivityFile, """
        protected override void OnCreate(Bundle? savedInstanceState)
        {
            // ...
            // What started the closed app. Android hands over the same intent again when it recreates the activity and when
            // the app is reopened from Recents, where following it once more would leave the page the user was on.
            if (savedInstanceState is null && Intent?.Flags.HasFlag(ActivityFlags.LaunchedFromHistory) is false)
            {
                // ...
                HandlePushNotificationTap(Intent);
            }
            // ...
        }

        protected override void OnNewIntent(Intent? intent)
        {
            // ...
            HandlePushNotificationTap(intent); // Handling push notification taps when the app is running.
        }
        """, [9, 17]);

    public static readonly GuideExcerpt OpenUniversalLink = new(RoutesFile, """
        public static async Task OpenUniversalLink(string url, bool forceLoad = false, bool replace = false)
        {
            if (Uri.IsAppRelativeUrl(url, requireLeadingSlash: false) is false)
            {
                url = PageUrls.Home;
            }

            await ServiceProviderReady.Task;

            var navigationManager = currentServiceProvider!.GetRequiredService<NavigationManager>();
            // ...
            navigationManager.NavigateTo(url, forceLoad, replace);
            // ...
        }
        """, [3, 5, 8, 12]);

    public static readonly GuideExcerpt UserSecrets = new("Development, in the server project", """
        dotnet user-secrets set "<Section>:<Key>" "<value>"
        dotnet user-secrets set "AdsPushAPNS:P8PrivateKeyId" "<key id>"
        """, [2]);

    public static readonly GuideExcerpt PipelineFlags = new("bit pipeline, with the files given up front", """
        bit pipeline --google-services-json <file> --firebase-service-account <file>
        bit pipeline --apns-key <file> --apple-team-id <team id>
        bit keys vapid
        """, []);

    public static readonly MessagingPushStep[] PushSteps =
    [
        new(BitIconName.Send, "RequestPush", "The server picks the devices: a filter of yours, live subscriptions only, one per device."),
        new(BitIconName.RecurringTask, "A background job", "Hangfire's PushNotificationJobRunner sends them, ten at a time."),
        new(BitIconName.Cloud, "The platform's service", "Web Push (VAPID), Firebase for Android, APNs for iOS and the Mac app."),
        new(BitIconName.Ringer, "The device shows it", "Even when the app isn't running."),
        new(BitIconName.TouchPointer, "A tap opens the page", "The PageUrl, through NAVIGATE_TO on the web and OpenUniversalLink in the native app.")
    ];
    //#endif

    public static readonly MessagingChannel[] Channels =
    [
        new(BitIconName.WebComponents, "A component or service", "PubSubService.Publish", "UI state one part of the app tells the others, MAUI's native code included"),
        //#if (signalR == true)
        new(BitIconName.Server, "The server", "SignalR's PUBLISH_MESSAGE", "data changed, a session revoked, a profile updated on another device"),
        //#endif
        new(BitIconName.Code, "JavaScript", "App.publishMessage (AppJsBridge)", "a third-party script or a browser event C# should handle"),
        new(BitIconName.Website, "A same-origin window", "window.postMessage", "an iframe, a popup or the window that opened this one"),
        //#if (notification == true)
        new(BitIconName.Settings, "The service worker", "client.postMessage", "a push notification's click, which navigates an open window"),
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        new(BitIconName.Settings, "The service worker", "client.postMessage", "background work in the service worker that the app should know about"),
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
    ];

    public static readonly BoardSource[] Sources =
    [
        new(ClientAppMessagesFile),
        //#if (signalR == true)
        new(SharedAppMessagesFile),
        //#endif
        new(PubSubServiceFile),
        new(SnackBarServiceFile),
        new(AppSnackBarFile),
        new(MauiProgramFile),
        //#if (signalR == true)
        new(HubFile),
        new(ClientProxyExtensionsFile),
        new(UserControllerFile),
        new(MainLayoutFile),
        new(DiagnosticControllerFile),
        new(ChatbotToolsFile),
        new(UserSessionFile),
        //#if (module == "Admin")
        new(DashboardControllerFile),
        new(DashboardWidgetFile),
        //#endif
        //#endif
        new(AppJsBridgeFile),
        new(AppTsFile),
        new(EventsTsFile),
        new(ServiceWorkerFile),
        new(CoordinatorFile),
        //#if (signalR == true || notification == true)
        new(AppMenuFile),
        new(NotificationPreferenceFile),
        //#endif
        //#if (notification == true)
        new(ClientPushContractFile),
        new(ClientPushBaseFile),
        new(ServerPushFile),
        new(PushControllerFile),
        new(PushJobRunnerFile),
        new(RoleManagementControllerFile),
        new(AndroidActivityFile),
        new(AndroidFirebaseFile),
        new(IosAppDelegateFile),
        new(IosDelegateFile),
        new(RoutesFile),
        new(AppSettingsFile),
        //#endif
        new(NotificationExtensionsFile),
        new("Bit.Butil's Notification", "https://bitplatform.dev/butil/notification", "2026-12-05"),
        //#if (notification == true)
        new("Web push for web apps on iOS and iPadOS (WebKit)", "https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/", "2026-12-05"),
        new("Sending notification requests to APNs (Apple)", "https://developer.apple.com/documentation/usernotifications/sending-notification-requests-to-apns", "2026-12-05"),
        new("Add the Firebase Admin SDK to your server (Firebase)", "https://firebase.google.com/docs/admin/setup", "2026-12-05"),
        //#endif
        new("SignalR client results (Microsoft)", "https://learn.microsoft.com/aspnet/core/signalr/hubs#request-client-results", "2026-12-05")
    ];
}
