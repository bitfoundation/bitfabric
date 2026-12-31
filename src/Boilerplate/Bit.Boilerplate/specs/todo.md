# Todo

## Purpose

A personal to-do list, and the template's sample of one feature built end to end, from its table to its page. Each signed-in user keeps their own items.
<!--#if (offlineDb == true)-->
It is also the sample of working offline: the list and its photos live on the device, work without a connection, and sync with the user's other devices through the server.
<!--#endif-->

## Requirements

- **Who**: users with `Todo_Manage_Self`, which the `members` group gives everyone who signs up (`users-and-groups.md`), in a privileged session (`sessions.md`). The menu shows the page only to them.
- **Each user sees only their own items**, and a new item belongs to whoever created it.
- **The page** adds an item with Enter or Add, checks it off, struck through, edits its title in place (Enter saves, Escape or Cancel leaves), and deletes it after confirmation. It filters All, Active and Completed, searches titles as the user types (Ctrl+F or Cmd+F), says how many items that leaves, sorts by title or date either way, and refreshes when pulled down. An item just added always shows: when the tab or the search would hide it, the page goes back to All without a search. A title keeps the digits it was typed in, in every language. Each item shows when it last changed, in the user's time zone (`languages.md`).
<!--#if (offlineDb == true)-->
  - It is Todo (Offline), at `/offline-todo`.
  - Starting to edit another item saves the one being edited.
<!--#else-->
  - It is Todo, at `/todo`.
<!--#endif-->
  - Acceptance: a title the server refuses doesn't stay on screen; the old one comes back.
<!--#if (offlineDb != true)-->
  - Acceptance: an item changed meanwhile in another tab or on another device isn't replaced by an older copy; the page shows the newer one and says so, and a title being typed stays in its field. One deleted meanwhile leaves the list.
<!--#endif-->
- **The user's own data**: the export of personal data includes the items, and deleting the account deletes them (`profile-and-privacy.md`).
<!--#if (offlineDb == true)-->
- **It works offline.** Every add, edit and delete is saved on the device first, in the browser's own storage on the web and in the app's own files in the native apps, then synced in the background. The list looks and works the same with and without a connection, survives a restart without one, and shows a change from another device as it arrives.
  - Acceptance: an item added while the browser is offline, with its photo, survives a reload and reaches the server by itself once the browser is back online.
  - A device that has nothing yet says that there are no items only after its first sync.
  - Thousands of items leave the page usable, during their first sync too.
  - What the device can't save, such as with no storage left, is said and taken back. Acceptance: a check mark goes back, and a new item's title stays in its field.
- **Each item takes up to 10 photos**, picked several at a time, shrunk on the device and without the place they were taken in. A photo is saved on the device before its item names it, uploaded before the item is, and continues where it stopped after a lost connection. Another device downloads a photo when it shows it, keeps it for the next time, and says so when it doesn't have it and is offline. A tap opens the photo in full, or says that it can't be downloaded now, and editing the item removes one. An item two devices added photos to while offline keeps them all, even above 10.
  - Acceptance: a photo added on one device shows on the other; another user who knows a photo's hash can't download it.
- **One quiet line says how sync stands**: synced, syncing, kept on the device until there is a connection to the server, or that an item needs the user. A lost connection is no error. An item the server refuses stays on the device that sent it and says so, with Try again and Undo; one whose deletion it refuses comes back. Items that need the user stand first, on every tab.
- **When two devices changed the same item**, changes to different parts of it are merged and the photos added on either stay. When both changed its title, the item asks which one to keep, and the dialog says how a project can keep the last one instead of asking. When one device deleted the item and the other changed it, the later of the two stays.
  - Acceptance: two devices rename one item, one of them offline; the title the user picks reaches both, and a photo added meanwhile isn't lost.
- **Each user of a device has data of their own on it.** It closes when they sign out and waits there, unsynced changes included, until they sign in again.
- **The Android, iOS and macOS apps also sync in the background**: when the user leaves the app with changes waiting, the system is asked to start it once there is a connection. When, or whether, it does is the system's decision, so every app also syncs what waits as it starts, whatever page it opens on.
- **Clearing the app's files** first tries, for up to 5 seconds, to sync what is waiting, even while the app thinks it is offline, then deletes what the device keeps of every user (`apps.md`).
<!--#endif-->

<!--#if (offlineDb == true)-->
## Decisions

- **bit Bsync syncs and bit BlazeDb stores, with no EF Core on the device.** An item is one JSON document there, so a new field needs no migration on the device, and an app that doesn't know it yet sends it back untouched. The server keeps ordinary EF Core tables, and bit Bsync's own ones, such as `Documents`, are beside them in the `sync` schema, saved in the same transaction. MySQL, where a schema is a database of its own, and SQLite, which has none, keep them with the app's tables.
- **To-do items are the first class of offline data, not the only one.** `OfflineSyncExtensions.AddUserItems` on the server and `OfflineAccount.AddCollections` on the device take another class in a few lines, and it is opened, synced, paused, sent in the background and deleted with the others. Its properties are copied to its table by their names and checked by the DTO's own attributes; only what a class has beyond that, such as an item's photos (`OfflineTodoItemPhotosWriteHandler`), is code of its own.
- **Each class asks for its own feature.** All of them sync at one address, which asks for a privileged session alone. A user without a class's feature gets none of its items, what their devices send is refused, and a device whose user loses the feature drops the items it had.
  - Acceptance: a user who loses `Todo_Manage_Self` has no synced item left on the device after the next sync, and a new one is refused.
- **Photos go through `Bit.Bsync.Attachments`, not inside the item.** An item names a photo by its SHA-256, so the list stays small, a photo two items share is stored once, and the upload can stop and continue. The server keeps the files where it keeps the app's others, up to 2 GB for each user (`SyncedFilesAccess.MaxSizePerUserBytes`); above that a new photo and its item stay on the device.
- **Two titles ask, the rest merges.** A title is the user's own words, so neither is dropped without a word. A project that would rather keep the last one changes one line of `OfflineTodoItemConflicts`, which the dialog mentions.
- **What only offline devices need is kept for 45 days**: which items were deleted, by their id alone, and the photos no item has any more. A device that was offline for longer gets everything again.
<!--#if (database == "PostgreSQL")-->
- **A change made through one server reaches the devices connected to another at once**: PostgreSQL's `NOTIFY` tells every server of each commit (`UsePostgreSqlCommitHints`), and the poll beside it finds what a lost notification leaves out.
<!--#endif-->
- **What the server itself changes in an item is published to the devices** with `IBsyncPublisher<OfflineTodoItemDto>`, which the `IBsyncAuthority<OfflineTodoItemDto>` is: a plain `SaveChanges` changes the table, and no device hears of it.

<!--#endif-->
## Open questions
