//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.ForceUpdate;

/// <summary>
/// How the project makes an app that is too old update before it calls the server again, stop by stop, read from the code
/// each stop points at, in the template's conditions of what each part describes.
/// </summary>
public static class ForceUpdateTourFacts
{
    public static readonly GuideStop Idea = new("idea", "The idea", BitIconName.Lightbulb, "Checked on every request",
        "After a breaking change, apps older than the minimum stop working and ask the user to update, even ones already open.",
        [
            new GuideText("Your server and the apps that call it ship separately: the web app, the Windows and Linux apps and the store apps can each be a version behind the api you just deployed. When a change breaks older apps, the server has to stop serving them and get them updated, instead of letting them send requests it no longer understands."),
            new GuideText("Most apps check their version once, when they start. This project checks it on every request the app sends to its server, so an app that has been open for hours is caught on its very next call. Five parts do it, one after the other:"),
            new GuideVisual(ForceUpdateVisuals.Chain),
            new GuideText("Here is why checking every request matters. A user opens the web app at 9:00; at 10:00 you deploy a breaking change and raise the minimum; at 10:05 they're still in the app:"),
            new GuideVisual(ForceUpdateVisuals.Timeline)
        ],
        new("open", "You raise MinimumSupportedWebAppVersion at 10:00. A user has had the app open since 9:00. When do they see the update message?",
        [
            new("next", "On their next request to the server", true, "Every request carries the app's version and is checked, so the first one after 10:00 is refused."),
            new("restart", "The next time they start the app", false, "That's a startup-only check. Here the running app is checked too, so it can't keep calling a changed api for hours."),
            new("never", "Never: the web app's service worker keeps serving the old version", false, "The service worker serves the old files, but the old app still calls the server, which refuses it and starts the update.")
        ]));

    public static readonly GuideStop Headers = new("headers", "Headers", BitIconName.Send, "The app says which version it is",
        "Every request to your own server carries X-App-Version and X-App-Platform.",
        [
            new GuideText("`RequestHeadersDelegatingHandler` sits in the chain of handlers every `HttpClient` of the app uses, so no api call can forget them:"),
            new GuideCode(ForceUpdateFacts.Headers),
            new GuideTable(["Header", "Value", "From"],
            [
                ["`X-App-Version`", "the app's version, like `1.2.0`", "`AppTelemetryContext.AppVersion`: the assembly's version, three parts"],
                ["`X-App-Platform`", "`Android`, `Ios`, `MacOS`, `Windows`, `Web` or `Linux`", "`AppPlatform.Type`, the platform the app runs on"]
            ]),
            new GuideList(
                "Only requests to your own server get them. A call to an outside api (one whose client the project marks as external) goes without them, and without `X-Origin` too: headers it doesn't expect can make it refuse the call under CORS.",
                "A header the request already has is kept, not added twice."),
            new GuideText("The version is the one the app was built with: `<Version>` in `src/Directory.Build.props`, which every project of the solution shares, the server included. A new project starts at `0.0.1`."),
            new GuideCode(ForceUpdateFacts.ProjectVersion),
            new GuideCode(ForceUpdateFacts.AppVersion),
            //#if (signalR == true)
            new GuideText("SignalR builds its HTTP handlers from the same chain, so the requests it sends to `app-hub` over HTTP carry the two headers too: first of all its negotiate request, which asks the server how to connect before the WebSocket opens."),
            new GuideCode(ForceUpdateFacts.HubHandlers),
            new GuideText(ForceUpdateTourNotes.HubHeaders),
            //#endif
        ],
        new("version", "You set the web minimum to 1.4.0 and release a new web app. The new app is refused too. What did you forget?",
        [
            new("props", "To raise <Version> in src/Directory.Build.props to 1.4.0 or above", true, "The app sends the version it was built with; the new build still said the old one.", IsCode: true),
            new("setting", "To set X-App-Version in the client's appsettings.json", false, "No setting sends it: the header is the app's own assembly version, set by <Version>."),
            new("cache", "To clear the browser's cache", false, "A fresh download of the same build sends the same version, and is refused the same way.")
        ]));

    public static readonly GuideStop Middleware = new("middleware", "Middleware", BitIconName.Filter, "The server compares",
        "ForceUpdateMiddleware reads the two headers on every request and throws when the app is below the minimum.",
        [
            new GuideCode(ForceUpdateFacts.Middleware),
            new GuideList(
                "It reads `X-App-Version` and `X-App-Platform`.",
                "It takes the minimum for that platform from the settings, or, where none is set, the start of the server's major version.",
                "An app below it gets `ClientNotSupportedException`, with the reason in its data; any other request goes on."),
            new GuideText("It runs right after CORS and before authentication, so it refuses an old app before anything else is done for it, signed in or not:"),
            new GuideCode(ForceUpdateFacts.Pipeline),
            new GuideCallout(false, "It fails open", "A request without both headers, or with a version or platform it can't read (a number like `999` isn't a platform), simply goes on: a browser, a health probe or `curl` isn't an app the check is for. It never turns odd headers into a server error."),
            new GuideText("Try the rule. The server here is version 2.3.0; pick the platform's minimum and the app's version:"),
            new GuideVisual(ForceUpdateVisuals.Rule)
        ],
        new("probe", "A health probe calls your api without an X-App-Platform header. What does ForceUpdateMiddleware do?",
        [
            new("passes", "Lets it through", true, "Without a version and a platform it can read, the request isn't from one of your apps, so the check doesn't apply."),
            new("refuses", "Refuses it with ClientNotSupportedException", false, "Only a readable version below the minimum is refused; missing headers fail open."),
            new("error", "Fails with a server error", false, "It reads both headers with TryParse, so odd or missing headers never throw.")
        ]));

    public static readonly GuideStop Settings = new("settings", "Settings", BitIconName.Settings, "Where the minimum is set",
        "SupportedAppVersions in Server.Api's appsettings.json: one minimum per platform, all empty at first.",
        [
            new GuideCode(ForceUpdateFacts.Settings),
            new GuideText("`ServerApiSettings` reads them into `SupportedAppVersionsOptions`, and its `GetMinimumSupportedAppVersion` decides the minimum the middleware compares with:"),
            new GuideCode(ForceUpdateFacts.SettingsClass),
            new GuideTable(["The platform's minimum is", "An app is refused when"],
            [
                ["set, like `2.2.0`", "its version is below `2.2.0`, whatever the server's version"],
                ["empty, as at first", "its major version is behind the server's: a 2.x server refuses 1.9, accepts 2.0 and up"]
            ]),
            new GuideList(
                "The server's version is its build's own, the same `<Version>` in `src/Directory.Build.props`. At `0.0.1` the major is 0, so no app is behind until you reach `1.0.0`.",
                "Raise a minimum when you deploy a change that breaks older apps, to make users take a security fix, or to stop supporting old versions."),
            new GuideCallout(true, "Keep them in appsettings.json", "The deployment refuses a GitHub variable or secret that would set `SupportedAppVersions` (or `APP_VERSION`): `bit api check` (stop 8) reads the minimums from Server.Api's appsettings files and the version from `src/Directory.Build.props`, so they must stay there.")
        ],
        new("major", "Your server goes from 1.8.0 to 2.0.0 and no minimum is set. A 1.9.3 Android app calls it. What happens?",
        [
            new("refused", "It's refused and asked to update", true, "With no minimum set, the minimum is 2.0: its major version, 1, is behind the server's."),
            new("accepted", "It's accepted: no minimum is set", false, "Empty doesn't mean no check: the server's major version is the minimum then."),
            new("webonly", "Only web apps are refused", false, "The major-version rule applies to every platform without a minimum of its own.")
        ]));

    public static readonly GuideStop Message = new("message", "The message", BitIconName.Megaphone, "The app hears the refusal",
        "ClientNotSupportedException crosses to the app, which publishes FORCE_UPDATE and keeps it until someone listens.",
        [
            new GuideText("`ClientNotSupportedException` is a `BadRequestException`, so the server answers 400, and its message is the key of the update's title. It lives in `src/Shared`, so the app rebuilds the same exception from the answer:"),
            new GuideCode(ForceUpdateFacts.NotSupported),
            new GuideText("`ExceptionDelegatingHandler`, in the same chain of handlers as the headers, catches it, publishes `FORCE_UPDATE` and throws it on to the code that made the call:"),
            new GuideCode(ForceUpdateFacts.Publish),
            new GuideText("Thrown on, it reaches the calling page's own error handling too, which can show its message, the update's title, the way it shows any error."),
            new GuideText("`persistent: true` is what makes the message safe to publish this early: when nobody listens yet, as when the app's very first call is refused, the message is kept and handed to the first listener that subscribes, instead of being lost."),
            new GuideText("It's not an error to log. `IgnoreException` leaves it out of the logs, on the app and on the server alike, so a release that refuses old apps doesn't fill them with noise:"),
            new GuideCode(ForceUpdateFacts.Ignore),
            new GuideText("Signing out ignores it too, so an outdated app can still sign out on the device:"),
            new GuideCode(ForceUpdateFacts.SignOut),
            //#if (signalR == true)
            new GuideText("A SignalR error that ends with the same key publishes the same message. It needn't be kept: SignalR connects only once the app is running, when the snack bar is already listening."),
            new GuideCode(ForceUpdateFacts.HubError),
            //#endif
        ],
        new("first", "The app's very first call is refused, before any page has rendered. Is the update message lost?",
        [
            new("kept", "No: it's kept until the snack bar subscribes", true, "persistent: true queues it, and Subscribe hands it over at once."),
            new("lost", "Yes: nobody was listening when it was published", false, "That's what a message without persistent: true does; this one waits."),
            new("logged", "No: it's logged, and the logs show it later", false, "It's not logged at all: IgnoreException leaves it out on purpose.")
        ]));

    public static readonly GuideStop SnackBar = new("snackbar", "Snack bar", BitIconName.Warning, "The user is told",
        "ForceUpdateSnackBar, in MainLayout, pops up a message the user can't close, with an Update button.",
        [
            new GuideText("A snack bar is bit BlazorUI's `BitSnackBar`: a message that pops up over the page."),
            new GuideCode(ForceUpdateFacts.SnackBar),
            new GuideList(
                "`Persistent`: it has no close button, and Escape or a timer can't close it either.",
                "Its title, its body and its button come from `AppStrings`: Time for an update, This update is required to keep your app running smoothly, and Update.",
                "Update calls `IAppUpdateService.ForceUpdate()`, which each platform does its own way (the next stop)."),
            new GuideCode(ForceUpdateFacts.SnackBarCode),
            new GuideList(
                "It subscribes to `FORCE_UPDATE` and shows itself when the message comes.",
                "`isShown` keeps it to one, however many refused requests follow.",
                "It unsubscribes when it's disposed."),
            new GuideCallout(true, "Subscribe after the first render", "A kept `FORCE_UPDATE` is handed to the handler while `Subscribe` runs. Subscribed in `OnInitAsync`, the handler would run before the first render, while `bitSnackBar` is still null.")
        ],
        new("init", "You move the snack bar's Subscribe call into OnInitAsync. What goes wrong?",
        [
            new("null", "A message kept from an early refusal runs the handler while bitSnackBar is null", true, "Subscribe hands a kept message over at once, and the @ref is only set by the first render."),
            new("twice", "Every message shows two snack bars", false, "isShown keeps it to one, wherever it subscribes."),
            new("nothing", "Nothing: OnInitAsync runs first, so it's even safer", false, "Running first is the problem: the snack bar it calls doesn't exist yet.")
        ]));

    public static readonly GuideStop Update = new("update", "Updating", BitIconName.Download, "Each platform updates its own way",
        "IAppUpdateService has one method, ForceUpdate; the web, Windows and Linux apps and the store apps each implement it.",
        [
            new GuideCode(ForceUpdateFacts.UpdateService),
            new GuideVisual(ForceUpdateVisuals.Platforms),
            new GuideText("The web app asks the service worker, bit Bswup, for the new version. With `autoReload`, a version already downloaded is activated at once and the page reloads; otherwise it checks for one and reloads once it's in:"),
            new GuideCode(ForceUpdateFacts.WebUpdate),
            new GuideCode(ForceUpdateFacts.TryUpdatePwa),
            new GuideText("The Windows app uses Velopack: it looks for a newer release where `WindowsUpdate:FilesUrl` points, downloads it, and, since a force update sets `AutoReload`, applies it and restarts. Without `FilesUrl`, `ForceUpdate()` tells the user that updates aren't set up for the app yet, and when the feed has nothing newer, that there is no newer version yet; the update check the app runs each time it starts logs a warning then. It runs one update at a time. The Linux app does the same with `LinuxAppUpdateService`, a `[mirror]` of it, and `LinuxUpdate:FilesUrl` in Client.Linux's `appsettings.json`."),
            new GuideCode(ForceUpdateFacts.WindowsUpdate),
            new GuideCode(ForceUpdateFacts.WindowsSettings),
            new GuideText("The Android, iOS and macOS apps can't replace themselves: they open the app's page in its store, and the user installs the update there."),
            new GuideCode(ForceUpdateFacts.MauiUpdate),
            //#if (module == "Sales")
            new GuideText("The same `ForceUpdate()` runs from the in-app dev tools. Apps also update without being forced: the Windows and Linux apps check for a release each time they start, and the web app applies one it has downloaded when the user comes back after more than two minutes away, unless something is typed on the page."),
            //#else
            new GuideText("The same `ForceUpdate()` runs when the user clicks the app's version at the foot of the nav panel, and from the in-app dev tools. Apps also update without being forced: the Windows and Linux apps check for a release each time they start, and the web app applies one it has downloaded when the user comes back after more than two minutes away, unless something is typed on the page."),
            new GuideCode(ForceUpdateFacts.VersionButton)
            //#endif
        ],
        new("windows", "Windows users click Update and read that updates aren't set up for the app yet. What do you do?",
        [
            new("feed", "Set WindowsUpdate:FilesUrl in the Windows app's appsettings.json to where its releases are published", true, "Velopack looks for releases there; without it the app has nowhere to update from."),
            new("reload", "Set WindowsUpdate:AutoReload to true", false, "A force update sets it already; with no feed there's nothing to download.", IsCode: true),
            new("minimum", "Raise MinimumSupportedWindowsAppVersion", false, "That only asks more apps to update; they still have nowhere to update from.")
        ]));

    public static readonly GuideStop When = new("when", "When to raise", BitIconName.Calendar, "When to raise a minimum",
        "Raise it only for a change older apps can't survive, and let bit api check tell you which ones those are.",
        [
            new GuideTable(["Raise the minimum when you", "Leave it when you"],
            [
                ["change a request or response DTO in a way older apps can't read", "add an optional member to a DTO"],
                ["remove or rename an endpoint", "add an endpoint, keeping the old ones"],
                ["change how authentication or authorization works", "fix a bug that doesn't change the api's contract"],
                ["ship a fix for a critical security hole", "change only the UI"],
                ["migrate the database in a way older apps can't work with", ""]
            ]),
            new GuideText("Version with `MAJOR.MINOR.PATCH`: the major for a breaking change, which needs the update, the minor for new features that keep working with older apps, the patch for fixes. With no minimums set, raising the major is then the force update itself."),
            new GuideText("Each platform has its own minimum, so you can roll a breaking change out one platform at a time: the web app updates the moment you deploy, while a store app waits for the store's review. For example:"),
            new GuideTable(["Setting", "Value", "Why"],
            [
                ["`MinimumSupportedWebAppVersion`", "`2.0.0`", "the web app is already on 2.0"],
                ["`MinimumSupportedAndroidAppVersion`", "`1.5.0`", "2.0 is still in review: Android users keep 1.5 a while longer"],
                ["`MinimumSupportedIosAppVersion`", "`1.5.0`", "the same for iOS"]
            ]),
            new GuideText("Try it on the web app first, then raise the store apps' minimums once their new versions are out."),
            new GuideText("`bit api check` tells you whether a change breaks an older app. A Debug build of Server.Api writes its OpenAPI document to `openapi/current.json`, and `bit api release`, once `<Version>` in `src/Directory.Build.props` has the new version, keeps each release's as `openapi/<version>.json`. The check compares the api with every kept version from the lowest minimum on (the start of the server's major version where a platform has none) and fails on a change that breaks one of them."),
            new GuideList(
                "When it fails, keep the old shape working next to the new one, or raise the minimum past the versions it breaks.",
                "`bit api release` changes nothing while the check fails, and deletes the documents of versions the server no longer supports.",
                "Both fail when a minimum is above the version you're releasing: the server would refuse its own new apps."),
            new GuideText("Every deployment runs the check before it deploys, through `ci.yml`; Production also runs it with `--release`, which requires `openapi/<version>.json` for the version it ships to describe this api."),
            new GuideCode(ForceUpdateFacts.CiCheck),
            new GuideCode(ForceUpdateFacts.CdCheck)
        ],
        new("rename", "You renamed a DTO member that the 1.4 apps read, and bit api check fails. What are your options?",
        [
            new("both", "Keep the old member working next to the new one, or raise the minimum past 1.4", true, "Either the old apps keep working, or they're asked to update before they call again."),
            new("delete", "Delete openapi/1.4.0.json so the check skips it", false, "The 1.4 apps still run and still break; you'd only hide it."),
            new("version", "Raise <Version> in src/Directory.Build.props", false, "That versions your next release; the 1.4 apps users run are still 1.4.", IsCode: true)
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Idea, Headers, Middleware, Settings, Message, SnackBar, Update, When];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Lightbulb, "The app's version is checked on every request, so even an app that's already open is made to update."),
        new(BitIconName.Send, "Every request to your server carries X-App-Version, from <Version> in src/Directory.Build.props, and X-App-Platform."),
        new(BitIconName.Filter, "ForceUpdateMiddleware refuses an app below the minimum with ClientNotSupportedException; odd or missing headers pass."),
        new(BitIconName.Settings, "SupportedAppVersions sets a minimum per platform; empty, an app is refused when its major version is behind the server's."),
        new(BitIconName.Megaphone, "The app publishes FORCE_UPDATE, kept until someone listens, and never logs the exception."),
        new(BitIconName.Warning, "ForceUpdateSnackBar can't be closed; its Update button calls IAppUpdateService.ForceUpdate()."),
        new(BitIconName.Download, "The web app reloads, the Windows and Linux apps restart through Velopack, the store apps open their store page."),
        new(BitIconName.Calendar, "Raise a minimum only for a breaking change; bit api check says which apps a change breaks.")
    ];
}

/// <summary>Texts of the guide that differ with the project's options.</summary>
public static class ForceUpdateTourNotes
{
    //#if (signalR == true)
    //#if (redis == false)
    public const string HubHeaders = "So the server checks the version when SignalR connects. The WebSocket that follows can't carry headers of its own, so an app already connected is caught on its next api call instead.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string HubHeaders = "With Redis, though, the project skips the negotiate request, so SignalR connects over a WebSocket straight away, which can't carry headers of its own: the hub isn't checked, and an outdated app is caught on its next api call instead.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif
    //#endif
}
