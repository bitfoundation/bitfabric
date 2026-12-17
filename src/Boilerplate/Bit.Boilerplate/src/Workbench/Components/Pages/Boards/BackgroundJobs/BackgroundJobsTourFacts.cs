//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.BackgroundJobs;

/// <summary>
/// What happens to work the user started when they leave, stop by stop: cancellation on the server and the client,
/// NavigationLock, and background jobs with Hangfire, read from the code each stop points at.
/// </summary>
public static class BackgroundJobsTourFacts
{
    public static readonly GuideStop Map = new("map", "The map", BitIconName.BranchFork2, "Three ways work can end",
        "When the user leaves mid-request, the work is canceled, the user is held for a moment, or a background job takes it over.",
        [
            new GuideText("An api request lives only as long as the client waits for it and the server runs. Close the browser, tap Cancel, navigate away, or restart the server, and it's aborted. The project handles that in one of three ways, picked by what the work is:"),
            new GuideVisual(BackgroundJobsVisuals.Fates),
            new GuideText("The next stops take them in that order: cancellation first, as it's what every api call does; then `NavigationLock` for the few things that must finish; then background jobs, which take work out of the request altogether.")
        ],
        new("sms", "The user taps Send code, and the app texts them a code through a provider that takes a few seconds. Which way?",
        [
            new("job", "A background job", true, "The code has to go out even if they leave or the server restarts, and a provider that's briefly down is retried."),
            new("lock", "NavigationLock until it's sent", false, "That holds the user on a provider they don't control, and a restart still loses the SMS."),
            new("token", "Just pass the CancellationToken", false, "Then leaving the page cancels the very SMS they're waiting for.")
        ]));

    public static readonly GuideStop Server = new("server", "On the server", BitIconName.Server, "The server: pass the token on",
        "Every api method takes a CancellationToken and hands it to every async call it makes.",
        [
            new GuideText("ASP.NET Core fills an action's `CancellationToken cancellationToken` with the request's own, which is canceled when the client gives up on it: the user navigates away, closes the browser or the app, a newer request replaces this one (page 2 of a grid while page 1 still loads), or the Blazor component that made the call is disposed. That way the server doesn't spend time on an answer no one will read."),
            new GuideCode(BackgroundJobsFacts.Writes),
            new GuideText(BackgroundJobsFacts.WritesNote),
            new GuideCallout(true, "Scope every write to its owner", BackgroundJobsFacts.OwnerTerm),
            new GuideText("A method that returns `IQueryable` takes no token at all. Cancellation happens implicitly: the query runs after the action returns, when OData and EF Core read it, and they stop it themselves if the request is aborted."),
            new GuideCode(BackgroundJobsFacts.Query)
        ],
        new("iqueryable", "You add GetInvoices(), returning IQueryable<InvoiceDto> with [EnableQuery]. Where does its CancellationToken go?",
        [
            new("none", "Nowhere: OData and EF Core cancel the query themselves", true, "The query runs after the action returns, and it's tied to the request."),
            new("tolist", "Take one and call ToListAsync(cancellationToken)", false, "That reads every row into memory before OData can filter or page it; the IQueryable is already cancelable.", IsCode: true),
            new("nonetoken", "Pass CancellationToken.None: a query can't be stopped", false, "EF Core cancels a query in flight when its token is canceled.", IsCode: true)
        ]));

    public static readonly GuideStop Client = new("client", "On the client", BitIconName.Devices3, "The client: the component's own token",
        "A component passes CurrentCancellationToken to every api call; it's canceled when the component goes away.",
        [
            new GuideText("Pages and components inherit `AppComponentBase` (pages through `AppPageBase`), which owns a `CancellationTokenSource` and hands out its token as `CurrentCancellationToken`:"),
            new GuideCode(BackgroundJobsFacts.CurrentToken),
            new GuideList(
                "When the component is disposed - the user navigates away, closes the tab or the app - the source is canceled, so every call still running with its token is aborted, and the server's token with it.",
                "Once it's disposed, reading `CurrentCancellationToken` throws `OperationCanceledException`, so nothing new starts.",
                "`Abort()` cancels everything the component started so far and gives it a fresh token."),
            new GuideText("Pass it to every api call:"),
            new GuideCode(BackgroundJobsFacts.ClientCalls),
            new GuideText("The client's interface takes a token even where the server's method returns `IQueryable` and takes none: the client's token cancels the HTTP call."),
            new GuideCode(BackgroundJobsFacts.ClientInterface),
            new GuideList(
                "A `BitDataGrid`'s `ItemsProvider` gets a request with a `CancellationToken` of its own, which the grid cancels when a newer request replaces it, like page 2 while page 1 still loads. Pass that one there.",
                "A canceled call shows the user no error: the client's exception handler ignores `OperationCanceledException`.")
        ],
        new("grid", "In a BitDataGrid's ItemsProvider, which token do you pass to the api call?",
        [
            new("request", "The request's own CancellationToken", true, "The grid cancels it as soon as a newer page, sort or filter replaces the request.", IsCode: true),
            new("current", "CurrentCancellationToken", false, "It lives as long as the page, so page 1's load keeps running after the user asked for page 2.", IsCode: true),
            new("none", "None: the grid waits for each page anyway", false, "Then a page the user has left can't be stopped, on the client or on the server.")
        ]));

    public static readonly GuideStop Abandon = new("abandon", "Walking away", BitIconName.Leave, "When the user walks away",
        "A save the user didn't wait for is canceled, and that's the logical outcome.",
        [
            new GuideText($"{BackgroundJobsFacts.AbandonExample} navigates to another page, closes the browser or the app, or does anything else that navigates. The component is disposed, so the call is canceled automatically."),
            new GuideTable(["The user", "The call"],
            [
                ["waits for the answer", "finishes: they see the success or the error"],
                ["navigates to another page at once", "canceled"],
                ["closes the browser or the app", "canceled"]
            ]),
            new GuideText("That's OK. The answer could have been an error - a validation failure, a network error, a duplicate name - or a success, and they didn't wait for either. By leaving, they said they're no longer interested in it."),
            new GuideCallout(true, "Canceled is not undone", "Cancellation stops what hasn't happened yet. If the server's `SaveChangesAsync` had already finished, the change is saved; the user just never sees the answer. Work that must complete whatever the user does needs one of the next two stops.")
        ],
        new("committed", "A user taps Save, then a menu link. The server had already finished SaveChangesAsync. What's in the database?",
        [
            new("saved", "The new values", true, "The token only stops work still in progress; a finished save stays."),
            new("rolled", "The old values: the cancel rolls the save back", false, "Nothing rolls back a transaction that already committed."),
            new("error", "An error, shown on the next page", false, "A canceled call shows no error, and this one wasn't even canceled in time.")
        ]));

    public static readonly GuideStop Lock = new("lock", "NavigationLock", BitIconName.Lock, "NavigationLock: hold the user for a moment",
        "For short work that must finish, block navigation until it's done, so the page and its token stay alive.",
        [
            new GuideText("Blazor's `NavigationLock` runs a handler before every navigation inside the app. Calling `context.PreventNavigation()` keeps the user where they are, so the component isn't disposed and its call isn't canceled. Use it when:"),
            new GuideList(
                "an operation must complete;",
                "you want to warn the user before they navigate away;",
                "you need them to confirm they really want to leave;",
                "they have unsaved changes that would be lost."),
            new GuideText("The sign-out dialog uses it both ways. While it's open, the back button closes the dialog instead of leaving the page; while the user is being signed out, nothing navigates at all:"),
            new GuideCode(BackgroundJobsFacts.SignOutLock),
            new GuideCode(BackgroundJobsFacts.SignOutCode),
            new GuideList(
                "`NavigationLock` is rendered only while the dialog is open.",
                "The flag is set before the call starts and reset in `finally`, so the lock lifts whether the call succeeds or fails, and a second tap does nothing.",
                "Show the user why they can't leave: a `BitButton` with `Loading` bound to the flag spins until it's done."),
            new GuideTable(["The user", "With OnBeforeInternalNavigation"],
            [
                ["presses the browser's back button", "blocked"],
                ["clicks a menu item or a link in the app", "blocked"],
                ["refreshes, closes the tab or types another address", "not blocked: add `ConfirmExternalNavigation=\"true\"` and the browser asks Leave site? first"]
            ]),
            new GuideCallout(true, "Short operations only", "`NavigationLock` makes the user wait. For anything long, use a background job instead."),
            new GuideText("The pattern fits edit forms with unsaved changes, multi-step wizards, critical data-entry screens, payment forms and any operation that must not be interrupted. The sign-in panel uses it too: it treats its one-time code and two-factor panels as dialogs that the back button closes.")
        ],
        new("refresh", "A save is guarded by NavigationLock with OnBeforeInternalNavigation only. The user presses F5 during it. What happens?",
        [
            new("reload", "The page reloads and the save is canceled", true, "A refresh isn't an internal navigation; ConfirmExternalNavigation=\"true\" would have the browser ask first."),
            new("blocked", "It's blocked like the back button", false, "Only navigations inside the app reach OnBeforeInternalNavigation."),
            new("prompt", "The browser asks Leave site?", false, "Only with ConfirmExternalNavigation=\"true\" on the lock.")
        ]));

    public static readonly GuideStop When = new("when", "Background jobs", BitIconName.Clock, "When work outgrows the request",
        "Long work is queued as a background job: the user carries on, and the job survives a restart.",
        [
            new GuideText("Some work takes long: sending an SMS with a verification code, generating a large PDF report, processing uploaded files, sending bulk emails. Users shouldn't have to wait for it, keep the page open, or stay online until it's finished, and `NavigationLock` would make them do all three."),
            new GuideVisual(BackgroundJobsVisuals.Lifetime),
            new GuideText("So the request only enqueues the task and returns, and Hangfire, the project's background job library, runs it on the server. The user can navigate away at once, close the browser, and come back later to check the result."),
            new GuideList(
            [
                "Jobs are queued and processed asynchronously, outside any request.",
                "They're stored, so a server restart or crash doesn't lose them: they resume when it starts again.",
                "A job that fails is retried.",
                //#if (notification == true && signalR == true)
                "A long job can report its progress while it runs: `PushNotificationJobRunner` publishes `BACKGROUND_JOB_PROGRESS` through SignalR, and `JobProgress` in `MainLayout` shows it as a bar.",
                //#endif
            ])
        ],
        new("report", "An admin exports a report that takes two minutes to build. How do you run it?",
        [
            new("job", "Enqueue a background job", true, "They can leave, and a restart doesn't lose the export."),
            new("lock", "Keep them on the page with NavigationLock", false, "Two minutes stuck on one page, and a restart still loses the work."),
            new("timeout", "Raise the request's timeout", false, "It's still tied to the open page: leaving cancels it, and a restart loses it.")
        ]));

    public static readonly GuideStop Enqueue = new("enqueue", "Enqueue", BitIconName.Send, "Enqueue: hand the work to Hangfire",
        "A service enqueues a call to a job runner and returns at once; Hangfire runs it later.",
        [
            new GuideText("Sending an SMS is the project's example. `PhoneService.SendSms` doesn't send anything itself:"),
            new GuideCode(BackgroundJobsFacts.Enqueue),
            new GuideList(
                "`backgroundJobClient.Enqueue<PhoneServiceJobsRunner>(x => x.SendSms(...))` stores which method to call with which arguments, and returns immediately: the user doesn't wait.",
                "In development, the message is also written to the log; when no SMS provider is configured, nothing is enqueued.",
                "Hangfire supplies the runner's `PerformContext` and `CancellationToken` itself when it runs the job, so the expression leaves them out.",
                "Emails go the same way: `IdentityEmailService` enqueues `EmailServiceJobsRunner.SendEmailJob`."),
            new GuideCallout(true, "No HttpContext in a job", "A job runs later, on its own, maybe on another server: there's no `IHttpContextAccessor` or `User` object in it. If it needs the user, pass what it needs, like the user's id, as an argument of the job method."),
            new GuideText("The arguments are stored with the job - the phone number and the message here - so pass ids and values, never an entity or a service."),
            new GuideText("Each job runner is registered as a scoped service in `Program.Services.cs`, so it gets the same dependencies a controller does: `DbContext`, `IStringLocalizer` and the rest."),
            new GuideCode(BackgroundJobsFacts.Registration)
        ],
        new("user", "Your job must email the user who asked for a report. How does it know who that is?",
        [
            new("arg", "Pass the user's id as an argument of the job method", true, "The arguments are all a job gets from the request that enqueued it."),
            new("accessor", "Inject IHttpContextAccessor in the runner", false, "There's no request when the job runs, so its HttpContext is null.", IsCode: true),
            new("user", "Read User in the runner, as a controller does", false, "A job runner isn't a controller, and no one is signed in to a job.")
        ]));

    public static readonly GuideStop Runner = new("runner", "The job runner", BitIconName.Refresh, "The job runner: retry what can succeed",
        "Hangfire retries a failed job; the runner decides which failures are worth a retry.",
        [
            new GuideCode(BackgroundJobsFacts.Runner),
            new GuideText("`[AutomaticRetry]` sets how a failed job is retried:"),
            new GuideVisual(BackgroundJobsVisuals.Retry),
            new GuideList(
                "`Attempts = 3`: up to three retries after the first run, four runs in all.",
                "`DelaysInSeconds = [30]`: each retry starts 30 seconds after the last run failed (one value is used for every retry).",
                "`OnAttemptsExceeded = AttemptsExceededAction.Delete`: after the last retry fails, the job is deleted rather than left failed.",
                "The project mostly texts one-time codes, which expire after 2 minutes by default (`PhoneNumberTokenLifetime` and the other token lifetimes in `appsettings.json`), so retrying longer would only deliver codes that no longer work."),
            new GuideText("The two parameters with defaults are Hangfire's. `PerformContext context` gives the job's metadata, like `context.BackgroundJob.Id`. `CancellationToken cancellationToken` is canceled when the server shuts down, so even a background job stops cleanly. The defaults, `null!` and `default`, let the enqueue expression leave them out; Hangfire passes both when it runs the job."),
            new GuideTable(["When the send fails with", "The runner"],
            [
                ["a canceled token: the server is shutting down", "logs it and rethrows, so the job runs again"],
                ["an unknown exception, or a provider failure that may be temporary", "logs it and rethrows, so Hangfire retries it"],
                ["a `KnownException` (an error the app throws on purpose, like a broken business rule), or a failure the provider reports as permanent, like an invalid number", "logs it and returns: no retry"]
            ]),
            new GuideText("Every failure is logged through `ApiServerExceptionHandler`, with the phone number and the job's id."),
            new GuideCallout(true, "A job can run twice", "A retry, or a run cut off by a shutdown, runs the whole method again: if the provider had sent the SMS before the failure, the user gets it twice. Write a job so a second run does no harm, or so a duplicate is acceptable, as the same code sent twice is.")
        ],
        new("permanent", "The SMS provider answers that the number is invalid, a permanent failure. What does the job do?",
        [
            new("log", "Logs it and ends: no retry", true, "IsTransientFailure is false, so the catch returns instead of rethrowing."),
            new("retry", "Retries three times, 30 seconds apart", false, "Only a canceled run, an unknown exception or a temporary failure is rethrown."),
            new("failed", "Stays failed on the Background jobs page for a manual retry", false, "The catch returned, so Hangfire sees a job that succeeded.")
        ]));

    public static readonly GuideStop Dashboard = new("hangfire", "Hangfire", BitIconName.ViewDashboard, "Hangfire: where jobs live and how to watch them",
        "Jobs are stored, retried, shared by every server, shown on the Background jobs page and cleaned up.",
        [
            new GuideText(BackgroundJobsFacts.Storage),
            new GuideText("`Hangfire:UseIsolatedStorage` set to `true` keeps them in a SQLite file of their own instead, `BoilerplateJobDb.db` in `App_Data`: useful for testing, or in production when several codebases share one database."),
            new GuideCode(BackgroundJobsFacts.HangfireSettings),
            new GuideTable(["Benefit", "What you get"],
            [
                ["Persistence", "Jobs are stored, so a crash loses none: when the server restarts, pending jobs resume, and one cut off by a shutdown runs again."],
                ["Reliability", "Transient failures, like network issues or a service briefly down, are retried automatically, with a retry policy per job (`[AutomaticRetry]`)."],
                ["Scalability", "Every server that shares the storage processes jobs, so more servers process them faster, and jobs never block web requests. An isolated SQLite file is one server's alone."],
                ["Monitoring", "The app's Background jobs page, `/background-jobs`: the count of each state, succeeded and failed jobs over a day or a week, each state's jobs in either order of time, a job's arguments and history, retry and delete, and the recurring jobs with Run now. `BackgroundJobsController` reads them through Hangfire's monitoring api, so the page works on any storage."],
                ["Cleanup", "A finished job is deleted automatically after `Hangfire:JobExpiration`, a day by default, which keeps the storage small."]
            ]),
            new GuideText("The page opens for a user with the `Jobs_Manage` feature (`AppFeatures.System.Jobs_Manage`), a global admin's: it's under Management in the menu, and the Background jobs button on the App tab of the app's dev tools opens it too. A job's arguments can hold a sign-in code, so the server logs who opened them."),
            new GuideCallout(true, "JobExpiration is in the privacy notice", "It's how long a finished job's arguments - phone numbers, email bodies - are kept, and the privacy notice quotes it: change both together. It must be more than zero, or the app won't start."),
            new GuideText("Some jobs run on a schedule. `ScheduleAppRecurringJobs` in `Program.Middlewares.cs` schedules them on every start with `AddOrUpdate`, keyed by each runner's `RecurringJobId`, its class name, so running it again only re-applies the schedule. A new recurring job is one more `AddOrUpdate` there, with its id added to `scheduled`. `CancellationToken.None` in the expression is a placeholder: Hangfire passes its own token when the job runs."),
            new GuideCode(BackgroundJobsFacts.Recurring),
            new GuideText("A schedule whose runner is gone - renamed, or its feature switched off - would fail every time it's due, so `RemoveUnscheduledRecurringJobs` deletes it at the next start and logs a warning.")
        ],
        new("rename", "You rename UserSessionsRetentionJobRunner. What happens to its old daily schedule?",
        [
            new("removed", "It's removed at the next start, with a warning in the log", true, "Its id is no longer one ScheduleAppRecurringJobs schedules."),
            new("fails", "It keeps failing every day", false, "That's what RemoveUnscheduledRecurringJobs prevents."),
            new("moves", "It moves to the new name", false, "The id is the runner's name: the new name is a new schedule, and the old id is pruned.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Map, Server, Client, Abandon, Lock, When, Enqueue, Runner, Dashboard];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.BranchFork2, "Work the user leaves is canceled, held briefly with NavigationLock, or handed to a background job."),
        new(BitIconName.Server, "Every api method takes a CancellationToken and passes it to every async call; IQueryable methods need none."),
        new(BitIconName.Shield, "Scope a per-user write to the caller's id as well as the row's."),
        new(BitIconName.Devices3, "Components pass CurrentCancellationToken, canceled when they're disposed; a grid passes its request's token."),
        new(BitIconName.Leave, "A call the user walked away from is canceled, which is fine; a save that already finished stays."),
        new(BitIconName.Lock, "NavigationLock only for short work that must finish; refresh and closing need ConfirmExternalNavigation."),
        new(BitIconName.Send, "Long or must-finish work is enqueued; a job gets no HttpContext, only its arguments."),
        new(BitIconName.Refresh, "[AutomaticRetry] retries; the runner rethrows only what a retry can fix."),
        new(BitIconName.ViewDashboard, "Hangfire stores jobs, shares them across servers, shows them on the Background jobs page and expires them after JobExpiration.")
    ];
}
