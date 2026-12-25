# Activity log

## Purpose

Who did what, and when. Every change to the app's data, and every sign-in and security event, becomes a row nobody can change. Three places show the rows, each to the people allowed to see them: a user's own activity, the admins' activity log, and the history of one product. Designed in the Workbench (`/pages/activity-mine`, `/pages/activity-log`, `/pages/product-history`).

## Requirements

- **A row says who did what, to which item, what changed, when and from where.** Who: the user, or System for the app's own work, such as the AI's picture check. What: added, changed, deleted, signed in, failed to sign in, changed password, turned on two-factor, ended a session, disabled or enabled a user, granted a feature, added a member, exported personal data, viewed what only some may read (a background job's arguments, `background-jobs.md`). The item: its kind (product, category, user group, user, account, background job) and its name at the time. What changed: each field, with its value before and after. From where: the browser and operating system, and the IP address. A row about someone's account, such as an admin ending their session, also names whose account it is.
  - Acceptance: changing a product's price from $42,990 to $39,990 writes one row with `Price: $42,990 → $39,990`, the user, the time, the device and the IP.
- **What is recorded:** adding, changing and deleting products, categories, user groups and users; disabling and enabling a user; granting and revoking features and quotas; adding and removing a group's members; saving and resetting a setting on the App settings page (`app-settings.md`), the whole app's value or a tenant's; sign-ins, failed sign-ins, password changes, two-factor turned on or off, ended sessions; and exporting personal data, by the user or by an admin.
<!--#if (multitenant == true)-->
  Also creating, editing and deleting a tenant, inviting someone into it and taking a member out.
<!--#endif-->
  - Acceptance: opening a page or a product writes no row, and neither does adding a to-do item.
- **A long text, such as a product's description, is recorded whole and shown behind Show changes.** The row says the description was added, changed or deleted, and Show changes opens its text before and after, paragraph by paragraph.

- **A secret never reaches a row.** A password, a token, a key or a one-time code is recorded as changed, never with its value.
- **A sign-in row says how the user signed in:** a password, a code or link by email, a code by phone, a push, a passkey or an external provider, and the second factor that followed: an authenticator app, the code the app sent, or a recovery code. Signing out writes no row.
- **A failed sign-in is recorded on the account it tried**, with the device, the IP and why it failed (a wrong password, code or second-factor code), and whether it locked the account. A failed attempt with an email or phone that has no account, or on an account that was never confirmed, writes no row, and neither does an attempt while the account is already locked.
  - Acceptance: a wrong password for an existing account writes a row the account's owner sees; a wrong password for an unknown email writes none.
- **Your activity** (Settings › Activity, `/pages/activity-mine`) is every signed-in user's, without a feature: what they did, and what was done to their account, newest first and grouped by day, filtered to Everything, Changes, or Sign-ins and security, 8 more at a time. A row someone else wrote about their account, such as "Saleh ended your session" or "Zahra exported your personal data", shows who and when, but not that person's device or IP. A failed sign-in on their account shows its device, IP and reason.
  - Acceptance: a user sees their own sign-in from a new device, their own price change, the admin who ended one of their sessions and a failed sign-in on their account, and never a row about someone else. `/pages/activity-mine?data=empty` shows the empty state.
- **A sign-in from a new IP sends a New sign-in message.** When a user signs in from an IP that none of their sign-ins of the past year came from, the app sends the device, the IP, the time and a link to Sessions to every confirmed email and phone of theirs, the phone by text message, and pushes it to their trusted sessions (`sessions.md`). The first sign-in after sign-up sends none. That sign-in's row in Your activity says the message went.
  - Acceptance: signing in from an IP the user never used sends one email and one text; signing in again from it sends nothing.
- **The activity log** (Management › Activity log, `/pages/activity-log`) needs `Audit_View` and elevated access (`sessions.md`): the rows in a data grid with When, Who, Action, Item, Changes and From, filtered by person, kind of item, action, period (the last 30 days unless changed) and a search, paged on the server and exported to CSV or Excel. A row opens a panel with all its changes and a link to its item.
<!--#if (multitenant == true)-->
  It shows the rows of the tenant the user is signed into, a global admin's included. The whole app's rows, which belong to no tenant (its settings, and the sign-ins of an account in no tenant), show only in a global admin's log.
<!--#endif-->
  - Acceptance: a user without `Audit_View` is refused the page and its endpoint. `/pages/activity-log?data=empty` shows the empty state.
<!--#if (multitenant == true)-->
  - Acceptance: a global admin signed into one tenant never sees another tenant's row until they switch into it.
<!--#endif-->
- **A product's history** (the History button on each row of the Products page, `/pages/product-history`) needs `Audit_View` and elevated access (`sessions.md`): a panel with the product's rows, newest first, and Show in activity log, which opens the log filtered to that product. Without `Audit_View` the button isn't shown (`/pages/product-history?sw-access=none`).
  - Acceptance: a product's history lists every change since it was added, its creation included. A user with `ProductCatalog_Manage` but not `Audit_View` sees no History button and is refused the endpoint.
- **Rows are kept for a year** (`AuditRetention`, 365 days, a `Global` setting in the Security group of the App settings page), then a daily background job deletes them. Nobody changes or deletes a row in the app.
- **A deleted user's rows stay**, shown as by Deleted user, with the IP and device of the rows they wrote erased. The rows about their own account (their sign-ins, their profile's changes) also lose the account's name and the values before and after, which are theirs.
- **An erased account leaves only who erased it.** When an admin erases a user's account, a row says who did it and when, with nothing of the account: no name, no values. When the user erased their own account, or the app erased one never confirmed, no row is written.
- **A user's personal data export includes their own rows.**
- **A delete made on an old copy is refused.** A delete carries the `Version` the user loaded, so when someone changed the item since, it is refused with a conflict and writes no row, and the user reloads the item first. PostgreSQL and SQL Server check it in the database; on SQLite the check is welcome but not required.
  - Acceptance: two users open the same category; the first renames it, then the second deletes it, which is refused: the category, its new name and the rename's row stay.

## Decisions

- **The row is written in the same `SaveChanges` as the change**, so neither can happen without the other. A row sent to a background queue can be lost, and a row a database trigger writes doesn't know the user or the device.
- **A new item whose id the database would make gets it from the app in that save**, before its row is written, so the Created row holds the id the item keeps and its history starts with it.
- **No library.** `AppDbContext.OnSavingChanges` already runs before every save, and EF Core's change tracker holds each field's value before and after. An entity is recorded when it implements `IAuditable`, and a property marked `[NotAudited]` is left out, as `Version` and `UpdatedAt` always are. Audit.NET would do the same with a model and settings of its own; temporal tables exist only on SQL Server and copy the whole row, without who or the IP. Sign-ins, failed sign-ins, password changes and ended sessions are written by `IdentityController` itself.
- **One table, `AuditEntries`:** `Id` (a version 7 Guid), `TenantId`, `At`, `UserId` (empty for System and for a failed sign-in), `Action` and `ItemType` (stored by name, so a new value never renumbers old rows), `ItemId`, `ItemTitle` (the item's name at the time), `AboutUserId` (whose account the row touches), `Changes` (a JSON list of field, before and after; `jsonb` on PostgreSQL, `json` on SQL Server, text on the other databases), `Device`, `Ip` and `Alerted` (a sign-in that sent the New sign-in message). `UserId` and `ItemId` have no foreign key, so a row outlives its user and its item. Indexes: (`TenantId`, `At`), (`ItemType`, `ItemId`, `At`), (`UserId`, `At`), (`AboutUserId`, `At`).
- **Before and after for each field, not a copy of the whole item.** It shows what changed at a glance, and a field nobody touched takes no space.
- **One feature, `Audit_View`, for the log and a product's history.** Whoever may see a product's history may see the log's rows about it, and a feature for each kind of item would multiply features with no case for it. Everyone sees their own activity without a feature, by the naming rule in `users-and-groups.md`.
<!--#if (multitenant == true)-->
- **One tenant at a time, so no `Audit_View_Global`.** The log shows the tenant the user is signed into, the way the Products page shows a global admin one tenant's products. A page that shows several tenants' rows together would be the place for `Audit_View_Global`.
<!--#endif-->
- **To-do items aren't recorded:** they are a user's own, and the to-do page already shows them.
- **Reading isn't recorded**, except a personal data export. That one is a record of who answered which access request and when (GDPR Article 15), the accountability Article 5(2) asks for, and the user sees it in their own activity.
- **A failed sign-in counts only on an account that exists.** Locking the account after a few failures already caps how many rows one account gets; attempts on unknown emails would let a bot fill the table.
- **Another person's row about your account shows who and when, not their device or IP.** The user needs to know who acted on their account; the admin's device and address are the admin's own data. Their email shows only when they have no name.
- **A row belongs to the tenant the change happened in**: an ended session to the tenant it was signed into, whichever tenant's list the admin ended it from, and a member disabled in a tenant to that tenant, which the row names. Disabling the account itself happens in none, so only a global admin's log shows it.
- **A save that is retried records each change once.** A failed save, or a transaction the database's retry policy replays, takes back the rows it recorded before recording again, and a change saved inside such a transaction is accepted only once the transaction commits.
- **The New sign-in message goes by email, text and push, not WhatsApp or Telegram:** those two carry only sign-in codes, in templates their platforms approve for codes.
- **The alert compares IPs, not devices**, using the sign-in rows the log already keeps as the history. A stolen password used from the same kind of browser still alerts; a mobile network that hands out a new IP sends more of them.
- **Rows can't be changed and expire after a year.** A row an admin could edit or delete would prove nothing, and keeping every row for ever grows the table for a reason most apps don't have. An app that must keep them longer raises the setting.
- **The log filters and pages on the server** with OData, since every change of every user adds to it.
- **The device is read from the request, the way the Sessions list names it**, so a row and its session read alike: "Chrome on Windows" from a browser's `User-Agent`, and "App on Google Android 16" from an app on a device, which describes its device in its own `User-Agent` and sends `X-App-Platform`. One method, `GetDeviceInfo`, names it for both. A failed sign-in has no session, and a new one has no device yet, and both still need it (2026-12-16, the founder's review).
- **A sign-in row doesn't say which channels a phone code went to.** The code goes by text and, when the user asks, by WhatsApp or Telegram too, and which one they read it from is unknown (2026-12-16, the founder's review).
- **A change made with nobody signed in is credited to the account it changes**, such as a sign-up or a password reset; the app's own work, in a background job, is System.
- **Which fields are recorded is said by the entity** (`IAuditable.AuditedProperties`, or `[NotAudited]` on a property), not by the EF model, so it never reaches a migration. A user's row records only their profile (name, email, phone, user name, birth date, gender), never their stamps and counters.
- **A setting's row names the setting as the page does**, with its value before and after, and says whether it was the whole app's value or a tenant's.
- **A delete a user makes goes through the change tracker, not `ExecuteDelete`.** `ExecuteDelete` skips `SaveChanges`, so it would write no row and has no values to show as before. The deletes users make from a page (a category, an ended session, a revoked feature or quota, a member taken out of a group or a tenant) load the item, take the `Version` the client sent where the item has one, as `ProductController.Delete` does, and `Remove` it, so `SaveChanges` refuses a stale one (2026-12-15, the founder's call). Retention jobs and personal data erasure keep `ExecuteDelete`: they aren't recorded.

- **A description is recorded as its text, not its HTML** (2026-12-16, the founder's call). In HTML a change of words hides among tags. A text is kept whole up to its column's length, 4,096 characters for a description, and one with no limit up to 4,096; any value over 80 characters or of more than one line is a long text. When bit BlazorUI releases `BitDiff`, which compares two texts line by line and then word by word (merged into bitplatform's `develop` on 2026-12-16, in no package yet), Show changes marks the changed words and folds the paragraphs nobody touched.

## Open questions
