//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.ErrorHandling;

/// <summary>
/// How the project handles exceptions, stop by stop: known and unknown ones, the family to throw from, their way from
/// the server to the client, the data they carry, how components catch them, what the user sees, the last resort and the
/// handler of each app, read from the code each stop points at.
/// </summary>
public static class ErrorHandlingTourFacts
{
    public static readonly GuideStop Known = new("known", "Known or not", BitIconName.ErrorBadge, "Known and unknown exceptions",
        "An exception thrown on purpose speaks to the user; any other one is a bug, and the user only learns that something failed.",
        [
            new GuideText("The project sorts every exception by one question: was it thrown on purpose? A known exception derives from `KnownException` (`src/Shared/Infrastructure/Exceptions`): an expected case, like an expired token or a row that isn't there, whose message is written for the user, in their language. Anything else, a `NullReferenceException` or an `InvalidOperationException`, is unknown: a bug, or a case nobody planned for."),
            new GuideVisual(ErrorHandlingVisuals.Outcomes),
            new GuideText("Every exception handler decides what the user reads in one place:"),
            new GuideCode(ErrorHandlingFacts.MessageToShow),
            new GuideCallout(true, "A known exception's message reaches the user as written", "Never put a secret, an id or a stack trace in it. Details go into the logs with `WithData` (stop 4); an unknown exception's details stay in the logs, and on the screen only in Development."),
            new GuideText("They're logged at different levels too, so a bug stands out from what was expected:"),
            new GuideCode(ErrorHandlingFacts.LogLevels),
            new GuideList(
                "Known, `TransientException` included: Error. It's the app doing its job, not a bug.",
                "Transient but not known, like a timeout, a dropped connection or a database that's briefly unreachable, and on the api a malformed request (`BadHttpRequestException`): Warning. It passes by itself; it isn't a bug.",
                "Anything else: Critical. A bug to fix."),
            new GuideText("The client's handler logs on the same ladder, so a level means the same on both sides."),
            new GuideText("Outside Development, the telemetry the project exports keeps every unknown error and samples the known and transient ones, 5% of them, so the expected ones don't fill your storage (`AppBelemetryProcessor`). The Logging, OpenTelemetry and health checks board (`/boards/logging-telemetry-health`) has the rest.")
        ],
        new("unknown", "A user in Production sees a message box saying \"Something went wrong on our side\". What do you know?",
        [
            new("down", "The server is down", false, "A server the app can't reach comes back as a TransientException, \"Unable to connect to server.\", in a snack bar."),
            new("bug", "The code hit an exception nobody threw on purpose: its details are in the logs, as Critical", true, "Outside Development only an exception that isn't a KnownException shows that line; the logs have the rest."),
            new("empty", "A KnownException was thrown without a message", false, "A known exception's message always shows as written; one made without a message uses its type's own, like \"Resource not found\".")
        ]));

    public static readonly GuideStop Throw = new("throw", "Throwing one", BitIconName.Error, "Pick the exception that says what happened",
        "Each known exception carries a message for the user, a key that names it, and in an api an HTTP status.",
        [
            new GuideText("Throwing is how code says \"this can't go on\", and where the project catches it (stop 5) it never takes the app down. Pick the exception that names the case. The ones an api throws derive from `RestException`, which gives each its HTTP status; two derive from `KnownException` directly and carry none."),
            new GuideVisual(ErrorHandlingVisuals.Family),
            new GuideCode(ErrorHandlingFacts.NotFound),
            new GuideText("The message is a key of `AppStrings`, or a string already translated, never an English sentence in code. `Key` keeps the key either way:"),
            new GuideCode(ErrorHandlingFacts.KnownException),
            new GuideCode(ErrorHandlingFacts.ConfirmEmail),
            new GuideList(
                "`nameof(AppStrings.ExpiredToken)` makes the message and `Key` the same key; the api's handler sees they match and translates it into the user's language as it answers.",
                "`Localizer[nameof(AppStrings.UserLockedOut), tryAgainIn.HumanizeWait()]` is already translated, with its values filled in; `Key` is still `UserLockedOut`.",
                "`new ResourceNotFoundException()`, with no message, uses its type's own key, `ResourceNotFoundException`, which reads \"Resource not found\"."),
            //#if (module == "Admin")
            new GuideText("A business rule the api checks is a `BadRequestException` too, like deleting a category that still has products:"),
            new GuideCode(ErrorHandlingFacts.BusinessRule),
            //#endif
            new GuideCallout(true, "DomainLogicException answers 500", "It carries no status, so an api that throws it answers `500 Internal Server Error`. The user still reads its message, but whatever else calls the api sees a server failure. In an api, throw the `RestException` that says what happened.")
        ],
        new("delete", "A user tries to delete a brand that still has products. What does the api throw?",
        [
            new("invalid", "throw new InvalidOperationException(\"Brand has products\");", false, "That's unknown: the user reads \"Something went wrong on our side\" and the logs call it Critical, a bug.", IsCode: true),
            new("domain", "throw new DomainLogicException(Localizer[nameof(AppStrings.BrandHasProducts)]);", false, "The message shows, but the api answers 500: a server failure to anything else that calls it.", IsCode: true),
            new("bad", "throw new BadRequestException(Localizer[nameof(AppStrings.BrandHasProducts)]);", true, "A 400 with a translated message the user reads as it is.", IsCode: true)
        ]));

    public static readonly GuideStop Journey = new("journey", "Server to client", BitIconName.Send, "From the server's throw to the client's catch",
        "The server writes the exception as problem details; the client turns them back into the same exception.",
        [
            new GuideVisual(ErrorHandlingVisuals.Journey),
            new GuideText("`ApiServerExceptionHandler` writes every error the api answers with. It logs the exception with the request's context (the user and their session, the client's IP, app version and platform, the culture, the request's id), picks the status code, and writes the body in the standard shape for HTTP api errors, RFC 7807's problem details. Every response carries a `Request-Id` header, the id the request's log entries carry as `RequestId`."),
            new GuideCode(ErrorHandlingFacts.StatusAndMessage),
            new GuideCode(ErrorHandlingFacts.ProblemJson),
            new GuideList(
                "`type` is the exception's class, in full, and `key` its resx key. An unknown exception comes back as `UnknownException`, which is unknown on the client too, its `title` the generic line, or the whole exception in Development.",
                "`traceId` is the OpenTelemetry trace the request belongs to, which holds everything the server did for it. The request's own number is in the `Request-Id` header; for an unknown error the message box shows it as *Error number*, and it finds the server's log entry.",
                "A `ResourceValidationException` adds `payload`, the messages for each field. On the client they are its `Message` too, so a page that has no form shows them as it shows any other error.",
                "Extra members, here `TryAgainIn`, come from `WithExtensionData` (next stop). They sit at the top level, not in an `extensions` object: a client in another language reads `body.traceId`, not `body.extensions.traceId`."),
            new GuideText("On the client, `ExceptionDelegatingHandler` reads that body and throws the same exception type again, with the translated message, the `Key`, and the extra members and the request's id in its `Data`. The client's log entry for it carries that `RequestId` too, which ties it to the server's. So the client catches what the server threw:"),
            new GuideCode(ErrorHandlingFacts.CatchByType),
            new GuideText("Where the type isn't enough, compare `Key`: it's the resx key in every language."),
            new GuideCode(ErrorHandlingFacts.CatchByKey),
            new GuideTable(["The call ends with", "The client throws"],
            [
                ["problem details from the project's api", "the exception the server threw"],
                ["plain text from the project's api", "`BadRequestException` with that text"],
                ["401, 403 or 429 with any other body", "`UnauthorizedException`, `ForbiddenException` or `TooManyRequestsException`"],
                ["no answer: offline, a server it can't reach, a 502, 503 or 504", "`TransientException`: \"Unable to connect to server.\""],
                ["the api's `ClientNotSupportedException`, for an app older than it accepts", "it too, once it has started the force update, which asks the user to update (the Force update board, `/boards/force-update`)"]
            ])
        ],
        new("type", "The api throws new ResourceNotFoundException(Localizer[nameof(AppStrings.BrandNotFound)]). What does the page's catch get?",
        [
            new("same", "A ResourceNotFoundException, its message translated, its Key BrandNotFound", true, "The client builds the type from type, the message from title and Key from key."),
            new("http", "An HttpRequestException with status 404", false, "ExceptionDelegatingHandler turns the api's problem details into the exception, not into a bare HTTP error."),
            new("key", "A ResourceNotFoundException whose message is the key, BrandNotFound", false, "The server translates the message before it writes title; the key travels on its own, as key.")
        ]));

    public static readonly GuideStop Data = new("data", "Extra data", BitIconName.Database, "WithData for your logs, WithExtensionData for the client",
        "Attach values to an exception: WithData keeps them in the logs, WithExtensionData sends them to the client too.",
        [
            new GuideText("`WithData` (`src/Shared/Infrastructure/Extensions/ExceptionExtensions.cs`) works on any exception and puts values in its `Data`. The exception handler adds them to the log entry's scope, the name-value pairs logged with it, so wherever the project's logs go, they go too: which user, which row, which email. A log entry then answers your questions without the user seeing any of it."),
            new GuideCode(ErrorHandlingFacts.WithDataCalls),
            new GuideText("`WithExtensionData` (`src/Server/Boilerplate.Server.Api/Infrastructure/Extensions/KnownExceptionExtensions.cs`) is the server's, and only for a known exception. Its values go into the problem details the client gets, and into the log as well."),
            new GuideCode(ErrorHandlingFacts.WithExtensionDataCalls),
            new GuideVisual(ErrorHandlingVisuals.Data),
            new GuideText("A lockout uses both: the user's id for the logs, how long to wait for the client."),
            new GuideCode(ErrorHandlingFacts.LockedOut),
            new GuideText("On the client, `TryGetExtensionDataValue<T>` reads a value back. The elevated access dialog counts down until another code can be sent:"),
            new GuideCode(ErrorHandlingFacts.ReadExtensionData),
            new GuideCallout(true, "Read it as a type the client's JSON knows", "The value reaches the client as JSON, read through `AppJsonContext`: a type it doesn't list makes the read throw, naming the `[JsonSerializable]` line to add. `TimeSpan` is listed. The server sends a value of any type."),
            new GuideList(
                "How long to wait before trying again: a rate limit, a lockout (`TryAgainIn`, `RetryAfter`).",
                "What the user can do next: `.WithExtensionData(\"AvailableQuantity\", 0).WithExtensionData(\"NextRestockDate\", restockDate)` on a `ConflictException` for a product out of stock.",
                "Neither is shown to the user: what they should read goes in the message.")
        ],
        new("lockout", "A lockout should log the user's id and tell the client how long to wait. Which line?",
        [
            new("leak", ".WithExtensionData(\"UserId\", user.Id).WithExtensionData(\"TryAgainIn\", tryAgainIn)", false, "That sends the user's id to whoever made the request; it only needs the wait.", IsCode: true),
            new("both", ".WithData(\"UserId\", user.Id).WithExtensionData(\"TryAgainIn\", tryAgainIn)", true, "The id stays in the logs; the wait reaches the client, and the logs too.", IsCode: true),
            new("logs", ".WithData(\"UserId\", user.Id).WithData(\"TryAgainIn\", tryAgainIn)", false, "WithData never leaves the server: the client gets no TryAgainIn to count down from.", IsCode: true)
        ]));

    public static readonly GuideStop Components = new("components", "In components", BitIconName.Code, "Components catch it for you",
        "Throw from a lifecycle method or a wrapped handler, and it's logged and shown while the component goes on working.",
        [
            new GuideText("Components derive from `AppComponentBase`, and pages from `AppPageBase`, which catch what their lifecycle methods throw. Override the project's methods, not Blazor's:"),
            new GuideTable(["Override", "Instead of"],
            [
                ["`OnInitAsync()`", "`OnInitializedAsync()`"],
                ["`OnParamsSetAsync()`", "`OnParametersSetAsync()`"],
                ["`OnAfterFirstRenderAsync()`", "`OnAfterRenderAsync(firstRender: true)`"]
            ]),
            new GuideCode(ErrorHandlingFacts.SealedLifecycle),
            new GuideText("`OnInitialized`, `OnInitializedAsync` and `OnParametersSetAsync` are sealed, so the safe ones are the only ones a component can override."),
            new GuideCode(ErrorHandlingFacts.LifecycleUse),
            //#if (brouter == true)
            new GuideText("Pages also catch what the hooks of bit Brouter, the project's router, throw: `OnActivated`, `OnDeactivated`, `OnDeactivating`, `OnRenavigated` and `OnRenavigating`."),
            //#endif
            new GuideText("An event handler in a `.razor` file goes through `WrapHandled`, which catches the same way:"),
            new GuideCode(ErrorHandlingFacts.WrapHandledRazor),
            new GuideCode(ErrorHandlingFacts.WrapHandledForms),
            new GuideText("It logs, with the exception, the component's type, the handler as you wrote it, and the file, member and line it's on, so the log entry points at the very line."),
            new GuideTable(["Thrown from", "What happens"],
            [
                ["`OnInitAsync`, `OnParamsSetAsync`, `OnAfterFirstRenderAsync`", "caught: logged and shown, and the component goes on working"],
                ["a handler in `WrapHandled`", "the same"],
                ["your own `try`/`catch`", "yours to handle; `ExceptionHandler.Handle(exp)` logs and shows it the same way"],
                ["a handler without `WrapHandled`, the markup as it renders, `OnAfterRenderAsync` after the first render", "nothing catches it: the error boundary takes the place of the whole app (stop 7)"]
            ])
        ],
        new("click", "A button's OnClick calls an async Save that throws, without WrapHandled. What does the user see?",
        [
            new("box", "A message box with the error", false, "That's what WrapHandled gives; without it the component never sees the exception."),
            new("nothing", "Nothing: Blazor drops it", false, "An exception from an event handler is never dropped: unhandled, it reaches the error boundary."),
            new("boundary", "The error boundary's page in place of the app", true, "Nothing catches it on the way, so Blazor hands it to the boundary around the whole app.")
        ]));

    public static readonly GuideStop Display = new("display", "What users see", BitIconName.Message, "A message box, a snack bar, or nothing",
        "ClientExceptionHandlerBase logs every exception it's handed, then shows it the way its kind asks.",
        [
            new GuideVisual(ErrorHandlingVisuals.Display),
            new GuideTable(["Display kind", "Shows", "By default for"],
            [
                ["`Interrupting`", "a message box titled Error, which the user closes", "every exception not below"],
                ["`NonInterrupting`", "a snack bar that goes away by itself", "`TransientException` and `UnauthorizedException`"],
                ["`None`", "nothing; in Development, `Debugger.Break()` pauses an attached debugger on it", "what you ask for"]
            ]),
            new GuideCode(ErrorHandlingFacts.DisplayKind),
            new GuideText("To show one differently, pass its kind: `ExceptionHandler.Handle(exp, ExceptionDisplayKind.NonInterrupting)`."),
            new GuideText("Some exceptions are neither logged nor shown on the client: `OperationCanceledException` (and `TaskCanceledException`, which derives from it), `TimeoutException`, `JSDisconnectedException` (a Blazor Server tab that was closed or reloaded), `ClientNotSupportedException`, and any exception that wraps one of them. An api call canceled because the user left the page, or that timed out, ends this way: the client wraps it in a `TransientException`, but what's inside is a cancellation. The api doesn't log a `ClientNotSupportedException` either.")
        ],
        new("offline", "The phone loses its connection while a page loads its data. What does the user get?",
        [
            new("box", "A message box they have to close", false, "That's for the other exceptions; a transient one passes by itself."),
            new("snack", "A snack bar saying \"Unable to connect to server.\"", true, "The failed call becomes a TransientException, which shows as a snack bar."),
            new("boundary", "The error boundary", false, "The page's OnInitAsync caught it; the boundary only gets what nothing caught.")
        ]));

    public static readonly GuideStop Boundary = new("boundary", "Last resort", BitIconName.Repair, "The error boundary and unhandled exceptions",
        "What escapes every catch is still logged, and the boundary stops the app from going blank.",
        [
            new GuideVisual(ErrorHandlingVisuals.Boundary),
            new GuideText("`AppErrorBoundary` wraps the whole app in `Routes.razor`. When an exception reaches it, its page takes the place of the app, layout included, and so of where message boxes and snack bars render. It shows a known exception's message under its title, and in Development the whole exception."),
            new GuideCode(ErrorHandlingFacts.BoundaryHandle),
            new GuideList(
                "Home goes to the home page, and Refresh reloads the page.",
                "Recover renders the app again in place.",
                "The diagnostic button recovers too, then opens the in-app dev tools on the errors logged (the In-app dev tools board, `/boards/in-app-dev-tools`)."),
            new GuideText("Exceptions nobody catches at all, on a background thread or in a task nobody awaited, are caught by each app's start-up code: `AppDomain.UnhandledException` and `TaskScheduler.UnobservedTaskException` everywhere, and `Application.ThreadException` in the Windows app too. They're logged; in Development a snack bar shows them, in Production nothing does, and the web server never shows them."),
            new GuideCode(ErrorHandlingFacts.Unhandled),
            new GuideCallout(true, "Aim never to reach the boundary", "It means an exception got past every catch. Wrap the handler in `WrapHandled`, or move the work into a lifecycle method.")
        ],
        new("where", "The error boundary shows after a click on a page. Where do you look first?",
        [
            new("api", "The api: it answered with an error", false, "An api error thrown into a wrapped handler is a message box, not the boundary."),
            new("wrap", "The click's handler in the .razor file: it isn't in WrapHandled", true, "A wrapped handler shows a message box and the page stays; only an unwrapped one reaches the boundary."),
            new("boundary", "AppErrorBoundary: it catches too much", false, "It gets only what nothing else caught.")
        ]));

    public static readonly GuideStop Handlers = new("handlers", "Handlers", BitIconName.Devices3, "One handler for each place the app runs",
        "They all derive from SharedExceptionHandler; the client's share ClientExceptionHandlerBase on the way.",
        [
            new GuideVisual(ErrorHandlingVisuals.Handlers),
            new GuideText("`SharedExceptionHandler` holds what they all share: the message to show (stop 1), the message to log with its inner exceptions, unwrapping a `TargetInvocationException` to the exception inside it, the exceptions to ignore, the data attached to an exception, and whether a failure is transient."),
            new GuideText("Each app registers its own as `ClientExceptionHandlerBase`, and as `SharedExceptionHandler` too, so a component asks for the base class and gets its platform's handler:"),
            new GuideCode(ErrorHandlingFacts.Registration),
            new GuideText("A platform's crash reporting goes in its own handler, so the other apps don't download it: Firebase Crashlytics in `MauiExceptionHandler`, a browser's analytics in `WebClientExceptionHandler`, Windows Error Reporting in `WindowsExceptionHandler`. A logger provider, like Sentry's, needs no change to a handler: `ClientExceptionHandlerBase` logs every exception it handles, so the provider gets them all."),
            new GuideCode(ErrorHandlingFacts.CrashlyticsUse),
            new GuideCallout(true, "The Linux app compiles MauiExceptionHandler too", "Client.Linux builds Client.Maui's code with its own packages, not Client.Maui's. A call into a package Linux doesn't have goes in a conditional compilation block on the platforms that have it, such as `Android`, or the Linux build breaks."),
            new GuideText("`WebServerExceptionHandler` derives from `ClientExceptionHandlerBase`, not from `SharedExceptionHandler` directly: to a component it's a client's handler that happens to run in the web server. While the response hasn't started, it sets its status code from a `RestException`, or 500, so a pre-render that failed without streaming isn't stored by the response cache (`AppResponseCachePolicy.cs`). Then the base class shows the error as anywhere else."),
            new GuideCode(ErrorHandlingFacts.WebServerHandler),
            new GuideCallout(false, "Change how the client shows errors in ClientExceptionHandlerBase", "Blazor Server and pre-rendering go through it too, by way of `WebServerExceptionHandler`."),
            new GuideText("On the server, `ApiServerExceptionHandler.Handle(exp)` is public, for code that catches an exception itself and still wants it logged and turned into problem details.")
        ],
        new("crash", "You add Firebase Crashlytics to report the Android app's errors. Where does its RecordException call go?",
        [
            new("base", "In ClientExceptionHandlerBase", false, "That's Client.Core: the web app would download Crashlytics too."),
            new("catch", "In each component's catch", false, "Components hand exceptions to the handler; one place sees them all."),
            new("maui", "In MauiExceptionHandler.Handle, before the base call", true, "Only the MAUI app downloads the package, and every exception the app handles passes there. The Linux app compiles that file too, so the call goes in a block for the Android build.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Known, Throw, Journey, Data, Components, Display, Boundary, Handlers];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.ErrorBadge, "A KnownException's message reaches the user as written; any other exception is a bug, shown as \"Something went wrong on our side\" outside Development."),
        new(BitIconName.Error, "Throw the RestException that names the case, with an AppStrings key or a translated message; DomainLogicException answers 500."),
        new(BitIconName.Send, "The api writes problem details; the client throws the same exception again, so catch it by type, or by Key."),
        new(BitIconName.Database, "WithData stays in the logs; WithExtensionData reaches the client too, read with TryGetExtensionDataValue."),
        new(BitIconName.Code, "Override OnInitAsync, OnParamsSetAsync and OnAfterFirstRenderAsync, and put every .razor handler in WrapHandled."),
        new(BitIconName.Message, "A message box by default, a snack bar for TransientException and UnauthorizedException; canceled calls are never shown."),
        new(BitIconName.Repair, "The error boundary only gets what nothing caught: if it shows, find the unwrapped handler."),
        new(BitIconName.Devices3, "Each app has its handler; crash reporting goes in the platform's, display changes in ClientExceptionHandlerBase.")
    ];
}
