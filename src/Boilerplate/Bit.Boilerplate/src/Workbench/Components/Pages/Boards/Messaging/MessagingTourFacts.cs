//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Messaging;

/// <summary>
/// How the parts of the app tell each other what happened, and the notifications they show, stop by stop,
/// read from the code each stop points at, in the template's conditions of what each part describes.
/// </summary>
public static class MessagingTourFacts
{
    public static readonly GuideStop Messages = new("messages", "Message names", BitIconName.Message, "One set of message names",
        "Every part of the app talks to the others through named messages, and every channel ends in the same place.",
        [
            new GuideText("Every part of the app tells the rest what happened the same way: it publishes a message by name to `PubSubService`, and whoever subscribed to that name gets it. A subscriber doesn't care where a message came from, and the publisher doesn't know who listens."),
            new GuideVisual(MessagingVisuals.Channels),
            new GuideText("A message is a `const string` whose value is its own name, declared once and used on both sides. Together these names are the app's messages, AppMessages for short; no type of that name exists."),
            //#if (signalR == true)
            new GuideText("`ClientAppMessages`, in Client.Core, holds the client's own messages, and inherits `SharedAppMessages`, the ones the server sends, so client code reaches both through it:"),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("`ClientAppMessages`, in Client.Core, holds every message. This project was created without SignalR (`--signalR false`), so it has no `SharedAppMessages` and the client declares the few messages the server would have shared, like `PROFILE_UPDATED` and `NAVIGATE_TO`, itself:"),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new GuideCode(MessagingFacts.ClientAppMessages),
            //#if (signalR == true)
            new GuideText("`SharedAppMessages`, in `src/Shared`, is what the server and the client both know, in three groups:"),
            new GuideCode(MessagingFacts.SharedAppMessages),
            new GuideList(
                "Server commands to client: the client does something on the user's device, and often answers whether it worked (the SendAsync or InvokeAsync stop).",
                "Server announcements to client: news a subscriber reacts to, like a revoked session or a profile changed on another device.",
                "Client commands to server: methods of the hub the client calls, like `ChangeAuthenticationState`.",
                //#if (module == "Admin")
                "`DASHBOARD_DATA_CHANGED`, with the Admin module, tells the dashboard's widgets to refresh.",
                //#endif
                "`PUBLISH_MESSAGE` is the envelope: the server sends any message inside it, and the client publishes what's inside."),
            new GuideCallout(false, "A new message", "Only the client publishes it: a `const` in `ClientAppMessages`. The server sends it: a `const` in `SharedAppMessages`, and the client gets it through `ClientAppMessages` too."),
            //#endif
        ],
        new("theme", "A new page has to redraw when the user switches between light and dark anywhere in the app. What do you reach for?",
        [
            new("message", "Subscribe to THEME_CHANGED through PubSubService", true, "ThemeService publishes it whenever the theme changes, from whatever part of the app changed it.", IsCode: true),
            new("event", "A C# event on ThemeService that the page attaches to", false, "Then the page needs a reference to the service and must detach by hand; a message keeps the two apart and its handler can't keep a page alive."),
            new("js", "A JavaScript listener on the html element's theme attribute", false, "That bypasses the app's own message for it; C# code subscribes in PubSubService, where JavaScript publishes too.")
        ]));

    public static readonly GuideStop PubSub = new("pubsub", "PubSubService", BitIconName.Sync, "PubSubService: publish and subscribe",
        "Publish a message with a payload; every handler subscribed to its name runs.",
        [
            new GuideText("`PubSubService` passes a message from whoever publishes it to every handler subscribed to its name. A snack bar shows a message any service asks for, and a component refreshes on news from anywhere, without either holding a reference to the other."),
            new GuideText("There is one per user session: one per browser tab or Blazor Server circuit on the web, one for the whole app in MAUI, Windows and Linux. A message never reaches another tab by itself."),
            new GuideCode(MessagingFacts.Publish),
            new GuideCode(MessagingFacts.Subscribe),
            new GuideList(
                "Subscribe once the component is ready: in `OnInitAsync`, or in `OnAfterFirstRenderAsync` when the handler needs a rendered element, as `AppSnackBar` needs its `BitSnackBar`. A component deriving from `AppComponentBase` has `PubSubService` injected already.",
                "Unsubscribe in `DisposeAsync(bool)`, by calling the `Action` that `Subscribe` returned.",
                "A handler runs on the publisher's thread, which may not be the renderer's (a call from JavaScript, a background task): a handler that changes the component's state calls the component's own `InvokeAsync(StateHasChanged)`, or does its work inside it.",
                "`Publish` doesn't wait for the handlers: it starts each one and returns. Nothing orders them, so don't count on one running before another.",
                "An exception a handler throws goes to the app's exception handler, like one from a button's click."),
            new GuideCallout(false, "Held weakly", "`PubSubService` keeps only a weak reference to each handler's target, so a component that's collected stops getting messages even if it never unsubscribed. Unsubscribe anyway: that removes it at once, and the weak reference is a safety net, not the contract. And keep the `Action` that `Subscribe` returns: a handler that uses a local variable lives in an object only that `Action` holds, and without it the handler is collected and stops running."),
            new GuideText("`persistent: true` keeps a message no handler received, and hands it to the first handler that subscribes to its name later. `SnackBarService` publishes this way, so a snack asked for while the app is still starting shows once `AppSnackBar` has rendered."),
            new GuideCode(MessagingFacts.PersistentStore),
            new GuideList(
                "Only a message nobody received is kept: one that reached a handler isn't stored.",
                "It goes to one later subscriber, the first, and then it's gone.",
                "`FORCE_UPDATE` is published the same way, for the same reason."),
            new GuideText("`keepLatest: true` is for a state rather than an event: the message's latest payload stays, and every handler that subscribes later gets it, even after another one received it. `AppPageData` publishes `PAGE_DATA_CHANGED` this way, since the header, the top bar and a native app's window each start listening at their own time, and each shows the page's title."),
            new GuideText("The payload is an `object?` the subscriber casts back. What it holds depends on where the message came from:"),
            new GuideTable(["Published from", "The payload is"],
            [
                ["C#, in the app", "the object itself: a tuple like `(string, string, BitColor)`, an `AppThemeType`, a DTO"],
                //#if (signalR == true)
                ["the server, through SignalR", "a `JsonElement`, which the subscriber deserializes (the SignalR stop)"],
                //#endif
                ["JavaScript, a window or the service worker", "a `string`, or null"]
            ]),
            new GuideText("It isn't only for Blazor: the MAUI app's native code subscribes too, and names its window after the page:"),
            new GuideCode(MessagingFacts.MauiSubscriber)
        ],
        new("persistent", "A service publishes ORDER_PLACED with persistent: true before any component is listening. Two components subscribe a moment later. What do they get?",
        [
            new("first", "Only the first one to subscribe gets it", true, "A kept message is handed to the first subscriber and then removed."),
            new("both", "Both get it", false, "It's kept once and removed the moment it's delivered."),
            new("none", "Neither: persistent is for after the app restarts", false, "It lives in memory, for subscribers that come later in the same session.")
        ]));

    //#if (signalR == true)
    public static readonly GuideStop SignalR = new("signalr", "SignalR", BitIconName.Server, "SignalR: the server publishes",
        "The server sends a message to the app's open tabs and apps, and their subscribers get it as if it came from the client.",
        [
            new GuideText("The server reaches the app's open tabs and apps through SignalR's hub, `AppHub`. `Publish`, an extension on any of its client proxies, sends `PUBLISH_MESSAGE` with your message's name and payload:"),
            new GuideCode(MessagingFacts.PublishExtension),
            new GuideText("On the client, `AppClientCoordinator` turns every `PUBLISH_MESSAGE` into `PubSubService.Publish`, so a component subscribes to a server's message exactly as to a client's, with no SignalR code of its own and no registration per message:"),
            new GuideCode(MessagingFacts.PublishBridge),
            new GuideText("When a user changes their profile, the server tells the tabs of their other sessions:"),
            new GuideCode(MessagingFacts.ProfilePublish),
            new GuideText("The payload crosses as JSON, so it arrives as a `JsonElement`, which the subscriber reads with the app's injected `JsonSerializerOptions` and its `GetTypeInfo<T>()`, the type's generated JSON code. `PROFILE_UPDATED` is also published by the app's own pages, with a `UserDto`, so its subscriber checks which it got:"),
            new GuideCode(MessagingFacts.ProfileSubscriber),
            //#if (module == "Admin")
            new GuideText("The dashboard's widgets refresh, each on its own, when a product or a category changes:"),
            new GuideCode(MessagingFacts.DashboardPublish),
            new GuideCode(MessagingFacts.DashboardSubscribe),
            //#endif
            new GuideText("Who gets it depends on the target:"),
            new GuideTable(["Target", "Reaches"],
            [
                ["`Clients.All`", "every connection, signed in or not"],
                ["`Clients.Group(\"AuthenticatedClients\")`", "every signed-in tab and app"],
                //#if (multitenant == true)
                ["`Clients.Group(AppHub.TenantGroupName(tenantId))`", "every signed-in tab and app of one tenant: use it for a tenant's data, since `AuthenticatedClients` spans every tenant"],
                //#endif
                ["`Clients.Group(AppHub.SessionGroupName(sessionId))`", "every tab and app of one session, as when it is revoked"],
                ["`Clients.User(userId)`", "the connections that belonged to the user when they connected"],
                ["`Clients.Client(connectionId)`", "one connection: one tab or one app"],
                ["`Clients.Clients(connectionIds)`", "several connections, like the `SignalRConnectionId` of each of a user's sessions"]
            ]),
            new GuideText("To reach a user wherever they're signed in, the project reads the connection of each of their sessions, one per device they signed in on, and uses `Clients.Clients`, as the profile update does, never `Clients.User`. SignalR matches a connection to a user once, when it connects: a tab that signs in afterwards isn't reached, and one that signs out still is. The hub follows sign-in and sign-out itself, through `ChangeAuthenticationState`, when it moves a connection in and out of `AuthenticatedClients` and writes it on the user's session."),
            new GuideCallout(true, "One session, one connection", "`UserSession.SignalRConnectionId` holds the tab or app that connected most recently on that session. Two tabs of one browser share a session and overwrite it in turn, so a message to it reaches only one of them. `AppHub.SessionGroupName` reaches them all."),
            new GuideText("In-app messages (`SHOW_MESSAGE`) go only to sessions whose notifications are on, with the switch in the app menu.")
        ],
        new("paid", "When an invoice is paid, the app should refresh the invoices on every device its owner is signed in on. How does the server reach them?",
        [
            new("sessions", "Publish to Clients.Clients with the SignalRConnectionId of each of the owner's sessions", true, "That's how the profile update reaches a user's other devices; each one's subscriber refreshes.", IsCode: true),
            new("user", "Publish to Clients.User(ownerId)", false, "SignalR matches a user when a connection opens: a tab that signed in later is missed, and one that signed out still gets it.", IsCode: true),
            new("latest", "Publish to Clients.Client of the owner's latest session", false, "One session's column holds one tab, and the owner's other devices have sessions of their own.")
        ]));

    public static readonly GuideStop Invoke = new("invoke", "Send or Invoke", BitIconName.Switch, "SendAsync or InvokeAsync",
        "Send when nobody needs to know it arrived; invoke one connection when the server needs its answer.",
        [
            new GuideText("`SendAsync`, and `Publish` on top of it, is fire and forget: the server never learns whether a client got the message. It works on any target, one connection or thousands, and needs nothing on the client beyond the `PUBLISH_MESSAGE` bridge."),
            new GuideText("`InvokeAsync<T>` waits for the client's answer. SignalR allows it on one connection only (`Clients.Client(connectionId)`), and the client must have registered a handler for that very message that returns a value, even a plain `true`; without one, the call fails."),
            new GuideTable(["Use", "When"],
            [
                ["`SendAsync` or `Publish`", "many clients (`All`, a group, a list of connections); delivery needn't be confirmed"],
                ["`InvokeAsync<T>`", "one connection; the server must know the message arrived, or needs a value back"]
            ]),
            new GuideText("The Diagnostic page's report asks the user's tab to show a message, and learns whether it could:"),
            new GuideCode(MessagingFacts.InvokeOnServer),
            new GuideText("The client's handlers are registered in `AppClientCoordinator`, in `SubscribeToSignalRSharedAppMessages`. `SHOW_MESSAGE` shows a native notification when the device allows one, or a snack bar, and tells the server which. A click on the notification opens the message's `pageUrl`:"),
            new GuideCode(MessagingFacts.ShowMessageHandler),
            new GuideTable(["Message", "The client", "Answers"],
            [
                ["`SHOW_MESSAGE`", "shows it as a notification that opens its `pageUrl` when clicked, or as a snack bar", "`true`; `false` when it had data a snack bar can't carry"],
                ["`NAVIGATE_TO`", "goes to an app-relative url", "`false` for any other url"],
                ["`CHANGE_CULTURE`", "switches the language, given its LCID", "`true`"],
                ["`CHANGE_THEME`", "switches between light and dark", "whether it changed"],
                ["`CLEAR_APP_FILES`", "publishes it for the dev tools to clear the app's files", "`true`"],
                ["`UPLOAD_LAST_ERROR`", "reads its own log", "the last error, or null"],
                ["`SHOW_SIGN_IN_MODAL`", "shows the sign-in dialog", "the access token once it closes"]
            ]),
            new GuideText("Their main caller is the AI chat panel: its tools (`AppChatbot.Tools.cs`) act on the user's own device and tell the model whether it worked.")
        ],
        new("modal", "The server must know whether the user finished signing in on their device. Which call does it make?",
        [
            new("invoke", "InvokeAsync<string> on Clients.Client(connectionId), with a handler on the client that returns the token", true, "That's SHOW_SIGN_IN_MODAL: one connection, and an answer the server waits for.", IsCode: true),
            new("publish", "Publish to the user's connections and wait for a message back", false, "Publish is one way: nothing comes back to the call."),
            new("user", "InvokeAsync<string> on Clients.User(userId)", false, "SignalR accepts InvokeAsync on a single connection only.", IsCode: true)
        ]));
    //#endif

    public static readonly GuideStop JavaScript = new("javascript", "JavaScript", BitIconName.Code, "From JavaScript, windows and the service worker",
        "JavaScript publishes into the same PubSubService, through AppJsBridge.",
        [
            new GuideText("`AppJsBridge`, which `Routes` renders, hands JavaScript a reference to itself when it first renders. `App.publishMessage` calls its `PublishMessage`, which publishes into `PubSubService`; use it for a third-party script, or a browser event C# should handle:"),
            new GuideCode(MessagingFacts.JsBridge),
            new GuideCode(MessagingFacts.JsCalls),
            new GuideList(
                "The payload is a `string?`. Serialize anything else yourself: when it can't become a string, the call fails and its promise rejects, with nothing on the screen.",
                "`App.showDevTools()` opens BevTools, the in-app dev tools, by publishing `SHOW_DEV_TOOLS`. Give it a panel, and a filter for it, like `'logs level:error'`, to open there.",
                "Until `AppJsBridge` has rendered, `App.publishMessage` does nothing: there is no reference to call yet."),
            new GuideText("`events.ts` bridges three more sources into the same call:"),
            new GuideCode(MessagingFacts.Events),
            new GuideList(
                "A `window` message whose `key` is `PUBLISH_MESSAGE`, from a same-origin iframe, popup or the window that opened this one;",
                "the same message from the service worker, which has no origin and is trusted because it was registered on the app's own;",
                "a change to `localStorage` in another tab, as `LOCAL_STORAGE_CHANGED` with its key, so the other tabs follow a sign-in or a sign-out."),
            new GuideCode(MessagingFacts.WindowMessage),
            new GuideCallout(true, "Same origin only", "A window message from another origin is dropped. Don't remove that check to make a cross-origin integration work: it's what stops any page that holds a handle to this window from driving `PubSubService`. Put a same-origin proxy page in between instead."),
            //#if (notification == true)
            new GuideText("The service worker publishes this way when a push notification is clicked (the testing stop shows it).")
            //#endif
        ],
        new("cart", "A same-origin iframe sends postMessage({ key: 'PUBLISH_MESSAGE', message: 'CART_CHANGED', payload: { count: 3 } }, location.origin). The subscriber never runs. Why?",
        [
            new("string", "The payload must be a string: JSON.stringify it", true, "PublishMessage takes string?; an object can't be read into it, and the call fails silently."),
            new("origin", "The iframe counts as cross-origin", false, "A same-origin frame passes the check; only other origins are dropped."),
            new("star", "postMessage needs '*' as its target origin", false, "The target origin only limits where it's delivered; the app's own origin is right.")
        ]));

    public static readonly GuideStop Coordinator = new("coordinator", "AppClientCoordinator", BitIconName.Org, "AppClientCoordinator ties it together",
        "One component at the app's root starts the channels and moves them to each new user.",
        [
            new GuideText("`AppClientCoordinator`, in `Routes.razor`, is rendered once for the whole app. As the app starts, past prerendering, it:"),
            new GuideList(
                "subscribes to `NAVIGATE_TO`, so any channel can move the app to a page;",
                //#if (signalR == true)
                "subscribes to `EXCEPTION_THROWN`, and registers the SignalR handlers of the SendAsync or InvokeAsync stop;",
                //#endif
                "applies the user's telemetry consent, culture and time zone;",
                "calls `PropagateAuthState`, then calls it again on every sign-in, sign-out or switch of account."),
            new GuideCode(MessagingFacts.NavigateTo),
            new GuideText("The url must be app-relative. `replace=true` and `forceLoad=true` in its query are taken off it and passed to `NavigateTo`."),
            new GuideText("`PropagateAuthState` moves every service that cares who the user is to the new user:"),
            new GuideCode(MessagingFacts.PropagateAuthState),
            new GuideList(
                "It returns at once when this user is the one already propagated, and cancels a propagation still running for an older state (`Abort`).",
                "Telemetry: the user and session ids go on `TelemetryContext`, and to Belemetry, the app's telemetry library.",
                //#if (signalR == true || notification == true)
                "Signed in: `UpdateUserSession` reports the app's version, the device, the culture, the platform and the device's notifications choice to the server."),
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                "Signed in: `UpdateUserSession` reports the app's version, the device, the culture and the platform to the server."),
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
            //#if (signalR == true)
            new GuideText("SignalR: it starts the connection, or hands the hub the new access token (`ChangeAuthenticationState`), without waiting:"),
            new GuideCode(MessagingFacts.PropagateSignalR),
            //#endif
            //#if (notification == true)
            new GuideText("Push: it subscribes this device again, for the new user's session. When the server refuses that for too many requests, the user isn't marked as propagated, so the next change of state tries again:"),
            new GuideCode(MessagingFacts.PropagatePush),
            //#endif
        ],
        new("sdk", "You add a support-chat SDK that must know who the user is, and forget them on sign-out. Where do you set and clear its user?",
        [
            new("propagate", "In PropagateAuthState, beside telemetry", true, "It runs when the app starts and on every change of user, once per user.", IsCode: true),
            new("signin", "On the sign-in page, after a successful sign-in", false, "That misses sign-out, a revoked session, a switch of account, and the app starting already signed in."),
            new("page", "In each page's OnInitAsync", false, "It runs on every page, and still misses a sign-out on the page the user is on.")
        ]));

    public static readonly GuideStop Butil = new("butil", "Notification API", BitIconName.Ringer, "A notification from the running app",
        "Bit.Butil's Notification shows a system notification from the page itself; it's not a push.",
        [
            new GuideText("`Bit.Butil`'s `Notification` service shows a system notification through the browser's Notification API: outside the browser window, even while the tab isn't active, but only while the app is running and after the user allowed it."),
            //#if (signalR == true)
            new GuideText("`SHOW_MESSAGE` from the server uses `ShowTracked`, whose `onClick` opens the message's `pageUrl`, and falls back to a snack bar when it can't."),
            //#endif
            new GuideTable(["Method", "Does"],
            [
                ["`IsSupported()`", "whether the browser or web view has the Notification API"],
                ["`GetPermission()`", "the current permission: `Granted`, `Denied` or `Default`"],
                ["`RequestPermission()`", "asks the user, and returns the answer"],
                ["`Show(title, options)`", "shows a notification: `Body`, `Icon`, `Data` and more in `NotificationOptions`"],
                ["`ShowTracked(title, options, onClick, ...)`", "shows one and calls you back when it's clicked, shown, closed or fails"]
            ]),
            new GuideText("`IsNotificationAvailable`, the project's own extension, says whether one can be shown now: supported and allowed."),
            new GuideCode(MessagingFacts.NotificationAvailable),
            new GuideCode(MessagingFacts.NotificationUse),
            //#if (notification == true || signalR == true)
            new GuideCallout(true, "A click does nothing by itself", "`Show` puts `Data` on the notification, but nothing acts on a click on a notification the page showed with it. To act on one, use `ShowTracked` with an `onClick`. Only where the browser refuses a page notification, as Chrome on Android does, does Butil show it through the service worker, whose click handler opens `Data`'s `pageUrl`."),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideCallout(true, "A click does nothing by itself", "`Show` puts `Data` on the notification, but nothing in the project acts on a click on it. To act on one, use `ShowTracked` with an `onClick`."),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            //#if (signalR == true || notification == true)
            new GuideText("The app menu's notifications switch asks for the permission; notifications are off on a device until the user turns them on.")
            //#endif
        ],
        new("click", "A component calls notification.Show with Data holding pageUrl = \"/dashboard\", on a desktop browser. The user clicks the notification. What happens?",
        [
            new("nothing", "The notification closes and the app stays where it is", true, "Data just rides along; act on a click with ShowTracked's onClick."),
            new("navigates", "The app goes to /dashboard", false, "Only a notification the service worker showed reaches its click handler; this one the page showed itself."),
            new("tab", "The browser opens /dashboard in a new tab", false, "The browser never reads Data; it's the app's to handle.")
        ]));

    //#if (notification == true)
    public static readonly GuideStop Push = new("push", "Push", BitIconName.Send, "Push notifications reach a closed app",
        "The server asks the platform's push service to show a notification, and a tap opens the page it names.",
        [
            new GuideText("A push notification reaches the device even when the app isn't running: the server hands it to the platform's push service, which wakes the device."),
            new GuideTable(["Platform", "Through"],
            [
                ["Web (a browser, or the app installed as a PWA)", "Web Push, signed with the VAPID keys"],
                ["Android", "Firebase Cloud Messaging"],
                ["iOS", "Apple Push Notification service (APNs)"],
                ["macOS (the Mac Catalyst app)", "APNs, with the same settings as iOS"],
                ["Windows", "nothing yet: both Windows apps' `WindowsPushNotificationService` throws `NotImplementedException`, and `IsAvailable` is false, so the device never subscribes"],
                ["Linux", "nothing yet: `LinuxPushNotificationService` throws `NotImplementedException` the same way, so the device never subscribes"]
            ]),
            new GuideVisual(MessagingVisuals.PushFlow),
            new GuideText("Notifications are off on a device until the user turns them on with the switch in the app menu. The choice is kept on the device and covers push and the server's in-app messages alike; turning it on asks for the platform's permission, subscribes, and the server answers with a welcome notification that proves the setup works."),
            new GuideCode(MessagingFacts.NotificationSwitch),
            new GuideText("`IPushNotificationService` has an implementation per platform: `WebPushNotificationService`, `AndroidPushNotificationService`, `iOSPushNotificationService`, `MacCatalystPushNotificationService`, `WindowsPushNotificationService` and `LinuxPushNotificationService`. Their base subscribes on every change of user, and only while the device has opted in:"),
            new GuideCode(MessagingFacts.ClientSubscribe),
            new GuideList(
                "The push endpoints take anonymous calls, and are rate limited.",
                "A browser's subscription must name an `https` address of a known push service, Google's, Mozilla's, Microsoft's or Apple's: the server posts each web push to it, so it refuses any other.",
                "Each account signed in on the device has a row of its own, and the device has at most one more for nobody, so a push about an account reaches the device even while another account is active there.",
                "A subscription lasts a month from its last renewal, and each subscribe renews it."),
            new GuideText("To send, the server's `PushNotificationService.RequestPush` picks the devices and queues a background job that sends to them. The roles page's Send notification, which notifies every user of a role, does it this way:"),
            new GuideCode(MessagingFacts.RequestPush),
            new GuideCode(MessagingFacts.RequestPushQuery),
            new GuideList(
                "Without a filter it picks 100 devices at random: pass `customSubscriptionFilter` to choose the real recipients.",
                "Sessions whose notifications are off are left out, and each device gets it once, however many accounts it holds.",
                "`UserRelatedPush = true` marks a push about a user's own account, like a sign-in code. On a device with several accounts it names the account in its title and opens the app as that account.",
                "`UserRelatedPush` also skips a device that hasn't opened the app for longer than a refresh token lasts (`Identity:RefreshTokenExpiration`, 14 days by default): its session is gone anyway.",
                //#if (multitenant == true)
                "Without a filter, only the current tenant's devices are picked.",
                //#endif
                //#if (signalR == true)
                "`RequesterUserSessionId` lets the job report its progress to the sender's tab, with `BACKGROUND_JOB_PROGRESS`.",
                //#endif
                "It returns how many devices it queued, so a caller can tell the user what it reached.",
                "A push a platform refuses is reported in one error listing every failed subscription, and isn't retried. A recurring job deletes subscriptions past their expiry; a device that comes back subscribes again."),
            new GuideText("`PageUrl` is the page a tap opens: a new product, a sale, a feature to try, a profile to finish. It's what makes a push worth sending."),
            new GuideCallout(true, "App-relative only", "`PageUrl` must look like `/products/123`. The service worker ignores any other url, the native apps open the home page instead, and the roles page's Send notification refuses one: a notification that carries the app's name and icon and opens another site is a phishing tool.")
        ],
        new("random", "Your marketing push, RequestPush(new() { Title = \"Sale!\", PageUrl = \"/sale\" }), reached only some of your users. Why?",
        [
            new("hundred", "Without a filter it goes to 100 devices picked at random", true, "Pass a customSubscriptionFilter of your own, and every device that matches gets it."),
            new("anonymous", "Devices nobody is signed in on get none", false, "A device's row for nobody is picked too."),
            new("open", "Only devices with the app open get one", false, "Reaching a closed app is what push is for.")
        ]));

    public static readonly GuideStop PushSetup = new("push-setup", "Turning it on", BitIconName.Settings, "Turning push notifications on",
        "Each platform needs credentials of its own; bit pipeline stores them for Test and Production.",
        [
            new GuideText("None of the credentials live in the repository. For Test and Production, `bit pipeline` asks for them and stores them as the environment's secrets, which the CD writes into the server's settings (the CI/CD board, `/boards/ci-cd`). In development, set the same settings as user secrets of the server project, `src/Server/Boilerplate.Server.Api`, under the `AdsPushVapid`, `AdsPushFirebase` and `AdsPushAPNS` sections of its `appsettings.json`:"),
            new GuideCode(MessagingFacts.UserSecrets),
            new GuideCallout(true, "Keep the files", "Each `.p8` key and service account file can be downloaded only once. Keep them somewhere safe, outside the repository."),
            new GuideText("Web: nothing to make. `bit pipeline` creates the VAPID key pair (`PUBLIC_VAPIDKEY`, `PRIVATE_VAPIDKEY`) and asks for `VAPID_SUBJECT`; `bit keys vapid` prints a pair for anywhere else."),
            new GuideCallout(false, "iPhone and iPad", "Web push reaches only a web app added to the Home Screen, on iOS and iPadOS 16.4 or later, and the app may ask for permission only after a tap ([WebKit](https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/)). A page in a Safari tab gets none."),
            new GuideText("Android, through Firebase Cloud Messaging:"),
            new GuideList(
                "In the [Firebase console](https://console.firebase.google.com), create a project and add an Android app for each environment's `APP_ID`, its package name.",
                "Download the app's `google-services.json` (Project settings, Your apps). In development it goes to `src/Client/Boilerplate.Client.Maui/Platforms/Android/google-services.json`, which git ignores. The CD writes it there from the `GOOGLE_SERVICES_JSON_FILE_BASE64` secret, and without it warns that the app gets no push notifications.",
                "Generate a service account key for the server (Project settings, Service accounts, Generate new private key).",
                "Run `bit pipeline` and give it both files when it asks. It stores `GOOGLE_SERVICES_JSON_FILE_BASE64`, the file in base64, and the server's `SERVERAPI__ADSPUSHFIREBASE__PROJECTID`, `__PRIVATEKEYID`, `__PRIVATEKEY`, `__CLIENTEMAIL`, `__CLIENTID` and `__CLIENTX509CERTURL`, the private key with its line breaks written as `\\n`, since a secret with a line break stops the deployment."),
            new GuideText("iOS, and the Mac app through the same settings:"),
            new GuideList(
                "The bundle id needs Push Notifications on, which `bit keys apple` and `bit pipeline` turn on with the App Store signing, since the app's entitlements ask for it.",
                "At [Certificates, Identifiers & Profiles, Keys](https://developer.apple.com/account/resources/authkeys/list), add a key with Apple Push Notifications service (APNs) and download its `AuthKey_<key id>.p8`. Where Apple asks, let it serve both the sandbox and production, for the whole team.",
                "Run `bit pipeline` and give it the `.p8` when it asks. It reads the key id from the file's name, and the team id from the App Store signing when you gave it an App Store Connect API key in the same run; otherwise it asks. It stores `SERVERAPI__ADSPUSHAPNS__P8PRIVATEKEY`, the key's body on one line, `__P8PRIVATEKEYID` and `__TEAMID`.",
                "Nothing else: the CD sets `AdsPushAPNS:AppBundleIdentifier` to the environment's `APP_ID`, and `AdsPushAPNS:EnvironmentType` is `Production`, the APNs environment of TestFlight and App Store installs, everywhere but in `appsettings.Development.json`, which sets `Development`, the sandbox of apps signed for development. The `apns` health check reports Degraded when a deployed server is set to the sandbox."),
            new GuideText("`bit pipeline` takes the files up front too:"),
            new GuideCode(MessagingFacts.PipelineFlags),
            new GuideText("Making the keys and files stays manual, since Apple has no api for its keys and bit doesn't sign in to Firebase; bit takes it from there. See Apple's [Sending notification requests to APNs](https://developer.apple.com/documentation/usernotifications/sending-notification-requests-to-apns) and Firebase's [Add the Firebase Admin SDK to your server](https://firebase.google.com/docs/admin/setup).")
        ],
        new("testflight", "TestFlight users get no push, and the deployed server's apns health check is Degraded. What's wrong?",
        [
            new("sandbox", "AdsPushAPNS:EnvironmentType is Development, APNs' sandbox", true, "TestFlight and App Store installs get their tokens from Production; only appsettings.Development.json should say Development."),
            new("capability", "The bundle id has Push Notifications off", false, "Then the app would get no token at all, and the health check wouldn't point at the environment."),
            new("bundle", "The CD didn't set the bundle identifier", false, "The CD always sets AppBundleIdentifier to the environment's APP_ID.")
        ]));

    public static readonly GuideStop PushTesting = new("push-testing", "Testing a push", BitIconName.TestBeaker, "Testing a push: four scenarios",
        "Where a tap lands depends on the app's state when the push arrives and when it's tapped; test all four.",
        [
            new GuideText("Each state of the app reaches the page through its own entry point, so a push that works with the app closed can still fail with it open. Test each of these on every platform:"),
            new GuideTable(["", "Do", "Check"],
            [
                ["1", "Close the app completely, send a push, tap it", "the app opens on its page"],
                ["2", "Close the app, send a push, open the app yourself, then tap it", "the app goes to its page"],
                ["3", "Keep the app open, send a push, close the app, tap it", "the app opens on its page"],
                ["4", "Keep the app open, send a push, tap it at once", "the app goes to its page without restarting"]
            ]),
            new GuideTable(["Platform", "App closed", "App running"],
            [
                ["Web", "the service worker's `notificationclick` opens a window at the page", "it finds the open window with `clients.matchAll`, posts it `NAVIGATE_TO` and focuses it"],
                ["Android", "`MainActivity.OnCreate` reads the tap's `pageUrl`", "`OnNewIntent` does; a push that arrives while the app is open is shown by Firebase's `OnMessageReceived` as a local notification carrying it"],
                ["iOS and macOS", "`AppDelegate.FinishedLaunching` reads it from the launch options", "`AppUNUserNotificationCenterDelegate.DidReceiveNotificationResponse` does, and `WillPresentNotification` shows a push while the app is in front"]
            ]),
            new GuideCode(MessagingFacts.NotificationClick),
            new GuideCode(MessagingFacts.AndroidTap),
            new GuideText("Each native entry point ends in `Routes.OpenUniversalLink`, which waits for the app's services to be ready, so a tap that launches the app still lands on its page:"),
            new GuideCode(MessagingFacts.OpenUniversalLink)
        ],
        new("android", "On Android, a tap opens the right page when the app was closed, but not when it was already running. Where do you look?",
        [
            new("newintent", "MainActivity.OnNewIntent", true, "A running app gets the tap as a new intent there.", IsCode: true),
            new("oncreate", "MainActivity.OnCreate", false, "That runs only when the tap launches the app, the case that works.", IsCode: true),
            new("sw", "The service worker's notificationclick", false, "That's the web's; the native app has none.")
        ]));
    //#endif

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops =
    [
        Messages,
        PubSub,
        //#if (signalR == true)
        SignalR,
        Invoke,
        //#endif
        JavaScript,
        Coordinator,
        Butil,
        //#if (notification == true)
        Push,
        PushSetup,
        PushTesting,
        //#endif
    ];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Message, "Every channel ends in PubSubService, under a name from ClientAppMessages."),
        new(BitIconName.Sync, "Subscribe once ready, keep the Action it returns and call it on dispose; persistent goes to the first late subscriber only."),
        //#if (signalR == true)
        new(BitIconName.Server, "The server Publishes through SignalR; the payload arrives as a JsonElement. Reach a user's devices through their sessions' connections."),
        new(BitIconName.Switch, "SendAsync for many, fire and forget; InvokeAsync for one connection whose answer you need."),
        //#endif
        new(BitIconName.Code, "JavaScript publishes with App.publishMessage, a string payload only; window messages must be same-origin."),
        new(BitIconName.Org, "AppClientCoordinator starts the channels and moves them to each new user in PropagateAuthState."),
        new(BitIconName.Ringer, "Butil's Notification shows one from the running app; act on its click with ShowTracked."),
        //#if (notification == true)
        new(BitIconName.Send, "RequestPush with a filter, an app-relative PageUrl, to devices that opted in; Windows and Linux have none."),
        new(BitIconName.Settings, "bit pipeline stores each platform's credentials; development uses user secrets."),
        new(BitIconName.TestBeaker, "Test all four states of the app, on every platform."),
        //#endif
    ];
}
