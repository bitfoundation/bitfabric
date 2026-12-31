# Background jobs

## Purpose

Whoever runs the app sees and manages its background jobs - the emails and texts it sends, the push notifications, the recurring clean-ups - on a page of the app itself, in its theme, languages and menu, on the web and in the native apps. Hangfire runs the jobs; its own dashboard is not part of the app.

## Requirements

- **The Background jobs page** (`/background-jobs`, Management › Background jobs) is for users with `Jobs_Manage`. The menu lists it only for them, and anyone else who opens its address gets the not-authorized page; its endpoints refuse them too. It takes elevated access, as every Management page does (`sessions.md`).
  - Acceptance: a global admin opens the page from the menu; a member without `Jobs_Manage` sees no menu item, gets the not-authorized page at `/background-jobs`, and a 403 from its endpoints.
- **Counts first.** The top of the page counts the jobs by state - enqueued, scheduled, processing, succeeded, failed, deleted - with the recurring jobs and the servers that run them. Failed stands out while it isn't zero. Selecting a count opens that state's list.
- **What happened lately.** A chart shows how many jobs succeeded and failed, by hour over the last 24 hours, or by day over the last 7 days.
- **A list per state**, paged on the server through Hangfire's own paging, so a long history never loads whole, and sorted by time either way: the job's name, its queue, when it reached the state, how long it ran (succeeded) and its error (failed).
  - Acceptance: two scheduled jobs list earliest first and latest first, and the second page of one, latest first, is the earlier job.
- **A job's details**: its arguments, the history of its states with each one's reason, and the full exception of a failure. Retry puts it back in its queue, and Delete deletes it. In the failed list, several can be selected and retried or deleted at once. A job still running offers neither, and the server refuses both for it: it is left to finish, so it never runs twice at once. The open job is in the page's address, so a link opens it, as the activity log's does.
  - Acceptance: retrying a failed job moves it to enqueued and it runs again; deleting one moves it to deleted; retrying or deleting a processing job leaves it processing.
- **Recurring jobs**: each one's id, schedule, time zone and queue, its last run with that run's state, its next run, and the error that stops it, if any. Run now starts it at once, without changing its schedule.
- **Servers and queues**: each Hangfire server with its workers, queues, when it started and its last heartbeat; each queue with how many jobs wait in it.
- **It keeps itself current** while it is open, every few seconds, until the user turns that off or their elevated access ends (`sessions.md`); Refresh reads it again at once.
- **The activity log records every read of a job's arguments** (`audit-log.md`), on this page or through `/dev-mcp`, with the user and the job, since a mail or text job carries a one-time code or a sign-in link; and every retry, deletion and recurring job run now. Jobs belong to no tenant, so the rows are in the whole app's log.
  - Acceptance: opening a job's details adds a Viewed row about that background job; retrying a failed one adds a Changed row with its state, failed before and enqueued after.
- **There is no `/hangfire`**: the address answers 404.
- **Every state the page has** shows in the Workbench (`/pages/background-jobs`): loading, empty, a failed load, and the page's own cases.

## Decisions

- **The app's own page replaces Hangfire's dashboard.** Hangfire's dashboard is a separate site inside the app, with its own look, English only, and reached from the app through a cookie handshake that works only in the browser. Turned down: keeping `/hangfire` beside the page.
- **`Jobs_Manage` decides who opens it**, the feature that opened Hangfire's dashboard, so nothing new is granted. It is a `System` feature: global admins only.
- **The activity log, not the server's log, keeps who read a job's arguments**: the server keeps a sample of its information logs outside Development, so a read logged there would mostly be lost.
- **Polled, not pushed**: the page reads the counts again every few seconds while it is open, so it works with or without SignalR, and only `Jobs_Manage` holders ever open it.
- **Sorted by time, never filtered**: Hangfire's storage, Redis included, pages each state by time and nothing else, so the list sorts by time either way on the server - the other order reads its page from the far end of the list - and has no filter or search: one by name, queue, error or argument would read every job of a state.

## Open questions
