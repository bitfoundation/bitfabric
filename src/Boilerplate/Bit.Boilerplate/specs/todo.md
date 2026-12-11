# Todo

## Purpose

A personal to-do list, and the template's sample of one feature built end to end, from its table to its page. Each signed-in user keeps their own items.
<!--#if (offlineDb == true)-->
It is also the sample of the offline database: the list lives on the device too, works without a connection, and syncs with the server.
<!--#endif-->

## Requirements

- **Who**: users with `Todo_Manage_Self`, which the `members` group gives everyone who signs up (`users-and-groups.md`), in a privileged session (`sessions.md`). The menu shows the page only to them.
- **Each user sees only their own items**, and a new item belongs to whoever created it.
- **The page** adds an item with Enter or Add, checks it off, struck through, edits its title in place (Enter saves, Escape or Cancel leaves), and deletes it after confirmation. It filters All, Active and Completed, searches titles as the user types (Ctrl+F), sorts by title or date either way, and refreshes when pulled down. Each item shows when it last changed, in the user's time zone (`languages.md`).
<!--#if (offlineDb == true)-->
  - It is Todo (Offline), at `/offline-todo`.
<!--#else-->
  - It is Todo, at `/todo`.
<!--#endif-->
  - Acceptance: a title the server refuses doesn't stay on screen; the old one comes back.
- **The user's own data**: the export of personal data includes the items, and deleting the account deletes them (`profile-and-privacy.md`).
<!--#if (offlineDb == true)-->
- **It works offline.** The items live in a database on the device: the browser's own storage on the web, a file of the app's own in the native apps. Each add, edit and delete is saved there first, then pushed to the server. Opening or refreshing the page pushes what is waiting and pulls what changed on the user's other devices. Without a connection, changes wait on the device for the next sync.
  - Acceptance: an item added while the browser is offline is kept only on the device; back online, the next change sends it to the server too.
- **Sync reports without getting in the way.** A push says how many changes it sent. A failed push or pull says so while online, and a lost connection says nothing. A push waits at most 5 seconds, a pull 30.
- **When two devices changed the same item, the last one to push wins.**
- **Clearing the app's files** first tries, for up to 5 seconds, to push what is waiting, even while the app thinks it is offline, then deletes the device's database (`apps.md`).
<!--#endif-->

<!--#if (offlineDb == true)-->
## Decisions

- **A deleted item stays on the server, marked deleted**, so a device that was offline learns of the deletion at its next sync. Its title is kept until the account is deleted, and the personal data export says so.
- **A push gets 5 seconds and a pull 30**: a push runs after every change and holds the page until it returns, while a first pull can page through the whole table.

<!--#endif-->
## Open questions
